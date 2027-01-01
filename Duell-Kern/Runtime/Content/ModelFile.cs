using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Duell
{
    /// <summary>A recorded movement of a model, 30 to 60 poses a second, all at the same distance. Only bones that move are in it.</summary>
    public class Recording
    {
        public class Track { public int node; /// <summary>One pose for all or one for each step; null = it does not change. place and size have three values a pose, turn has four.</summary>
            public float[] place, turn, size; }
        public string name; public float length; public int steps; public bool loop; public Track[] tracks;
    }

    /// <summary>
    /// The file of a 3D model, Modelle/&lt;ID&gt;.bdm, the same for every headset: skeleton, surface, pictures as the graphics chip reads them (ASTC), movements. Packed as a whole.
    /// Needs nothing of Unity. Everything is stored the way Unity counts: x to the right, matrices column by column.
    /// </summary>
    public class ModelFile
    {
        public struct Node { public string name; public int up; public float[] at, turn, size; } public struct Part { public int pic; public float[] color; public int[] tri; } public struct Pic { public int w, h, mips, grain; public byte[] raw; }
        /// <summary>1 high, feet at 0: how much larger or smaller it has to be for that, by how much it is moved, how wide it is then.</summary>
        public float scale, wide; public float[] at = new float[3]; public Node[] nodes; public int[] bones; public float[] bind, pos, nor, uv, w; public int[] j; public Part[] parts; public Pic[] pics; public Recording[] moves = new Recording[0];
        public int Count => pos.Length / 3;
        const string Sign = "BDM2";

        // ------------------------------------------------------------------ writing
        public byte[] Save()
        {
            var mem = new MemoryStream(); mem.Write(Encoding.ASCII.GetBytes(Sign), 0, 4); using (var z = new DeflateStream(mem, CompressionLevel.Optimal, true)) using (var s = new BufferedStream(z, 1 << 16)) using (var o = new BinaryWriter(s))
            {
                void F(IEnumerable<float> l) { foreach (float v in l) o.Write(v); } void Name(string n) { var b = Encoding.UTF8.GetBytes(n); int k = Math.Min(200, b.Length); o.Write((ushort)k); o.Write(b, 0, k); }
                o.Write(scale); F(at); o.Write(wide); o.Write(nodes.Length); foreach (var n in nodes) { Name(n.name); o.Write(n.up); F(n.at); F(n.turn); F(n.size); } o.Write(bones.Length); foreach (int b in bones) o.Write(b); F(bind);
                // the same numbers side by side pack better
                int c = Count; o.Write(c); for (int a = 0; a < 3; a++) for (int i = a; i < pos.Length; i += 3) o.Write(pos[i]); for (int a = 0; a < 3; a++) for (int i = a; i < nor.Length; i += 3) o.Write(Short(nor[i])); for (int a = 0; a < 2; a++) for (int i = a; i < uv.Length; i += 2) o.Write(uv[i]); for (int a = 0; a < 4; a++) for (int i = a; i < j.Length; i += 4) o.Write((ushort)j[i]); for (int a = 0; a < 4; a++) for (int i = a; i < w.Length; i += 4) o.Write((ushort)Math.Round(Math.Max(0, Math.Min(1, w[i])) * 65535));
                o.Write(parts.Length); foreach (var p in parts) { o.Write(p.pic); F(p.color); o.Write(p.tri.Length); int was = 0; foreach (int i in p.tri) { o.Write(i - was); was = i; } } o.Write(pics.Length); foreach (var p in pics) { o.Write(p.w); o.Write(p.h); o.Write(p.mips); o.Write(p.grain); o.Write(p.raw.Length); o.Write(p.raw); }
                o.Write(moves.Length); foreach (var m in moves)
                {
                    Name(m.name); o.Write(m.length); o.Write(m.steps); o.Write(m.loop); o.Write(m.tracks.Length); foreach (var t in m.tracks) { o.Write(t.node); Row(t.place, 3); Turns(t.turn); Row(t.size, 3); }
                    void Row(float[] v, int wide_) { o.Write(v == null ? 0 : v.Length / wide_); if (v == null) return; for (int a = 0; a < wide_; a++) { float lo = float.MaxValue, hi = float.MinValue; for (int i = a; i < v.Length; i += wide_) { lo = Math.Min(lo, v[i]); hi = Math.Max(hi, v[i]); } o.Write(lo); o.Write(hi - lo); ushort was = 0; if (hi > lo) for (int i = a; i < v.Length; i += wide_) { var q = (ushort)Math.Round((v[i] - lo) / (hi - lo) * 65535); o.Write((ushort)(q - was)); was = q; } } }
                    void Turns(float[] v) { o.Write(v == null ? 0 : v.Length / 4); if (v != null) for (int a = 0; a < 4; a++) { short was = 0; for (int i = a; i < v.Length; i += 4) { short q = Short(v[i]); o.Write((short)(q - was)); was = q; } } }
                }
            }
            return mem.ToArray();
        }
        static short Short(float v) => (short)Math.Round(Math.Max(-1, Math.Min(1, v)) * 32767);

        // ------------------------------------------------------------------ reading
        public static ModelFile Load(byte[] file)
        {
            if (file.Length < 8 || Encoding.ASCII.GetString(file, 0, 4) != Sign) throw new InvalidDataException("keine Modelldatei"); var mem = new MemoryStream(file.Length * 2); using (var z = new DeflateStream(new MemoryStream(file, 4, file.Length - 4), CompressionMode.Decompress)) z.CopyTo(mem, 1 << 16); var d = mem.GetBuffer(); int o = 0, end = (int)mem.Length;
            void Has(long n) { if (n < 0 || n > end - o) throw new InvalidDataException("unvollstaendig"); } int I() { Has(4); int v = BitConverter.ToInt32(d, o); o += 4; return v; } float F() { Has(4); float v = BitConverter.ToSingle(d, o); o += 4; return v; } int Many(int least) { int k = I(); Has((long)Math.Max(0, k) * least); return k < 0 ? throw new InvalidDataException("beschaedigt") : k; } int Of(int i, int n) => i >= 0 && i < n ? i : throw new InvalidDataException("beschaedigt");
            float[] Fs(int n) { var v = new float[n]; Has(n * 4L); Buffer.BlockCopy(d, o, v, 0, n * 4); o += n * 4; return v; } T[] Cols<T>(int n, int wide, int size, Func<int, T> read) { Has((long)n * wide * size); var v = new T[n * wide]; for (int a = 0; a < wide; a++) for (int i = a; i < v.Length; i += wide, o += size) v[i] = read(o); return v; } string Name() { Has(2); int k = BitConverter.ToUInt16(d, o); o += 2; Has(k); var s = Encoding.UTF8.GetString(d, o, k); o += k; return s; }
            var m = new ModelFile { scale = F(), at = Fs(3), wide = F() }; int c = Many(46); if (c == 0) throw new InvalidDataException("leer"); m.nodes = new Node[c]; for (int i = 0; i < c; i++) { var n = new Node { name = Name(), up = I(), at = Fs(3), turn = Fs(4), size = Fs(3) }; if (n.up >= i || n.up < 0 && i > 0) throw new InvalidDataException("beschaedigt"); m.nodes[i] = n; }
            c = Many(68); m.bones = new int[c]; for (int i = 0; i < c; i++) m.bones[i] = Of(I(), m.nodes.Length); m.bind = Fs(c * 16);
            c = Many(42); m.pos = Cols(c, 3, 4, x => BitConverter.ToSingle(d, x)); m.nor = Cols(c, 3, 2, x => BitConverter.ToInt16(d, x) / 32767f); m.uv = Cols(c, 2, 4, x => BitConverter.ToSingle(d, x)); m.j = Cols(c, 4, 2, x => Of(BitConverter.ToUInt16(d, x), m.bones.Length)); m.w = Cols(c, 4, 2, x => BitConverter.ToUInt16(d, x) / 65535f);
            m.parts = new Part[Many(24)]; for (int k = 0; k < m.parts.Length; k++) { var p = new Part { pic = I(), color = Fs(4) }; p.tri = new int[Many(4)]; int was = 0; for (int i = 0; i < p.tri.Length; i++) p.tri[i] = was = Of(was + I(), c); m.parts[k] = p; }
            m.pics = new Pic[Many(20)]; for (int k = 0; k < m.pics.Length; k++) { var p = new Pic { w = I(), h = I(), mips = I(), grain = I() }; p.raw = new byte[Many(1)]; Buffer.BlockCopy(d, o, p.raw, 0, p.raw.Length); o += p.raw.Length; m.pics[k] = p; } foreach (var p in m.parts) if (p.pic >= m.pics.Length) throw new InvalidDataException("beschaedigt");
            m.moves = new Recording[Many(15)]; for (int k = 0; k < m.moves.Length; k++)
            {
                var r = new Recording { name = Name(), length = F(), steps = I() }; Has(1); r.loop = d[o++] != 0; if (r.steps < 1 || !(r.length > 0)) throw new InvalidDataException("beschaedigt"); r.tracks = new Recording.Track[Many(16)];
                int Poses() { int n = Many(0); return n == 0 || n == 1 || n == r.steps ? n : throw new InvalidDataException("beschaedigt"); }
                float[] Row() { int n = Poses(); if (n == 0) return null; var v = new float[n * 3]; for (int a = 0; a < 3; a++) { float lo = F(), by = F(); if (!(by > 0)) { for (int i = a; i < v.Length; i += 3) v[i] = lo; continue; } Has(n * 2L); ushort was = 0; for (int i = a; i < v.Length; i += 3, o += 2) { was += BitConverter.ToUInt16(d, o); v[i] = lo + was / 65535f * by; } } return v; }
                float[] Turns() { int n = Poses(); if (n == 0) return null; Has(n * 8L); var v = new float[n * 4]; for (int a = 0; a < 4; a++) { short was = 0; for (int i = a; i < v.Length; i += 4, o += 2) { was += BitConverter.ToInt16(d, o); v[i] = was / 32767f; } } return v; }
                for (int t = 0; t < r.tracks.Length; t++) r.tracks[t] = new Recording.Track { node = Of(I(), m.nodes.Length), place = Row(), turn = Turns(), size = Row() }; m.moves[k] = r;
            }
            return m;
        }
    }
}
