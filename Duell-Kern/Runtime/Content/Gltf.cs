using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Duell
{
    public static partial class ModelMaker
    {
        // ------------------------------------------------------------------ GLB: one file with everything in it
        /// <summary>Just enough JSON: Dictionary, List, string, double, bool, null.</summary>
        class Json
        {
            readonly string s; int i; Json(string t) { s = t; } public static object Read(string t) => new Json(t).Value(0);
            void Gap() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; } char Next() { Gap(); return i < s.Length ? s[i] : throw new EndOfStreamException("JSON"); }
            object Value(int deep)
            {
                if (deep > 100) throw new InvalidDataException("JSON"); char c = Next();
                if (c == '{') { i++; var d = new Dictionary<string, object>(); if (Next() == '}') { i++; return d; } while (true) { Next(); var k = Word(); if (Next() != ':') throw new InvalidDataException("JSON"); i++; d[k] = Value(deep + 1); c = Next(); i++; if (c == '}') return d; if (c != ',') throw new InvalidDataException("JSON"); } }
                if (c == '[') { i++; var l = new List<object>(); if (Next() == ']') { i++; return l; } while (true) { l.Add(Value(deep + 1)); c = Next(); i++; if (c == ']') return l; if (c != ',') throw new InvalidDataException("JSON"); } }
                if (c == '"') return Word(); int a = i; while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.')) i++; var w = s.Substring(a, i - a); return w == "true" ? true : w == "false" ? false : w == "null" ? null : (object)double.Parse(w, NumberStyles.Float, CultureInfo.InvariantCulture);
            }
            string Word()
            {
                if (s[i++] != '"') throw new InvalidDataException("JSON"); var b = new StringBuilder();
                while (true) { if (i >= s.Length) throw new EndOfStreamException("JSON"); char c = s[i++]; if (c == '"') return b.ToString(); if (c != '\\') { b.Append(c); continue; } c = s[i++]; if (c == 'u') { b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; } else b.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c == 'r' ? '\r' : c == 'b' ? '\b' : c == 'f' ? '\f' : c); }
            }
        }
        static object Of(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static List<object> Items(object o, string k) => Of(o, k) as List<object> ?? new List<object>(); static int Int(object o, string k, int none = -1) => Of(o, k) is double d ? (int)d : none;
        static double[] Row(object o, string k, params double[] none) => Of(o, k) is List<object> l && l.Count == none.Length ? l.Select(x => (double)x).ToArray() : none;
        static Model LoadGlb(byte[] f)
        {
            if (f.Length < 20 || f[0] != 'g' || f[1] != 'l' || f[2] != 'T' || f[3] != 'F') throw new InvalidDataException("kein GLB"); object j = null; int bin = -1, binEnd = 0;
            for (int o = 12; o + 8 <= f.Length;) { int n = BitConverter.ToInt32(f, o); if (n < 0 || n > f.Length - o - 8) throw new EndOfStreamException("GLB"); if (f[o + 4] == 'J') j = Json.Read(Encoding.UTF8.GetString(f, o + 8, n)); else if (bin < 0) { bin = o + 8; binEnd = bin + n; } o += 8 + n; }
            if (Items(j, "extensionsRequired").Any(x => (x as string ?? "").Contains("compression"))) throw new InvalidDataException("GLB ist komprimiert gespeichert (Draco/Meshopt), bitte ohne Kompression speichern");
            List<object> views = Items(j, "bufferViews"), nodes = Items(j, "nodes"), mats = Items(j, "materials"), skins = Items(j, "skins"); (int at, int n, int step) View(int i) { var v = views[i]; int at = bin + Int(v, "byteOffset", 0), n = Int(v, "byteLength", 0); if (bin < 0 || Int(v, "buffer", 0) != 0 || n < 0 || at < bin || n > binEnd - at) throw new InvalidDataException("GLB"); return (at, n, Int(v, "byteStride", 0)); }
            double Num(int kind, int o) => kind switch { 5120 => (sbyte)f[o], 5121 => f[o], 5122 => BitConverter.ToInt16(f, o), 5123 => BitConverter.ToUInt16(f, o), 5125 => BitConverter.ToUInt32(f, o), 5126 => BitConverter.ToSingle(f, o), _ => throw new InvalidDataException("GLB") };
            int Bytes(int kind) => kind < 5122 ? 1 : kind < 5124 ? 2 : 4;
            double[] Acc(int i, int wide)
            {
                var a = Items(j, "accessors")[i]; int kind = Int(a, "componentType"), n = Int(a, "count"), w = Of(a, "type") as string switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, "MAT4" => 16, _ => 0 }, one = Bytes(kind); if (w != wide || n < 0 || n > 1 << 24) throw new InvalidDataException("GLB"); var r = new double[n * w];
                void Fill(int view, int from, Func<int, int> to, int count, int k_, int w_, double[] goal) { var (at, len, step) = View(view); int o1 = Bytes(k_); if (step == 0) step = o1 * w_; if (count > 0 && from + (count - 1L) * step + o1 * w_ > len) throw new InvalidDataException("GLB"); for (int q = 0; q < count; q++) for (int c = 0; c < w_; c++) goal[to(q) * w_ + c] = Num(k_, at + from + q * step + c * o1); }
                if (Of(a, "bufferView") != null) Fill(Int(a, "bufferView"), Int(a, "byteOffset", 0), q => q, n, kind, w, r);
                if (Of(a, "sparse") is object s) { int m = Int(s, "count"); var ix = new double[m]; Fill(Int(Of(s, "indices"), "bufferView"), Int(Of(s, "indices"), "byteOffset", 0), q => q, m, Int(Of(s, "indices"), "componentType"), 1, ix); Fill(Int(Of(s, "values"), "bufferView"), Int(Of(s, "values"), "byteOffset", 0), q => (int)ix[q], m, kind, w, r); }
                if (Of(a, "normalized") is bool b && b) { double most = kind switch { 5120 => 127, 5121 => 255, 5122 => 32767, 5123 => 65535, _ => 1 }; for (int q = 0; q < r.Length; q++) r[q] /= most; } return r;
            }
            var M = new Model(); M.nodes.Add(new Node { name = "Wurzel", up = -1, m = One() }); var place = new Dictionary<int, int>(); var kids = new HashSet<int>(nodes.SelectMany(n => Items(n, "children")).Select(x => (int)(double)x));
            double[] Sides(double[] l) { var m = new double[16]; for (int k = 0; k < 16; k++) m[k] = l[k % 4 * 4 + k / 4]; return m; }
            void Add(int i, int up)
            {
                if (place.ContainsKey(i)) return; var n = nodes[i]; double[] m; if (Of(n, "matrix") != null) m = Sides(Row(n, "matrix", new double[16]));
                else m = Mul(Move(Row(n, "translation", 0, 0, 0)), Turned(Row(n, "rotation", 0, 0, 0, 1)), Size(Row(n, "scale", 1, 1, 1)));
                place[i] = M.nodes.Count; M.nodes.Add(new Node { name = Of(n, "name") as string ?? "node" + i, up = up, m = m }); foreach (var k in Items(n, "children")) Add((int)(double)k, place[i]);
            }
            for (int i = 0; i < nodes.Count; i++) if (!kids.Contains(i)) Add(i, 0);
            var pics = new Dictionary<int, byte[]>(); foreach (var m in mats)
            {
                var p = Of(m, "pbrMetallicRoughness"); var t = Of(p, "baseColorTexture") ?? Of(Of(Of(m, "extensions"), "KHR_materials_pbrSpecularGlossiness"), "diffuseTexture"); byte[] raw = null;
                if (t != null && Int(Items(j, "textures")[Int(t, "index")], "source") is int src && src >= 0) { if (!pics.TryGetValue(src, out raw)) { var im = Items(j, "images")[src]; if (Of(im, "bufferView") != null) { var (at, n, _) = View(Int(im, "bufferView")); raw = new byte[n]; Array.Copy(f, at, raw, 0, n); } else if (Of(im, "uri") is string u && u.StartsWith("data:", StringComparison.Ordinal)) raw = Convert.FromBase64String(u.Substring(u.IndexOf(',') + 1)); pics[src] = raw; } }
                var c = Row(p, "baseColorFactor", 1, 1, 1, 1); M.skins.Add(new Skin { name = Of(m, "name") as string ?? "mat" + M.skins.Count, raw = raw, color = c.Take(3).Select(x => Math.Pow(Math.Max(0, Math.Min(1, x)), 1 / 2.2)).ToArray() });
            }
            M.skins.Add(new Skin { name = "leer" });
            foreach (var at_ in place.OrderBy(x => x.Key))
            {
                var n = nodes[at_.Key]; if (Of(n, "mesh") == null) continue;
                foreach (var p in Items(Items(j, "meshes")[Int(n, "mesh")], "primitives"))
                {
                    var a = Of(p, "attributes"); if (Int(p, "mode", 4) != 4 || Of(a, "POSITION") == null) continue; double[] P = Acc(Int(a, "POSITION"), 3), nor = Of(a, "NORMAL") != null ? Acc(Int(a, "NORMAL"), 3) : null, uv = Of(a, "TEXCOORD_0") != null ? Acc(Int(a, "TEXCOORD_0"), 2) : null, J = null, W = null; int count = P.Length / 3;
                    var ix = Of(p, "indices") != null ? Array.ConvertAll(Acc(Int(p, "indices"), 1), x => (int)x) : Enumerable.Range(0, count).ToArray(); int c3 = ix.Length / 3 * 3; if (c3 == 0) continue; var part = new Part { pos = new double[c3 * 3], nor = nor != null ? new double[c3 * 3] : null, uv = new double[c3 * 2], j = new int[c3 * 4], w = new double[c3 * 4], skin = Enumerable.Repeat(Int(p, "material", M.skins.Count - 1), c3 / 3).ToArray() };
                    if (Of(n, "skin") != null && Of(a, "JOINTS_0") != null) { var s = skins[Int(n, "skin")]; var joints = Items(s, "joints"); var inv = Of(s, "inverseBindMatrices") != null ? Acc(Int(s, "inverseBindMatrices"), 16) : null; for (int k = 0; k < joints.Count; k++) part.bones.Add((place[(int)(double)joints[k]], inv != null ? Sides(inv.Skip(k * 16).Take(16).ToArray()) : One())); J = Acc(Int(a, "JOINTS_0"), 4); W = Acc(Int(a, "WEIGHTS_0"), 4); } else part.bones.Add((at_.Value, One()));
                    for (int i = 0; i < c3; i++)
                    {
                        int v = ix[i]; if (v < 0 || v >= count) throw new InvalidDataException("GLB"); for (int r = 0; r < 3; r++) { part.pos[i * 3 + r] = P[v * 3 + r]; if (nor != null) part.nor[i * 3 + r] = nor[v * 3 + r]; } if (uv != null) { part.uv[i * 2] = uv[v * 2]; part.uv[i * 2 + 1] = 1 - uv[v * 2 + 1]; }
                        if (J == null) part.w[i * 4] = 1; else for (int k = 0; k < 4; k++) { int b = (int)J[v * 4 + k]; if (b >= part.bones.Count) throw new InvalidDataException("GLB"); part.j[i * 4 + k] = b; part.w[i * 4 + k] = W[v * 4 + k]; }
                    }
                    M.parts.Add(part);
                }
            }
            foreach (var a in Items(j, "animations")) if (Movement(a) is Recording r) M.moves.Add(r); return M;

            // a movement: every channel moves one bone, its keys may lie anywhere; here they become poses at equal distances
            Recording Movement(object a)
            {
                var keys = new Dictionary<int, double[]>(); double[] Get(int i, int wide) { if (!keys.TryGetValue(i, out var v)) keys[i] = v = Acc(i, wide); return v; } var s = Items(a, "samplers"); double lo = double.MaxValue, hi = double.MinValue; var l = new List<(int node, string what, double[] t, double[] v, string how)>();
                foreach (var c in Items(a, "channels")) { var g = Of(c, "target"); string what = Of(g, "path") as string; if (!place.TryGetValue(Int(g, "node"), out int node) || what != "translation" && what != "rotation" && what != "scale") continue; var q = s[Int(c, "sampler")]; var t = Get(Int(q, "input"), 1); if (t.Length == 0) continue; var v = Get(Int(q, "output"), what == "rotation" ? 4 : 3); string how = Of(q, "interpolation") as string ?? "LINEAR"; if (v.Length != t.Length * (what == "rotation" ? 4 : 3) * (how == "CUBICSPLINE" ? 3 : 1)) throw new InvalidDataException("GLB"); l.Add((node, what, t, v, how)); lo = Math.Min(lo, t[0]); hi = Math.Max(hi, t[t.Length - 1]); }
                if (l.Count == 0 || !(hi - lo > .05) || hi - lo > 120) return null; int steps = (int)Math.Ceiling((hi - lo) * 30 - 1e-4) + 1; var by = new SortedDictionary<int, Recording.Track>();
                foreach (var (node, what, t, v, how) in l)
                {
                    int n = what == "rotation" ? 4 : 3, k = 0; var o = new float[steps * n];
                    for (int i = 0; i < steps; i++)
                    {
                        double at = lo + (hi - lo) * i / (steps - 1); while (k + 1 < t.Length && t[k + 1] <= at) k++; int b = Math.Min(t.Length - 1, k + 1); double d = t[b] - t[k], f = d > 0 ? Math.Max(0, Math.Min(1, (at - t[k]) / d)) : 0, sum = 0, sign = 1; var r = new double[n];
                        if (how == "CUBICSPLINE") { double f2 = f * f, f3 = f2 * f; for (int c = 0; c < n; c++) r[c] = (2 * f3 - 3 * f2 + 1) * v[(k * 3 + 1) * n + c] + d * (f3 - 2 * f2 + f) * v[(k * 3 + 2) * n + c] + (3 * f2 - 2 * f3) * v[(b * 3 + 1) * n + c] + d * (f3 - f2) * v[b * 3 * n + c]; }
                        else { if (how == "STEP") f = 0; if (n == 4) { double dot = 0; for (int c = 0; c < 4; c++) dot += v[k * 4 + c] * v[b * 4 + c]; if (dot < 0) sign = -1; } for (int c = 0; c < n; c++) r[c] = v[k * n + c] * (1 - f) + v[b * n + c] * f * sign; }
                        if (n == 4) { double dot = 0; for (int c = 0; c < 4; c++) { sum += r[c] * r[c]; if (i > 0) dot += r[c] * o[(i - 1) * 4 + c]; } sum = Math.Sqrt(Math.Max(1e-12, sum)) * (dot < 0 ? -1 : 1); for (int c = 0; c < 4; c++) r[c] /= sum; } for (int c = 0; c < n; c++) o[i * n + c] = (float)r[c];
                    }
                    bool still = true; for (int i = n; i < o.Length && still; i++) still = Math.Abs(o[i] - o[i % n]) < 1e-6f * Math.Max(1, Math.Abs(o[i % n])); if (still) Array.Resize(ref o, n); if (!by.TryGetValue(node, out var track)) by[node] = track = new Recording.Track { node = node }; if (n == 4) track.turn = o; else if (what == "scale") track.size = o; else track.place = o;
                }
                return new Recording { name = Of(a, "name") as string ?? "", length = (float)(hi - lo), steps = steps, tracks = by.Values.ToArray() };
            }
        }
    }
}
