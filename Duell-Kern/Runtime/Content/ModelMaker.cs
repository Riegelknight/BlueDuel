using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Duell
{
    /// <summary>
    /// Turns the 3D models of Cross Duel, as somebody downloaded them, and single models into the files of the game (ModelFile): binary FBX and GLB (Gltf.cs), a GLB with its movements. Tests~/ModellTest runs it on the PC. Needs nothing of Unity and runs beside the game.
    /// </summary>
    public static partial class ModelMaker
    {
        // ------------------------------------------------------------------ 4 x 4, rows first
        static double[] One() => new double[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 };
        static double[] Mul(double[] a, double[] b) { var r = new double[16]; for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) { double s = 0; for (int k = 0; k < 4; k++) s += a[i * 4 + k] * b[k * 4 + j]; r[i * 4 + j] = s; } return r; }
        static double[] Mul(params double[][] l) => l.Aggregate((a, b) => Mul(a, b));
        static double[] Move(double x, double y, double z) { var m = One(); m[3] = x; m[7] = y; m[11] = z; return m; }
        static double[] Move(double[] v, double k = 1) => Move(v[0] * k, v[1] * k, v[2] * k);
        static double[] Size(double[] v) { var m = One(); m[0] = v[0]; m[5] = v[1]; m[10] = v[2]; return m; }
        static double[] Euler(double[] v, int order = 0)
        {
            double R(int i) => v[i] * Math.PI / 180; double cx = Math.Cos(R(0)), sx = Math.Sin(R(0)), cy = Math.Cos(R(1)), sy = Math.Sin(R(1)), cz = Math.Cos(R(2)), sz = Math.Sin(R(2));
            var x = new[] { 1, 0, 0, 0, 0, cx, -sx, 0, 0, sx, cx, 0, 0, 0, 0, 1 }; var y = new[] { cy, 0, sy, 0, 0, 1, 0, 0, -sy, 0, cy, 0, 0, 0, 0, 1 }; var z = new[] { cz, -sz, 0, 0, sz, cz, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 };
            return order switch { 1 => Mul(y, z, x), 2 => Mul(x, z, y), 3 => Mul(z, x, y), 4 => Mul(y, x, z), 5 => Mul(x, y, z), _ => Mul(z, y, x) };
        }
        /// <summary>Of a matrix whose last row is 0 0 0 1.</summary>
        static double[] Inverse(double[] m)
        {
            double a = m[0], b = m[1], c = m[2], d = m[4], e = m[5], f = m[6], g = m[8], h = m[9], i = m[10], det = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g); if (Math.Abs(det) < 1e-300) throw new InvalidDataException("Matrix");
            var r = new[] { (e * i - f * h) / det, (c * h - b * i) / det, (b * f - c * e) / det, 0, (f * g - d * i) / det, (a * i - c * g) / det, (c * d - a * f) / det, 0, (d * h - e * g) / det, (b * g - a * h) / det, (a * e - b * d) / det, 0, 0, 0, 0, 1 };
            for (int k = 0; k < 3; k++) r[k * 4 + 3] = -(r[k * 4] * m[3] + r[k * 4 + 1] * m[7] + r[k * 4 + 2] * m[11]); return r;
        }
        static double[] MirrorX(double[] m) { var r = (double[])m.Clone(); foreach (int i in new[] { 1, 2, 3, 4, 8, 12 }) r[i] = -r[i]; return r; }

        class Node { public string name; public int up; public double[] m; }
        class Skin { public string name; public byte[] raw; public string file = ""; public double[] color = { 1, 1, 1 }; }
        /// <summary>Triangles of one mesh, every corner on its own.</summary>
        class Part { public double[] pos, nor, uv, w; public int[] skin, j; public List<(int node, double[] bind)> bones = new List<(int, double[])>(); public int Count => pos.Length / 3; }
        class Model
        {
            public readonly List<Node> nodes = new List<Node>(); public readonly List<Part> parts = new List<Part>(); public readonly List<Skin> skins = new List<Skin>(); public readonly List<Recording> moves = new List<Recording>();
            public double[][] World() { var w = new double[nodes.Count][]; for (int i = 0; i < w.Length; i++) w[i] = nodes[i].up < 0 ? nodes[i].m : Mul(w[nodes[i].up], nodes[i].m); return w; }
        }

        // ------------------------------------------------------------------ FBX
        class Fbx
        {
            public string name; public readonly List<object> props = new List<object>(); public readonly List<Fbx> kids = new List<Fbx>();
            public Fbx Get(string n) { foreach (var k in kids) if (k.name == n) return k; return null; }
            public object Val(string n) { var k = Get(n); return k != null && k.props.Count > 0 ? k.props[0] : null; } public string Str(string n) => Val(n) as string ?? "";
            public double[] Nums(string n) => Val(n) is Array a ? Doubles(a) : null; public int[] Ints(string n) => Val(n) is Array a ? a as int[] ?? Array.ConvertAll(Doubles(a), x => (int)x) : null;
            static double[] Doubles(Array a) { if (a is double[] d) return d; var r = new double[a.Length]; for (int i = 0; i < r.Length; i++) r[i] = Convert.ToDouble(a.GetValue(i)); return r; }
        }
        static Fbx Tree(byte[] d)
        {
            if (d.Length < 40 || Encoding.ASCII.GetString(d, 0, 18) != "Kaydara FBX Binary") throw new InvalidDataException("kein binaeres FBX"); bool big = BitConverter.ToUInt32(d, 23) >= 7500; int head = big ? 25 : 13, o = 27;
            object Prop()
            {
                char t = (char)d[o++]; int At(int n) { int a = o; o += n; return a; }
                switch (t)
                {
                    case 'Y': return (long)BitConverter.ToInt16(d, At(2)); case 'C': return (long)d[At(1)]; case 'I': return (long)BitConverter.ToInt32(d, At(4)); case 'F': return (double)BitConverter.ToSingle(d, At(4)); case 'D': return BitConverter.ToDouble(d, At(8)); case 'L': return BitConverter.ToInt64(d, At(8));
                    case 'S': { int n = BitConverter.ToInt32(d, At(4)); return Encoding.UTF8.GetString(d, At(n), n); } case 'R': { int n = BitConverter.ToInt32(d, At(4)); var b = new byte[n]; Array.Copy(d, At(n), b, 0, n); return b; }
                }
                int count = BitConverter.ToInt32(d, At(4)), packed = BitConverter.ToInt32(d, At(4)), size = BitConverter.ToInt32(d, At(4)), one = t == 'f' || t == 'i' ? 4 : t == 'd' || t == 'l' ? 8 : t == 'b' || t == 'c' ? 1 : throw new InvalidDataException("FBX"); if (count < 0 || count > 1 << 26 || size < 0 || size > d.Length - o) throw new InvalidDataException("FBX");
                var raw = new byte[count * one]; int from = At(size); if (packed != 0) { using var z = new DeflateStream(new MemoryStream(d, from + 2, size - 2), CompressionMode.Decompress); for (int k, a = 0; a < raw.Length; a += k) if ((k = z.Read(raw, a, raw.Length - a)) <= 0) throw new EndOfStreamException("FBX"); } else Array.Copy(d, from, raw, 0, raw.Length);
                Array v = t == 'f' ? new float[count] : t == 'd' ? new double[count] : t == 'l' ? new long[count] : t == 'i' ? new int[count] : (Array)new sbyte[count]; Buffer.BlockCopy(raw, 0, v, 0, raw.Length); return v;
            }
            Fbx Read(int deep)
            {
                if (deep > 60) throw new InvalidDataException("FBX"); long end = big ? BitConverter.ToInt64(d, o) : BitConverter.ToUInt32(d, o), n = big ? BitConverter.ToInt64(d, o + 8) : BitConverter.ToUInt32(d, o + 4); int ln = d[o + head - 1]; o += head; if (end == 0) return null; if (end > d.Length || end < o) throw new InvalidDataException("FBX");
                var x = new Fbx { name = Encoding.ASCII.GetString(d, o, ln) }; o += ln; for (long i = 0; i < n; i++) x.props.Add(Prop()); while (o < end) { var k = Read(deep + 1); if (k == null) break; x.kids.Add(k); } o = (int)end; return x;
            }
            var top = new Fbx { name = "" }; while (o < d.Length - head) { var k = Read(0); if (k == null) break; top.kids.Add(k); } return top;
        }
        static Dictionary<string, List<object>> Props(Fbx x) { var r = new Dictionary<string, List<object>>(); var p = x?.Get("Properties70"); if (p != null) foreach (var k in p.kids) if (k.name == "P" && k.props.Count > 0) r[k.props[0] as string ?? ""] = k.props.Skip(4).ToList(); return r; }
        /// <summary>Normals or uv, brought to one value per corner.</summary>
        static double[] Layer(Fbx geo, string kind, string data, string index, int wide, int[] points, int[] poly)
        {
            var l = geo.Get(kind); var v = l?.Nums(data); if (v == null || v.Length < wide) return null; string how = l.Str("MappingInformationType"); var ix = l.Str("ReferenceInformationType") != "Direct" ? l.Ints(index) : null; int n = v.Length / wide; var r = new double[points.Length * wide];
            for (int i = 0; i < points.Length; i++) { int at = how == "ByPolygonVertex" ? i : how == "ByVertice" || how == "ByVertex" ? points[i] : how == "ByPolygon" ? poly[i] : 0; if (ix != null && ix.Length > 0) at = ix[Math.Min(at, ix.Length - 1)]; at = Math.Max(0, Math.Min(n - 1, at)); Array.Copy(v, at * wide, r, i * wide, wide); }
            return r;
        }
        static string Clean(object s) => ((s as string) ?? "").Split('\0')[0].Split(new[] { "::" }, StringSplitOptions.None).Last();
        static Model Load(byte[] file)
        {
            var top = Tree(file); var ids = new Dictionary<long, Fbx>(); var order = new List<long>(); foreach (var o in top.Get("Objects")?.kids ?? throw new InvalidDataException("FBX leer")) if (o.props.Count > 0 && o.props[0] is long i) { if (!ids.ContainsKey(i)) order.Add(i); ids[i] = o; }
            var up = new Dictionary<long, List<long>>(); var down = new Dictionary<long, List<(long id, string how)>>();
            foreach (var c in top.Get("Connections")?.kids ?? new List<Fbx>()) { if (c.props.Count < 3 || !(c.props[1] is long a) || !(c.props[2] is long b)) continue; if (!up.TryGetValue(a, out var u)) up[a] = u = new List<long>(); u.Add(b); if (!down.TryGetValue(b, out var w)) down[b] = w = new List<(long, string)>(); w.Add((a, c.props.Count > 3 ? c.props[3] as string ?? "" : "")); }
            var none = new List<(long id, string how)>(); List<long> Kids(long i, string name) => (down.TryGetValue(i, out var l) ? l : none).Where(k => ids.TryGetValue(k.id, out var o) && o.name == name).Select(k => k.id).ToList(); bool IsModel(long i) => ids.TryGetValue(i, out var o) && o.name == "Model";
            var g = Props(top.Get("GlobalSettings")); int Global(string n, int none_) => g.TryGetValue(n, out var v) && v.Count > 0 ? Convert.ToInt32(v[0]) : none_; var root = new double[16]; root[15] = 1; var axes = new[] { ("CoordAxis", 0), ("UpAxis", 1), ("FrontAxis", 2) }; for (int r = 0; r < 3; r++) root[r * 4 + Global(axes[r].Item1, axes[r].Item2)] = Global(axes[r].Item1 + "Sign", 1);
            var M = new Model(); M.nodes.Add(new Node { name = "Wurzel", up = -1, m = root }); var place = new Dictionary<long, int>(); var geoms = new List<(long geo, long owner, double[] m)>();
            void Add(long i, int parent)
            {
                if (place.ContainsKey(i)) return; var o = ids[i]; var p = Props(o); double[] V(string n, double d = 0) => p.TryGetValue(n, out var l) && l.Count > 2 ? new[] { Convert.ToDouble(l[0]), Convert.ToDouble(l[1]), Convert.ToDouble(l[2]) } : new[] { d, d, d };
                double[] ro = V("RotationOffset"), so = V("ScalingOffset"), sp = V("ScalingPivot"), rp = V("RotationPivot"); int turn = p.TryGetValue("RotationOrder", out var t) && t.Count > 0 ? Convert.ToInt32(t[0]) : 0;
                var m = Mul(Move(V("Lcl Translation")), Move(ro), Move(rp), Euler(V("PreRotation")), Euler(V("Lcl Rotation"), turn), Inverse(Euler(V("PostRotation"))), Move(rp, -1), Move(so), Move(sp), Size(V("Lcl Scaling", 1)), Move(sp, -1));
                place[i] = M.nodes.Count; M.nodes.Add(new Node { name = Clean(o.props.Count > 1 ? o.props[1] : ""), up = parent, m = m }); foreach (long x in Kids(i, "Geometry")) geoms.Add((x, i, Mul(Move(V("GeometricTranslation")), Euler(V("GeometricRotation")), Size(V("GeometricScaling", 1))))); foreach (long k in Kids(i, "Model")) Add(k, place[i]);
            }
            foreach (long i in order) if (IsModel(i) && !(up.TryGetValue(i, out var u) && u.Any(IsModel))) Add(i, 0);
            var known = new Dictionary<long, int>();
            int SkinOf(long i)
            {
                if (known.TryGetValue(i, out int k)) return k; var o = ids[i]; var p = Props(o); var s = new Skin { name = Clean(o.props.Count > 1 ? o.props[1] : "") };
                foreach (var (t, how) in down.TryGetValue(i, out var l) ? l : none) if (ids.TryGetValue(t, out var x) && x.name == "Texture" && (how.Contains("Diffuse") || how.Contains("BaseColor") || how.ToLowerInvariant().Contains("base_color") || s.raw == null && s.file == "" && !Regex.IsMatch(how, "normal|bump|spec|emis|rough|metal", RegexOptions.IgnoreCase))) { var vid = Kids(t, "Video").Select(v => ids[v].Val("Content") as byte[]).FirstOrDefault(); s.raw = vid != null && vid.Length > 100 ? vid : null; s.file = x.Str("RelativeFilename") != "" ? x.Str("RelativeFilename") : x.Str("FileName"); }
                if ((p.TryGetValue("DiffuseColor", out var c) || p.TryGetValue("Diffuse", out c)) && c.Count > 2) s.color = new[] { Convert.ToDouble(c[0]), Convert.ToDouble(c[1]), Convert.ToDouble(c[2]) }; known[i] = M.skins.Count; M.skins.Add(s); return known[i];
            }
            foreach (var (id, owner, geo) in geoms)
            {
                var x = ids[id]; var P = x.Nums("Vertices"); var ix = x.Ints("PolygonVertexIndex"); if (P == null || ix == null || ix.Length < 3) continue; int n = ix.Length, count = P.Length / 3; var pts = new int[n]; var poly = new int[n]; var start = new List<int> { 0 };
                for (int i = 0, q = 0; i < n; i++) { bool last = ix[i] < 0; pts[i] = last ? ~ix[i] : ix[i]; if (pts[i] >= count) throw new InvalidDataException("FBX"); poly[i] = q; if (last) { q++; if (i + 1 < n) start.Add(i + 1); } }
                double[] nor = Layer(x, "LayerElementNormal", "Normals", "NormalsIndex", 3, pts, poly), uv = Layer(x, "LayerElementUV", "UV", "UVIndex", 2, pts, poly); var lm = x.Get("LayerElementMaterial"); var pm = lm?.Ints("Materials"); bool each = lm != null && lm.Str("MappingInformationType") == "ByPolygon" && pm != null && pm.Length >= start.Count;
                var sk = Kids(owner, "Material").Select(SkinOf).ToList(); if (sk.Count == 0) { sk.Add(M.skins.Count); M.skins.Add(new Skin { name = "leer" }); }
                var tri = new List<int>(); var mats = new List<int>(); for (int q = 0; q < start.Count; q++) { int a = start[q], m = (q + 1 < start.Count ? start[q + 1] : n) - a; for (int k = 1; k < m - 1; k++) { tri.Add(a); tri.Add(a + k); tri.Add(a + k + 1); mats.Add(sk[Math.Max(0, Math.Min(sk.Count - 1, each ? pm[q] : pm != null && pm.Length > 0 ? pm[0] : 0))]); } }
                // the four strongest bones of every point
                var part = new Part(); var hold = new List<(int b, double w)>[count]; var seen = new Dictionary<long, int>();
                foreach (long s in Kids(id, "Deformer")) foreach (long c in Kids(s, "Deformer"))
                    {
                        var c_ = ids[c]; var a = c_.Ints("Indexes"); var b = c_.Nums("Weights"); var l = Kids(c, "Model"); if (a == null || b == null || a.Length == 0 || l.Count == 0 || !place.TryGetValue(l[0], out int node)) continue;
                        if (!seen.TryGetValue(l[0], out int bone)) { var t = c_.Nums("Transform"); var m = new double[16]; for (int i = 0; i < 16; i++) m[i] = t[i % 4 * 4 + i / 4]; seen[l[0]] = bone = part.bones.Count; part.bones.Add((node, m)); }
                        for (int i = 0; i < Math.Min(a.Length, b.Length); i++) { if (b[i] <= 0 || a[i] < 0 || a[i] >= count) continue; var h = hold[a[i]] ??= new List<(int, double)>(4); int k = h.FindIndex(y => y.b == bone); if (k < 0) h.Add((bone, b[i])); else h[k] = (bone, h[k].w + b[i]); }
                    }
                int free = -1; for (int i = 0; i < count; i++) { if (hold[i] == null) { if (free < 0) { free = part.bones.Count; part.bones.Add((place[owner], One())); } hold[i] = new List<(int, double)> { (free, 1) }; } else if (hold[i].Count > 1) hold[i] = hold[i].OrderByDescending(y => y.w).Take(4).ToList(); }
                int c3 = tri.Count; part.pos = new double[c3 * 3]; part.nor = nor != null ? new double[c3 * 3] : null; part.uv = new double[c3 * 2]; part.j = new int[c3 * 4]; part.w = new double[c3 * 4]; part.skin = mats.ToArray(); var gi = Inverse(geo);
                for (int i = 0; i < c3; i++)
                {
                    int q = tri[i], v = pts[q]; for (int r = 0; r < 3; r++) { part.pos[i * 3 + r] = P[v * 3] * geo[r * 4] + P[v * 3 + 1] * geo[r * 4 + 1] + P[v * 3 + 2] * geo[r * 4 + 2] + geo[r * 4 + 3]; if (nor != null) part.nor[i * 3 + r] = nor[q * 3] * gi[r] + nor[q * 3 + 1] * gi[4 + r] + nor[q * 3 + 2] * gi[8 + r]; }
                    if (uv != null) { part.uv[i * 2] = uv[q * 2]; part.uv[i * 2 + 1] = uv[q * 2 + 1]; } var h = hold[v]; for (int k = 0; k < h.Count; k++) { part.j[i * 4 + k] = h[k].b; part.w[i * 4 + k] = h[k].w; }
                }
                if (c3 > 0) M.parts.Add(part);
            }
            return M;
        }

        // ------------------------------------------------------------------ the file for the game
        static void Smooth(Part p)
        {
            p.nor = new double[p.pos.Length]; double most = 1e-12; for (int a = 0; a < 3; a++) { double lo = double.MaxValue, hi = double.MinValue; for (int i = a; i < p.pos.Length; i += 3) { lo = Math.Min(lo, p.pos[i]); hi = Math.Max(hi, p.pos[i]); } most = Math.Max(most, hi - lo); }
            (long, long, long) Key(int i) => ((long)Math.Round(p.pos[i * 3] / most * 1e5), (long)Math.Round(p.pos[i * 3 + 1] / most * 1e5), (long)Math.Round(p.pos[i * 3 + 2] / most * 1e5)); var sum = new Dictionary<(long, long, long), double[]>();
            for (int i = 0; i + 2 < p.Count; i += 3) { double[] u = new double[3], v = new double[3]; for (int a = 0; a < 3; a++) { u[a] = p.pos[i * 3 + 3 + a] - p.pos[i * 3 + a]; v[a] = p.pos[i * 3 + 6 + a] - p.pos[i * 3 + a]; } var n = Cross(u, v); for (int k = 0; k < 3; k++) { if (!sum.TryGetValue(Key(i + k), out var s)) sum[Key(i + k)] = s = new double[3]; for (int a = 0; a < 3; a++) s[a] += n[a]; } }
            for (int i = 0; i < p.Count; i++) { var s = Unit(sum[Key(i)]); for (int a = 0; a < 3; a++) p.nor[i * 3 + a] = s[a]; }
        }
        static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; static double[] Unit(double[] v) { double l = Math.Max(1e-12, Math.Sqrt(Dot(v, v))); return new[] { v[0] / l, v[1] / l, v[2] / l }; }
        static double[] Sum(double[] a, double x, double[] b, double y, double[] c = null, double z = 0) { var r = new double[3]; for (int i = 0; i < 3; i++) r[i] = a[i] * x + b[i] * y + (c != null ? c[i] * z : 0); return r; }
        /// <summary>All corners as they stand there.</summary>
        static double[][] Posed(Model M)
        {
            var W = M.World(); return M.parts.Select(p =>
            {
                var T = p.bones.Select(b => Mul(W[b.node], b.bind)).ToArray(); var v = new double[p.pos.Length]; for (int i = 0; i < p.Count; i++)
                {
                    double all = 0; for (int k = 0; k < 4; k++) all += p.w[i * 4 + k]; for (int k = 0; k < 4; k++) { double w = p.w[i * 4 + k] / Math.Max(1e-9, all); if (w == 0) continue; var t = T[p.j[i * 4 + k]]; for (int r = 0; r < 3; r++) v[i * 3 + r] += w * (t[r * 4] * p.pos[i * 3] + t[r * 4 + 1] * p.pos[i * 3 + 1] + t[r * 4 + 2] * p.pos[i * 3 + 2] + t[r * 4 + 3]); }
                }
                return v;
            }).ToArray();
        }
        /// <summary>Unity counts x the other way round: everything is mirrored, the triangles turn.</summary>
        static void Mirror(Model M)
        {
            foreach (var n in M.nodes) n.m = MirrorX(n.m); foreach (var t in M.moves.SelectMany(m => m.tracks)) { if (t.place != null) for (int i = 0; i < t.place.Length; i += 3) t.place[i] = -t.place[i]; if (t.turn != null) for (int i = 0; i < t.turn.Length; i += 4) { t.turn[i + 1] = -t.turn[i + 1]; t.turn[i + 2] = -t.turn[i + 2]; } }
            foreach (var p in M.parts)
            {
                for (int i = 0; i < p.pos.Length; i += 3) { p.pos[i] = -p.pos[i]; p.nor[i] = -p.nor[i]; } for (int i = 0; i < p.bones.Count; i++) p.bones[i] = (p.bones[i].node, MirrorX(p.bones[i].bind));
                void Swap<T>(T[] a, int wide) { for (int t = 0; t + 2 < p.Count; t += 3) for (int k = 0; k < wide; k++) { int x = (t + 1) * wide + k, y = (t + 2) * wide + k; (a[x], a[y]) = (a[y], a[x]); } } Swap(p.nor, 3); Swap(p.uv, 2); Swap(p.j, 4); Swap(p.w, 4); Swap(p.pos, 3);
            }
        }
        /// <summary>Gaia's helmet lies far beside him in the file: it goes to the middle, onto his head.</summary>
        static void Helmet(Model M)
        {
            var W = M.World(); var V = Posed(M); for (int q = 0; q < M.parts.Count; q++)
            {
                var p = M.parts[q]; var v = V[q]; bool Head(int i) => M.nodes[p.bones[p.j[i * 4]].node].name.StartsWith("C02_Head", StringComparison.Ordinal); double far = 0; for (int i = 0; i < p.Count; i++) if (Head(i)) far = Math.Max(far, Math.Abs(v[i * 3])); if (far == 0) continue;
                var at = Enumerable.Range(0, p.Count).Where(i => Head(i) && Math.Abs(v[i * 3]) > far * .6).ToList(); if (at.Count == 0) continue; double mid = (at.Min(i => v[i * 3]) + at.Max(i => v[i * 3])) / 2; var T = p.bones.Select(b => Inverse(Mul(W[b.node], b.bind))).ToArray(); foreach (int i in at) { var t = T[p.j[i * 4]]; for (int r = 0; r < 3; r++) p.pos[i * 3 + r] -= t[r * 4] * mid; }
            }
        }
        /// <summary>The moths come with all legs stretched straight out to the sides. Bent like those of an insect they carry the body.</summary>
        static void Crawl(Model M)
        {
            var by = new Dictionary<string, int>(); for (int i = 0; i < M.nodes.Count; i++) if (!by.ContainsKey(M.nodes[i].name)) by[M.nodes[i].name] = i; if (!by.ContainsKey("Head01") || !by.ContainsKey("Tail02")) return;
            double[] At(int i) { var w = M.World()[i]; return new[] { w[3], w[7], w[11] }; } var fore = Sum(At(by["Head01"]), 1, At(by["Tail02"]), -1); fore[1] = 0; fore = Unit(fore); var high = new double[] { 0, 1, 0 };
            void Turn(int i, double[] a, double[] b)
            {
                a = Unit(a); b = Unit(b); var v = Cross(a, b); double c = Dot(a, b); var K = new[] { 0, -v[2], v[1], 0, v[2], 0, -v[0], 0, -v[1], v[0], 0, 0, 0, 0, 0, 0 }; var K2 = Mul(K, K); var R = One(); for (int k = 0; k < 16; k++) R[k] += K[k] + K2[k] / (1 + c);
                var W = M.World(); var w = W[i]; M.nodes[i].m = Mul(Inverse(W[M.nodes[i].up]), Move(w[3], w[7], w[11]), R, Move(-w[3], -w[7], -w[11]), w);
            }
            foreach (var name in by.Keys.Where(n => Regex.IsMatch(n, @"^[LR]_0\d_UpLeg01$")).OrderBy(n => n, StringComparer.Ordinal).ToList())
            {
                string q = name.Substring(0, 5); int up = by[name]; if (!by.TryGetValue(q + "Leg01", out int low) || !by.TryGetValue(q + "Foot01", out int foot)) continue; var side = Sum(At(foot), 1, At(up), -1); side[1] = 0; side = Unit(Sum(side, 1, fore, -Dot(side, fore)));
                bool scythe = by.ContainsKey(q + "Leg02"); double f = scythe ? .9 : name[3] == '1' ? .55 : -.75; if (!by.ContainsKey("L_03_Leg02") && name[3] != '1') f = name[3] == '2' ? 0 : -.8; Turn(up, Sum(At(low), 1, At(up), -1), Sum(side, .8, high, .35, fore, f)); Turn(low, Sum(At(foot), 1, At(low), -1), Sum(side, .5, high, -(scythe ? .35 : .8), fore, f * .8));
            }
        }
        /// <summary>Place, turn and size out of a matrix.</summary>
        static void Split(double[] m, out double[] p, out double[] q, out double[] k)
        {
            p = new[] { m[3], m[7], m[11] }; var c = new double[3][]; k = new double[3]; for (int i = 0; i < 3; i++) { c[i] = new[] { m[i], m[4 + i], m[8 + i] }; k[i] = Math.Sqrt(Dot(c[i], c[i])); } if (Dot(Cross(c[0], c[1]), c[2]) < 0) k[0] = -k[0]; for (int i = 0; i < 3; i++) for (int r = 0; r < 3; r++) c[i][r] /= Math.Abs(k[i]) < 1e-12 ? 1 : k[i];
            c[0] = Unit(c[0]); c[1] = Unit(Sum(c[1], 1, c[0], -Dot(c[0], c[1]))); var z = Cross(c[0], c[1]); c[2] = z; double xx = c[0][0], yy = c[1][1], zz = c[2][2]; var l = new[] { 1 + xx - yy - zz, 1 - xx + yy - zz, 1 - xx - yy + zz, 1 + xx + yy + zz }; int n = Array.IndexOf(l, l.Max()); double s = 2 * Math.Sqrt(Math.Max(1e-12, l[n]));
            double a = (c[1][2] - c[2][1]) / s, b = (c[2][0] - c[0][2]) / s, d = (c[0][1] - c[1][0]) / s, xy = (c[1][0] + c[0][1]) / s, xz = (c[2][0] + c[0][2]) / s, yz = (c[2][1] + c[1][2]) / s; q = n == 0 ? new[] { s / 4, xy, xz, a } : n == 1 ? new[] { xy, s / 4, yz, b } : n == 2 ? new[] { xz, yz, s / 4, d } : new[] { a, b, d, s / 4 };
        }
        struct Corner : IEquatable<Corner>
        {
            public float a, b, c, d, e, f, g, h, i, j, k, l; public int m, n, o, p;
            public bool Equals(Corner x) => a == x.a && b == x.b && c == x.c && d == x.d && e == x.e && f == x.f && g == x.g && h == x.h && i == x.i && j == x.j && k == x.k && l == x.l && m == x.m && n == x.n && o == x.o && p == x.p; public override bool Equals(object x) => x is Corner y && Equals(y);
            public override int GetHashCode() { int r = a.GetHashCode(); r = r * 31 + b.GetHashCode(); r = r * 31 + c.GetHashCode(); r = r * 31 + d.GetHashCode(); r = r * 31 + e.GetHashCode(); r = r * 31 + g.GetHashCode(); r = r * 31 + h.GetHashCode(); return r * 31 + m; }
        }
        /// <summary>The movements the game knows, by the names people give them. Without one for standing the calmest that ends the way it begins is taken; without any at all the game moves the bones itself.</summary>
        static Recording[] Named(List<Recording> all)
        {
            Recording By(string n) => all.Find(m => Regex.IsMatch(m.name, @"(^|[|_ .])" + n + "$", RegexOptions.IgnoreCase)); var idle = By("idle") ?? all.Find(m => m.name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0);
            if (idle == null) { double least = double.MaxValue; foreach (var m in all) { double gap = 0, move = 0; int n = 0; foreach (var t in m.tracks) if (t.turn != null && t.turn.Length > 4) for (int a = 0; a < 4; a++, n++) { float lo = 9, hi = -9; for (int i = a; i < t.turn.Length; i += 4) { lo = Math.Min(lo, t.turn[i]); hi = Math.Max(hi, t.turn[i]); } gap += Math.Abs(t.turn[t.turn.Length - 4 + a] - t.turn[a]); move += hi - lo; } if (n == 0 || m.length < 1 || move / n < .0005) continue; double s = (gap * 6 + move) / n; if (s < least) { least = s; idle = m; } } }
            if (idle == null) return new Recording[0]; var l = new List<Recording>(); void Take(Recording m, string n, bool loop) { if (m != null) l.Add(new Recording { name = n, length = m.length, steps = m.steps, loop = loop, tracks = m.tracks }); } Take(idle, "idle", true);
            foreach (var w in new[] { "attack", "defense|guard", "summon|cheer|power", "hit", "death|die", "effect|power", "look" }) { var n = w.Split('|'); Take(n.Select(By).FirstOrDefault(m => m != null && m != idle), n[0], n[0] == "defense"); } return l.ToArray();
        }
        /// <summary>How high and how wide it is while it stands there, 1 = as high as without a movement. What sticks out thinly, a spear or a tail, counts less.</summary>
        static (double high, double wide) Measure(Model M, ModelFile f, Recording idle, double k)
        {
            var rest = M.nodes.Select(n => n.m).ToArray(); double high = 0, mean = 0, most = 0; const int Times = 6;
            for (int q = 0; q < Times; q++)
            {
                int at = q * (idle.steps - 1) / Times; double[] Of(float[] v, float[] none, int n) { v ??= none; int o = v.Length > n ? at * n : 0; return Enumerable.Range(o, n).Select(i => (double)v[i]).ToArray(); }
                foreach (var t in idle.tracks) { var n = f.nodes[t.node]; M.nodes[t.node].m = Mul(Move(Of(t.place, n.at, 3)), Turned(Of(t.turn, n.turn, 4)), Size(Of(t.size, n.size, 3))); }
                var V = Posed(M); double[] Axis(int a) { var l = V.SelectMany(v => Enumerable.Range(0, v.Length / 3).Select(i => v[i * 3 + a])).ToArray(); Array.Sort(l); return l; } double Span(double[] l, double cut) => l[(int)((l.Length - 1) * (1 - cut))] - l[(int)((l.Length - 1) * cut)];
                double[] x = Axis(0), y = Axis(1), z = Axis(2); high += Span(y, 0) * k / Times; double w = Math.Max(Span(x, .02) * 1.1, Math.Max(Span(x, 0) * .75, Span(z, .04) * .55)) * k; mean += w / Times; most = Math.Max(most, w);
            }
            for (int i = 0; i < rest.Length; i++) M.nodes[i].m = rest[i]; return (high, (mean + most) / 2);
        }
        static double[] Turned(double[] q) { double x = q[0], y = q[1], z = q[2], w = q[3], l = Math.Sqrt(x * x + y * y + z * z + w * w); if (l < 1e-9) return One(); x /= l; y /= l; z /= l; w /= l; return new[] { 1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 0, 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 0, 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y), 0, 0, 0, 0, 1 }; }
        static (ModelFile file, (double high, double wide) shape) Write(Model M, int card, Func<Skin, ModelFile.Pic> picture)
        {
            if (M.parts.Count == 0) throw new InvalidDataException("keine Oberflaeche"); foreach (var p in M.parts) if (p.nor == null) Smooth(p); Mirror(M); if (card == 6368038) Helmet(M); else if (card == 14141448 || card == 48579379) Crawl(M); var V = Posed(M);
            double[] lo = { 1e300, 1e300, 1e300 }, hi = { -1e300, -1e300, -1e300 }, bl = (double[])lo.Clone(), bh = (double[])hi.Clone(); foreach (var v in V) for (int i = 0; i < v.Length; i++) { if (double.IsNaN(v[i]) || double.IsInfinity(v[i])) throw new InvalidDataException("keine Hoehe"); lo[i % 3] = Math.Min(lo[i % 3], v[i]); hi[i % 3] = Math.Max(hi[i % 3], v[i]); }
            double high = hi[1] - lo[1]; if (high < 1e-9) throw new InvalidDataException("keine Hoehe"); bool arms = M.nodes.Any(n => Regex.IsMatch(n.name, "^[LR]_UpLeg", RegexOptions.IgnoreCase)); var arm = new bool[M.nodes.Count]; for (int i = 0; i < arm.Length; i++) arm[i] = Regex.IsMatch(M.nodes[i].name, @"^[LR]_(\d\d_)?Arm\d*$", RegexOptions.IgnoreCase) || M.nodes[i].up >= 0 && arm[M.nodes[i].up];
            if (arms) for (int q = 0; q < V.Length; q++) { var p = M.parts[q]; for (int i = 0; i < p.Count; i++) if (!arm[p.bones[p.j[i * 4]].node]) for (int a = 0; a < 3; a++) { bl[a] = Math.Min(bl[a], V[q][i * 3 + a]); bh[a] = Math.Max(bh[a], V[q][i * 3 + a]); } } if (bh[0] < bl[0]) { bl = lo; bh = hi; }      // the arms of a figure that stretches them out do not count for its width
            double k = 1 / high, wide = Math.Max(bh[0] - bl[0], (bh[2] - bl[2]) * .6) * k + (arms && bh[0] - bl[0] < (hi[0] - lo[0]) * .8 ? .15 : 0);
            // one mesh out of all parts: equal corners become one, only bones that hold something stay
            var bones = new List<(int node, double[] bind)>(); var seen = new Dictionary<string, int>(); var rows = new List<Corner>(); var index = new Dictionary<Corner, int>(); var tris = new SortedDictionary<int, List<int>>();
            foreach (var p in M.parts)
            {
                var m = Enumerable.Repeat(-1, p.bones.Count).ToArray(); int Bone(int b) { if (m[b] >= 0) return m[b]; var (node, bind) = p.bones[b]; double most = bind.Max(x => Math.Abs(x)) + 1e-12; var key = node + "|" + string.Join("|", bind.Select(x => (long)Math.Round(x / most * 1e5))); if (!seen.TryGetValue(key, out int n)) { seen[key] = n = bones.Count; bones.Add((node, bind)); } return m[b] = n; }
                for (int i = 0; i < p.Count; i++)
                {
                    double all = 0; for (int q = 0; q < 4; q++) all += p.w[i * 4 + q]; all = Math.Max(1e-9, all); int J(int q) => p.w[i * 4 + q] > 0 ? Bone(p.j[i * 4 + q]) : 0; float W(int q) => (float)(p.w[i * 4 + q] / all);
                    var c = new Corner { a = (float)p.pos[i * 3], b = (float)p.pos[i * 3 + 1], c = (float)p.pos[i * 3 + 2], d = (float)p.nor[i * 3], e = (float)p.nor[i * 3 + 1], f = (float)p.nor[i * 3 + 2], g = (float)p.uv[i * 2], h = (float)p.uv[i * 2 + 1], i = W(0), j = W(1), k = W(2), l = W(3), m = J(0), n = J(1), o = J(2), p = J(3) };
                    if (!index.TryGetValue(c, out int at)) { index[c] = at = rows.Count; rows.Add(c); } int s = p.skin[i / 3]; if (!tris.TryGetValue(s, out var l)) tris[s] = l = new List<int>(); l.Add(at);
                }
            }
            float[] F(params double[] x) => Array.ConvertAll(x, v => (float)v); var o = new ModelFile { scale = (float)k, at = F(-(bl[0] + bh[0]) / 2 * k, -lo[1] * k, -(bl[2] + bh[2]) / 2 * k), wide = (float)wide, bones = bones.Select(b => b.node).ToArray() };
            o.nodes = M.nodes.Select(n => { Split(n.m, out var p, out var q, out var s); return new ModelFile.Node { name = n.name, up = n.up, at = F(p), turn = F(q), size = F(s) }; }).ToArray(); o.bind = bones.SelectMany(b => Enumerable.Range(0, 16).Select(i => (float)b.bind[i % 4 * 4 + i / 4])).ToArray();
            o.pos = rows.SelectMany(c => new[] { c.a, c.b, c.c }).ToArray(); o.nor = rows.SelectMany(c => new[] { c.d, c.e, c.f }).ToArray(); o.uv = rows.SelectMany(c => new[] { c.g, c.h }).ToArray(); o.j = rows.SelectMany(c => new[] { c.m, c.n, c.o, c.p }).ToArray(); o.w = rows.SelectMany(c => new[] { c.i, c.j, c.k, c.l }).ToArray();
            var pics = new List<ModelFile.Pic>(); var known = new List<byte[]>(); o.parts = tris.Select(t => { var s = M.skins[t.Key]; var pic = picture(s); int at = -1; if (pic.raw != null && (at = known.IndexOf(pic.raw)) < 0) { at = pics.Count; pics.Add(pic); known.Add(pic.raw); } return new ModelFile.Part { pic = at, color = at >= 0 ? F(1, 1, 1, 1) : F(s.color[0], s.color[1], s.color[2], 1), tri = t.Value.ToArray() }; }).ToArray(); o.pics = pics.ToArray();
            o.moves = Named(M.moves); var idle = o.moves.FirstOrDefault(m => m.name == "idle"); return (o, idle != null ? Measure(M, o, idle, k) : (1, wide));
        }

        // ------------------------------------------------------------------ a whole archive
        static string Dir(string f) { int i = f.LastIndexOf('/'); return i < 0 ? "" : f.Substring(0, i); } static string Stem(string f) { f = f.Substring(f.LastIndexOf('/') + 1); int i = f.LastIndexOf('.'); return i < 0 ? f : f.Substring(0, i); }
        /// <summary>The right picture for a surface: by the name of its material (mat_X -> tex_X_def), else the one the file names, else the only one there is.</summary>
        static int Picture_(Skin s, List<(int i, string stem, string file)> near)
        {
            string want = "tex_" + Regex.Replace(s.name, "^mat_", "").ToLowerInvariant() + "_def", most = Regex.Replace(want, @"_\d+_def$", "_"); int At(Func<(int i, string stem, string file), bool> f) { foreach (var x in near) if (f(x)) return x.i; return -1; }
            int k = At(x => x.stem == want); if (k < 0) k = At(x => x.stem.StartsWith(most, StringComparison.Ordinal) && x.stem.EndsWith("_def", StringComparison.Ordinal)); if (k < 0 && s.file != "") { var name = s.file.Split('/', '\\').Last().ToLowerInvariant(); k = At(x => x.file == name); } if (k >= 0 || s.raw != null) return k;
            var plain = near.Where(x => !Regex.IsMatch(x.file, @"_msk|_mask|_n(ormal)?\.|\dn\.|eff_|metal|rough|occl|emis|screenshot|preview|thumb")).ToList(); return plain.Count == 1 ? plain[0].i : -1;
        }
        /// <summary>Pictures that are no PNG (JPEG in a GLB): only the game can read them, on its main thread.</summary>
        public static Func<byte[], Picture> Decode;
        /// <summary>One model of an archive (box null: a file of its own, whose content is given) becomes the file to. Gives back its height and width.</summary>
        static (double high, double wide) Convert_(Box box, int at, int card, string to, Action<string> log, byte[] alone = null)
        {
            var near = new List<(int i, string stem, string file)>(); if (box != null) near = box.names.Select((n, i) => (n, i)).Where(x => x.n.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || Decode != null && Regex.IsMatch(x.n, @"\.jpe?g$", RegexOptions.IgnoreCase)).Where(x => at < 0 || Dir(x.n) == Dir(box.names[at]) || Dir(x.n).StartsWith(Dir(box.names[at]) + "/", StringComparison.Ordinal) || Dir(box.names[at]) == "").OrderBy(x => x.n, StringComparer.Ordinal).Select(x => (x.i, Stem(x.n).ToLowerInvariant(), x.n.Substring(x.n.LastIndexOf('/') + 1).ToLowerInvariant())).ToList();
            var ready = new Dictionary<int, ModelFile.Pic>(); var inside = new Dictionary<byte[], ModelFile.Pic>();
            ModelFile.Pic Pack(byte[] raw) { try { var p = raw.Length > 8 && raw[0] == 0x89 && raw[1] == 'P' ? Picture.Png(raw) : Decode?.Invoke(raw) ?? throw new InvalidDataException("unbekannte Art"); var (w, h, n, d) = p.Astc(1024); return new ModelFile.Pic { w = w, h = h, mips = n, grain = 4, raw = d }; } catch (InvalidDataException e) { log(card + " Bild: " + e.Message); return default; } }
            ModelFile.Pic Pic(Skin s) { int k = Picture_(s, near); ModelFile.Pic r; if (k < 0) { if (s.raw == null) return default; if (!inside.TryGetValue(s.raw, out r)) inside[s.raw] = r = Pack(s.raw); return r; } if (!ready.TryGetValue(k, out r)) ready[k] = r = Pack(box.Read(k)); return r; }
            var file = alone ?? box.Read(at); var (data, shape) = Write(file.Length > 4 && file[0] == 'g' && file[1] == 'l' ? LoadGlb(file) : Load(file), card, Pic); File.WriteAllBytes(to + ".halb", data.Save()); if (File.Exists(to)) File.Delete(to); File.Move(to + ".halb", to); return shape;
        }
        /// <summary>One monster: a .glb or .fbx, or an archive with one in it and its pictures. Gives back its line for lokal.txt.</summary>
        public static string One(string file, int card, string folder, Action<string> log)
        {
            string to = Path.Combine(folder, card + ".bdm"); (double high, double wide) shape; if (!Regex.IsMatch(file, @"\.(zip|rar)$", RegexOptions.IgnoreCase)) shape = Convert_(null, -1, card, to, log, File.ReadAllBytes(file));
            else using (var box = Box.Open(file)) { int at = box.names.Select((n, i) => (n, i)).Where(x => Regex.IsMatch(x.n, @"\.(glb|fbx)$", RegexOptions.IgnoreCase)).OrderBy(x => !Stem(x.n).EndsWith("J", StringComparison.Ordinal)).ThenBy(x => x.n, StringComparer.Ordinal).Select(x => x.i).DefaultIfEmpty(-1).First(); if (at < 0) throw new InvalidDataException("Kein 3D-Modell (.glb, .fbx) darin"); shape = Convert_(box, at, card, to, log); }
            return FormattableString.Invariant($"{card} {shape.high:0.000} {shape.wide:0.000}");
        }
        /// <summary>A name the way it is compared: small letters, nothing but letters and digits, "Abgestimmter Magier (1)" is the first one again.</summary>
        public static string Plain(string s)
        {
            s = Regex.Replace(s, @"\s*\(\d+\)$", "").Replace("ß", "ss"); var b = new StringBuilder(); foreach (char c in s.ToLowerInvariant()) { int k = "äöüáàâéèêíìîóòôúùûñç".IndexOf(c); char d = k >= 0 ? "aouaaaeeeiiiooouuunc"[k] : c; if (d >= 'a' && d <= 'z' || d >= '0' && d <= '9') b.Append(d); } return b.ToString();
        }
        /// <summary>codes: file number -> card ("cross-duel.txt"). Every model of a card in the game becomes folder/ID.bdm; what is there already (an earlier start that was cut off) is not made again. hold: wait a little (a duel is on).
        /// Returns the lines for lokal.txt: height and width of the models the game does not know by itself.</summary>
        public static List<string> Make(string archive, Dictionary<string, int> codes, string folder, Action<float> progress, Func<bool> hold, Action<string> log)
        {
            using var box = Box.Open(archive); var jobs = new Dictionary<int, int>(); var file = new Regex(@"^(\d{5})_\d\d[A-Z]"); var all = box.names.Select((n, i) => (n, i)).ToList();
            foreach (var d in all.Where(x => x.n.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).GroupBy(x => Dir(x.n))) foreach (var x in d.OrderBy(x => !Stem(x.n).EndsWith("J", StringComparison.Ordinal)).ThenBy(x => x.n, StringComparer.Ordinal)) { var m = file.Match(Stem(x.n)); if (m.Success && codes.TryGetValue(m.Groups[1].Value, out int card) && !jobs.ContainsKey(card)) jobs[card] = x.i; }      // 01J is the original look, 01A another one
            if (jobs.Count == 0) throw new InvalidDataException("keine Cross-Duel-Modelle"); int done = 0, made = 0; Exception bad = null;
            foreach (var job in jobs)
            {
                while (hold()) Thread.Sleep(500); var to = Path.Combine(folder, job.Key + ".bdm");
                if (File.Exists(to)) made++;
                else
                    try
                    {
                        Convert_(box, job.Value, job.Key, to, log); made++;
                    }
                    catch (IOException e) when (!(e is EndOfStreamException)) { log(job.Key + ": " + e.Message); throw; }      // no space: the others would fail as well
                    catch (Exception e) { bad = e; log(job.Key + " " + box.names[job.Value] + ": " + e.GetType().Name + " " + e.Message); }
                progress(++done / (float)jobs.Count);
            }
            if (made == 0) throw bad; if (made < jobs.Count) log($"{jobs.Count - made} von {jobs.Count} Modellen gingen nicht"); const int Ultimate = 23995346;      // its usual size was measured in a movement that only the Unity way brings along
            var own = new List<string>(); string u = Path.Combine(folder, Ultimate + ".bdm"); if (File.Exists(u)) own.Add(FormattableString.Invariant($"{Ultimate} 1.000 {ModelFile.Load(File.ReadAllBytes(u)).wide:0.000}")); return own;
        }
    }
}
