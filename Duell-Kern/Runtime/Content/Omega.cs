using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Duell
{
    /// <summary>One bundle of pictures of YGO Omega (holograms0/.../__data), read without Unity: a bundle only opens in the version and on the system it was made for. Needs nothing of Unity, runs beside the game.</summary>
    public class Omega
    {
        struct Block { public long at, from; public int packed, size, how; }
        struct Entry { public int type; public long at; public int size; }
        /// <summary>A place in the bundle: format 29 = DXT5 Crunch, 4 = RGBA.</summary>
        public class Pic { public string name; public int w, h, format; public long at; public int size; }
        readonly byte[] d; readonly List<Block> blocks = new List<Block>(); readonly Dictionary<string, (long at, long size)> files = new Dictionary<string, (long, long)>(); public readonly List<Pic> pics = new List<Pic>();

        public Omega(string file)
        {
            d = File.ReadAllBytes(file); int o = 0; long Big(int n) { long v = 0; for (int i = 0; i < n; i++) v = v << 8 | d[o++]; return v; } string Word(byte[] b, ref int at) { int a = at; while (b[at] != 0) at++; return Encoding.UTF8.GetString(b, a, at++ - a); }
            if (d.Length < 64 || Word(d, ref o) != "UnityFS") throw new InvalidDataException("kein Paket von YGO Omega"); long kind = Big(4); Word(d, ref o); Word(d, ref o); if (Big(8) != d.Length) throw new EndOfStreamException("unvollstaendig"); int packed = (int)Big(4), size = (int)Big(4); long flags = Big(4); if (kind >= 7) o = o + 15 & ~15;
            int list = (flags & 0x80) != 0 ? d.Length - packed : o; if ((flags & 0x80) == 0) o += packed; if ((flags & 0x200) != 0) o = o + 15 & ~15; if (packed < 0 || size < 20 || size > 1 << 26 || list < 0) throw new InvalidDataException("Paket"); var x = new byte[size]; Open(d, list, packed, x, size, (int)flags & 63);
            int i_ = 16; long B(int n) { long v = 0; for (int i = 0; i < n; i++) v = v << 8 | x[i_++]; return v; }
            int count = (int)B(4); long at_ = 0, from = o; for (int i = 0; i < count; i++) { var b = new Block { size = (int)B(4), packed = (int)B(4), how = (int)B(2) & 63, at = at_, from = from }; at_ += b.size; from += b.packed; if (b.size < 0 || b.packed < 0 || from > d.Length) throw new EndOfStreamException("Paket"); blocks.Add(b); }
            count = (int)B(4); for (int i = 0; i < count; i++) { long a = B(8), n = B(8); B(4); files[Word(x, ref i_)] = (a, n); } var hold = new Hold(); foreach (var f in files.ToList()) if (!f.Key.EndsWith(".resS", StringComparison.Ordinal) && !f.Key.EndsWith(".resource", StringComparison.Ordinal)) Objects(f.Value.at, f.Value.size, hold);
        }
        static void Open(byte[] s, long at, int packed, byte[] to, int size, int how)
        {
            if (how == 0) { Array.Copy(s, at, to, 0, size); return; } if (how != 2 && how != 3) throw new InvalidDataException("Paket: unbekannte Art " + how); int i = (int)at, end = i + packed, o = 0;      // LZ4
            while (i < end)
            {
                int t = s[i++], n = t >> 4; if (n == 15) { int b; do n += b = s[i++]; while (b == 255); } if (i + n > end || o + n > size) throw new InvalidDataException("Paket"); Buffer.BlockCopy(s, i, to, o, n); i += n; o += n; if (i >= end) break;
                int back = s[i] | s[i + 1] << 8; i += 2; n = t & 15; if (n == 15) { int b; do n += b = s[i++]; while (b == 255); } n += 4; if (back == 0 || back > o || o + n > size) throw new InvalidDataException("Paket"); for (; n > 0; n--, o++) to[o] = to[o - back];
            }
            if (o != size) throw new InvalidDataException("Paket");
        }
        /// <summary>The block opened last; every thread has its own.</summary>
        public class Hold { public int n = -1; public byte[] d = new byte[0]; }
        byte[] Read(long at, long size, Hold h)
        {
            if (size < 0 || size > 1 << 28) throw new InvalidDataException("Paket"); var r = new byte[size]; int lo = 0, hi = blocks.Count - 1; while (lo < hi) { int m = lo + hi + 1 >> 1; if (blocks[m].at <= at) lo = m; else hi = m - 1; }
            for (long o = 0; o < size; lo++) { if (lo >= blocks.Count) throw new EndOfStreamException("Paket"); var b = blocks[lo]; if (h.n != lo) { if (h.d.Length < b.size) h.d = new byte[b.size]; h.n = -1; Open(d, b.from, b.packed, h.d, b.size, b.how); h.n = lo; } long s = at + o - b.at, n = Math.Min(size - o, b.size - s); Array.Copy(h.d, s, r, o, n); o += n; } return r;
        }

        // ------------------------------------------------------------------ what is in it: only the pictures count
        class Node { public int level, size; public bool even; public string type, name; }
        /// <summary>Words the bundle does not write out, by their number in Unity's own list.</summary>
        static readonly Dictionary<uint, string> usual = new Dictionary<uint, string> { [49] = "Array", [840] = "string", [894] = "TypelessData", [427] = "m_Name" };
        void Objects(long start, long length, Hold h)
        {
            var head = Read(start, 48, h); int B4(int o) => head[o] << 24 | head[o + 1] << 16 | head[o + 2] << 8 | head[o + 3]; int kind = B4(8); if (kind < 22 || head[16] != 0) throw new InvalidDataException("Paket: andere Fassung " + kind); long data = (long)B4(32) << 32 | (uint)B4(36); var m = Read(start + 48, B4(20), h); int i = 0; while (m[i++] != 0) ; i += 4; bool trees = m[i++] != 0; if (!trees) throw new InvalidDataException("Paket");
            int I() { int v = BitConverter.ToInt32(m, i); i += 4; return v; } var kinds = new List<(int id, List<Node> tree)>(); int n = I();
            for (int k = 0; k < n; k++)
            {
                int id = I(); i += 3; if (id == 114) i += 16; i += 16; int nodes = I(), words = I(), w = i + nodes * 32; var l = new List<Node>(); string Word(uint o) { if ((o & 0x80000000) != 0) return usual.TryGetValue(o & 0x7fffffff, out var s) ? s : ""; int a = w + (int)o, e = a; while (m[e] != 0) e++; return Encoding.UTF8.GetString(m, a, e - a); }
                if (id == 28) for (int q = 0; q < nodes; q++) { int o = i + q * 32; l.Add(new Node { level = m[o + 2], type = Word(BitConverter.ToUInt32(m, o + 4)), name = Word(BitConverter.ToUInt32(m, o + 8)), size = BitConverter.ToInt32(m, o + 12), even = (BitConverter.ToInt32(m, o + 20) & 0x4000) != 0 }); } i = w + words; int dep = I(); i += dep * 4; kinds.Add((id, l));
            }
            n = I(); for (int k = 0; k < n; k++) { i = i + 3 & ~3; i += 8; long at = BitConverter.ToInt64(m, i); i += 8; int size = I(), type = I(); if (type < 0 || type >= kinds.Count || kinds[type].id != 28) continue; pics.Add(Picture(Read(start + data + at, size, h), kinds[type].tree, start + data + at)); }
        }
        Pic Picture(byte[] b, List<Node> t, long start)
        {
            var p = new Pic(); int o = 0; string path = ""; long off = 0, size = 0;
            int After(int i) { int l = t[i].level; for (i++; i < t.Count && t[i].level > l; i++) ; return i; }
            void Go(int i, string under)
            {
                var n = t[i];
                if (n.type == "TypelessData") { int c = BitConverter.ToInt32(b, o); o += 4; p.at = start + o; p.size = c; o += c; o = o + 3 & ~3; }
                else if (n.type == "string") { int c = BitConverter.ToInt32(b, o); o += 4; var s = Encoding.UTF8.GetString(b, o, c); o += c; o = o + 3 & ~3; if (n.name == "m_Name") p.name = s; else if (under == "m_StreamData") path = s; return; }
                else if (n.type == "Array") { int c = BitConverter.ToInt32(b, o); o += 4; for (int q = 0; q < c; q++) Go(i + 2, ""); }
                else if (After(i) == i + 1) { long v = n.size == 8 ? BitConverter.ToInt64(b, o) : n.size == 4 ? BitConverter.ToInt32(b, o) : 0; o += n.size; if (n.name == "m_Width") p.w = (int)v; else if (n.name == "m_Height") p.h = (int)v; else if (n.name == "m_TextureFormat") p.format = (int)v; else if (under == "m_StreamData") { if (n.size == 8) off = v; else size = (uint)v; } }
                else for (int k = i + 1, e = After(i); k < e; k = After(k)) Go(k, i == 0 ? "" : n.name);
                if (n.even) o = o + 3 & ~3;
            }
            Go(0, ""); if (size > 0) { if (!files.TryGetValue(path.Substring(path.LastIndexOf('/') + 1), out var f) || off + size > f.size) throw new InvalidDataException("Paket: Bild fehlt"); p.at = f.at + off; p.size = (int)size; } return p;
        }
        /// <summary>Red, green, blue, how solid; the upper row first.</summary>
        public byte[] Open(Pic p, Hold h)
        {
            if (p.w < 1 || p.h < 1 || p.w > 4096 || p.h > 4096) throw new InvalidDataException("Bild"); var s = Read(p.at, p.size, h); var r = new byte[p.w * p.h * 4];
            if (p.format == 4) { for (int y = 0; y < p.h; y++) Buffer.BlockCopy(s, (p.h - 1 - y) * p.w * 4, r, y * p.w * 4, p.w * 4); return r; }
            if (p.format == 29) s = Crunch.Open(s, p.w, p.h); else if (p.format != 12) throw new InvalidDataException("Bild: unbekannte Art " + p.format); int bw = (p.w + 3) / 4, bh = (p.h + 3) / 4; var c = new int[12]; var a = new int[8]; if (s.Length < bw * bh * 16) throw new EndOfStreamException("Bild");
            for (int by = 0; by < bh; by++) for (int bx = 0; bx < bw; bx++)
                {
                    int q = (by * bw + bx) * 16, a0 = a[0] = s[q], a1 = a[1] = s[q + 1]; if (a0 > a1) for (int i = 1; i < 7; i++) a[i + 1] = ((7 - i) * a0 + i * a1) / 7; else { for (int i = 1; i < 5; i++) a[i + 1] = ((5 - i) * a0 + i * a1) / 5; a[6] = 0; a[7] = 255; }
                    ulong am = 0; for (int i = 0; i < 6; i++) am |= (ulong)s[q + 2 + i] << i * 8; for (int k = 0; k < 2; k++) { int v = s[q + 8 + k * 2] | s[q + 9 + k * 2] << 8, x = v >> 11, y = v >> 5 & 63, z = v & 31; c[k * 3] = x << 3 | x >> 2; c[k * 3 + 1] = y << 2 | y >> 4; c[k * 3 + 2] = z << 3 | z >> 2; } for (int k = 0; k < 3; k++) { c[6 + k] = (2 * c[k] + c[3 + k]) / 3; c[9 + k] = (c[k] + 2 * c[3 + k]) / 3; }
                    uint m = BitConverter.ToUInt32(s, q + 12); for (int i = 0; i < 16; i++) { int x = bx * 4 + i % 4, y = by * 4 + i / 4; if (x >= p.w || y >= p.h) continue; int o = ((p.h - 1 - y) * p.w + x) * 4, k = (int)(m >> i * 2 & 3) * 3; r[o] = (byte)c[k]; r[o + 1] = (byte)c[k + 1]; r[o + 2] = (byte)c[k + 2]; r[o + 3] = (byte)a[(int)(am >> i * 3 & 7)]; }
                }
            return r;
        }

        // ------------------------------------------------------------------ Crunch: DXT5 packed once more, the way Unity does it. The method is free (zlib licence, Binomial / Unity)
        class Crunch
        {
            readonly byte[] d; int at, end, have; uint bits; Crunch(byte[] s) { d = s; }
            int Big(int o, int n) { int v = 0; for (int i = 0; i < n; i++) v = v << 8 | d[o + i]; return v; }
            void Go(int from, int size) { at = from; end = Math.Min(d.Length, from + size); bits = 0; have = 0; }
            void Need(int n) { while (have < n) { bits |= (at < end ? (uint)d[at] : 0) << 24 - have; at++; have += 8; if (at > end + 8) throw new EndOfStreamException("Bild"); } }
            int Bits(int n) { if (n == 0) return 0; Need(n); int v = (int)(bits >> 32 - n); bits <<= n; have -= n; return v; }
            /// <summary>Huffman codes, the next 12 bits say at once what comes; longer ones are looked up step by step.</summary>
            class Code
            {
                readonly short[] quick = new short[4096]; readonly int[] first = new int[18], from = new int[18], count = new int[18]; readonly int[] sym; readonly byte[] len;
                public Code(byte[] l) { len = l; foreach (int n in l) if (n > 0) count[n]++; int c = 0, k = 0; for (int n = 1; n < 18; n++) { c <<= 1; first[n] = c; from[n] = k; c += count[n]; k += count[n]; } sym = new int[k]; var next = (int[])from.Clone(); for (int i = 0; i < l.Length; i++) if (l[i] > 0) { int p = next[l[i]]++; sym[p] = i; if (l[i] <= 12) { int v = first[l[i]] + p - from[l[i]] << 12 - l[i]; for (int q = 0; q < 1 << 12 - l[i] && v + q < 4096; q++) quick[v + q] = (short)(i + 1); } } }
                public int Next(Crunch c) { c.Need(16); int i = quick[c.bits >> 20] - 1; if (i >= 0) { c.bits <<= len[i]; c.have -= len[i]; return i; } for (int n = 13; n < 17; n++) { int v = (int)(c.bits >> 32 - n) - first[n]; if (v >= 0 && v < count[n]) { c.bits <<= n; c.have -= n; return sym[from[n] + v]; } } throw new InvalidDataException("Bild"); }
            }
            static readonly int[] likely = { 17, 18, 19, 20, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15, 16 };
            Code Table()
            {
                int n = Bits(14), k = Bits(5); if (n == 0) return new Code(new byte[0]); if (k < 1 || k > 21) throw new InvalidDataException("Bild"); var l = new byte[21]; for (int i = 0; i < k; i++) l[likely[i]] = (byte)Bits(3); var c = new Code(l); var r = new byte[n];
                for (int o = 0; o < n;) { int s = c.Next(this); if (s < 17) { r[o++] = (byte)s; continue; } byte v = 0; int run = s == 17 ? Bits(3) + 3 : s == 18 ? Bits(7) + 11 : s == 19 ? Bits(2) + 3 : Bits(6) + 7; if (s > 18) { if (o == 0) throw new InvalidDataException("Bild"); v = r[o - 1]; } if (o + run > n) throw new InvalidDataException("Bild"); while (run-- > 0) r[o++] = v; } return new Code(r);
            }
            public static byte[] Open(byte[] s, int w, int h) => new Crunch(s).Run(w, h);
            byte[] Run(int w, int h)
            {
                if (d.Length < 74 || d[0] != 'H' || d[1] != 'x' || Big(12, 2) != w || Big(14, 2) != h) throw new InvalidDataException("Bild"); (int at, int size, int n) Part(int o) => (Big(o, 3), Big(o + 3, 3), Big(o + 6, 2)); var (ce, cs, ae, als) = (Part(33), Part(41), Part(49), Part(57)); if (ce.n == 0 || ae.n == 0) throw new InvalidDataException("Bild");
                Go(ce.at, ce.size); Code x = Table(), y = Table(); var ends = new uint[ce.n]; int a = 0, b = 0, c = 0, e = 0, f = 0, g = 0; for (int i = 0; i < ce.n; i++) { a = a + x.Next(this) & 31; b = b + y.Next(this) & 63; c = c + x.Next(this) & 31; e = e + x.Next(this) & 31; f = f + y.Next(this) & 63; g = g + x.Next(this) & 31; ends[i] = (uint)(c | b << 5 | a << 11) | (uint)(g | f << 5 | e << 11) << 16; }
                Go(cs.at, cs.size); x = Table(); var sels = new uint[cs.n]; uint s = 0; for (int i = 0; i < cs.n; i++) { for (int j = 0; j < 32; j += 4) s ^= (uint)x.Next(this) << j; sels[i] = (s ^ s << 1) & 0xAAAAAAAA | s >> 1 & 0x55555555; }
                Go(ae.at, ae.size); x = Table(); var aends = new int[ae.n]; a = b = 0; for (int i = 0; i < ae.n; i++) { a = a + x.Next(this) & 255; b = b + x.Next(this) & 255; aends[i] = a | b << 8; }
                Go(als.at, als.size); x = Table(); var asels = new ulong[als.n]; int[] one = { 0, 2, 3, 4, 5, 6, 7, 1 }; ulong line = 0; for (int i = 0; i < als.n; i++) { ulong v = 0; for (int j = 0; j < 48; j += 6) { line ^= (ulong)x.Next(this) << j; int q = (int)(line >> j & 63); v |= (ulong)(one[q & 7] | one[q >> 3] << 3) << j; } asels[i] = v; }
                Go(Big(67, 3), Big(65, 2)); Code refs = Table(), dc = Table(), dcs = Table(), da = Table(), das = Table(); int levels = d[16], from = Big(70, 4), to = levels > 1 ? Big(74, 4) : d.Length; Go(from, to - from);
                int bw = (w + 3) / 4, bh = (h + 3) / 4, W = bw + 1 & ~1, H = bh + 1 & ~1, group = 0, ci = 0, ai = 0; var r = new byte[bw * bh * 16]; var above = new (int how, int c, int a)[W];
                for (int by = 0; by < H; by++) for (int bx = 0; bx < W; bx++)
                    {
                        if ((by & 1) == 0 && (bx & 1) == 0) group = refs.Next(this); int how; if ((by & 1) != 0) how = above[bx].how; else { how = group & 3; group >>= 2; above[bx].how = group & 3; group >>= 2; }
                        if (how == 0) { ci += dc.Next(this); if (ci >= ce.n) ci -= ce.n; ai += da.Next(this); if (ai >= ae.n) ai -= ae.n; above[bx].c = ci; above[bx].a = ai; } else if (how == 1) { above[bx].c = ci; above[bx].a = ai; } else { ci = above[bx].c; ai = above[bx].a; }
                        int cq = dcs.Next(this), aq = das.Next(this); if (bx >= bw || by >= bh) continue; if (cq >= cs.n || aq >= als.n || ci >= ce.n || ai >= ae.n) throw new InvalidDataException("Bild"); int o = (by * bw + bx) * 16; ulong v = (ulong)aends[ai] | asels[aq] << 16, u = ends[ci] | (ulong)sels[cq] << 32; for (int i = 0; i < 8; i++) { r[o + i] = (byte)(v >> i * 8); r[o + 8 + i] = (byte)(u >> i * 8); }
                    }
                return r;
            }
        }
    }
}
