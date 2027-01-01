using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Duell
{
    /// <summary>An archive somebody downloaded, .zip or .rar, read without any help of the system. Needs nothing of Unity: Tests~/ModellTest runs it on the PC.</summary>
    public abstract class Box : IDisposable
    {
        public readonly List<string> names = new List<string>();
        /// <summary>One file of it, checked. Names have "/" between the folders.</summary>
        public abstract byte[] Read(int i); public abstract void Dispose();
        public static Box Open(string path)
        {
            var f = File.OpenRead(path);
            try { var h = new byte[8]; int n = f.Read(h, 0, 8); f.Position = 0; if (n == 8 && h[0] == 'R' && h[1] == 'a' && h[2] == 'r' && h[3] == '!') return new Rar(f); return new Zip(f); } catch { f.Dispose(); throw; }
        }

        class Zip : Box
        {
            readonly ZipArchive z; readonly List<ZipArchiveEntry> all = new List<ZipArchiveEntry>();
            public Zip(Stream s) { z = new ZipArchive(s, ZipArchiveMode.Read); foreach (var e in z.Entries) if (e.Name != "") { all.Add(e); names.Add(e.FullName.Replace('\\', '/')); } }
            public override byte[] Read(int i) { using var s = all[i].Open(); var m = new MemoryStream(); s.CopyTo(m); if (m.Length != all[i].Length) throw new InvalidDataException(names[i]); return m.ToArray(); }
            public override void Dispose() => z.Dispose();
        }
    }

    /// <summary>RAR 5, files that stand on their own (not "solid"), no password, one volume: that is how such downloads are packed. The packing method itself is described in many free programs.</summary>
    public class Rar : Box
    {
        struct Entry { public long at, packed, size; public uint crc; public bool sum; public int how; }
        readonly Stream f; readonly List<Entry> all = new List<Entry>();
        public Rar(Stream s)
        {
            f = s; var h = new byte[8]; Fill(h, 8); if (h[6] != 1 || h[7] != 0) throw new InvalidDataException("RAR 4"); var r = new BinaryReader(f);
            long V() { long v = 0; for (int k = 0; k < 70; k += 7) { byte b = r.ReadByte(); v |= (long)(b & 127) << k; if (b < 128) return v; } throw new InvalidDataException("RAR"); }
            while (f.Position + 7 < f.Length)
            {
                r.ReadUInt32(); long n = V(), start = f.Position, type = V(), flags = V(); if ((flags & 1) != 0) V(); long data = (flags & 2) != 0 ? V() : 0, next = start + n + data; if (n <= 0 || data < 0 || next > f.Length) throw new EndOfStreamException("RAR");
                if (type == 4) throw new InvalidDataException("RAR: Passwort"); if (type == 5) break;
                if (type == 2)
                {
                    long ff = V(); var e = new Entry { size = V(), packed = data, at = start + n }; V(); if ((ff & 2) != 0) r.ReadUInt32(); if (e.sum = (ff & 4) != 0) e.crc = r.ReadUInt32(); e.how = (int)V(); V(); var name = Encoding.UTF8.GetString(r.ReadBytes((int)Math.Min(4096, V())));
                    if ((ff & 1) == 0) { if ((flags & 0x18) != 0 || (ff & 8) != 0 || (e.how & 64) != 0 || (e.how & 63) > 0 || e.size > 1 << 29) e.how = -1; all.Add(e); names.Add(name); }
                }
                f.Position = next;
            }
        }
        void Fill(byte[] b, int n) { for (int k, at = 0; at < n; at += k) if ((k = f.Read(b, at, n - at)) <= 0) throw new EndOfStreamException("RAR"); }
        public override void Dispose() => f.Dispose();
        public override byte[] Read(int i)
        {
            var e = all[i]; if (e.how < 0) throw new InvalidDataException("RAR: " + names[i]); f.Position = e.at; var p = new byte[e.packed + 8]; Fill(p, (int)e.packed); byte[] o;
            if ((e.how >> 7 & 7) == 0) { if (e.packed != e.size) throw new InvalidDataException(names[i]); Array.Resize(ref p, (int)e.size); o = p; } else o = new Lz(p, (int)e.packed, (int)e.size).Run();
            if (e.sum && Crc(o) != e.crc) throw new InvalidDataException("RAR: " + names[i] + " ist beschaedigt"); return o;
        }
        static uint[] table;
        public static uint Crc(byte[] d)
        {
            if (table == null) { var t = new uint[256]; for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320 : c >> 1; t[i] = c; } table = t; }
            uint r = ~0u; foreach (byte b in d) r = table[(r ^ b) & 255] ^ r >> 8; return ~r;
        }

        /// <summary>The code words of one alphabet: short ones by a table, the rare long ones by counting.</summary>
        class Tree
        {
            const int Fast = 10; readonly int[] end = new int[17], first = new int[17], order; readonly ushort[] quick = new ushort[1 << Fast];      // quick: symbol * 16 + length
            public Tree(byte[] len, int from, int n)
            {
                var count = new int[16]; for (int i = 0; i < n; i++) count[len[from + i]]++; count[0] = 0; int code = 0, sum = 0; var at = new int[16];
                for (int l = 1; l < 16; l++) { code <<= 1; first[l] = sum - code; at[l] = sum; sum += count[l]; code += count[l]; end[l] = code << 15 - l; }
                order = new int[Math.Max(1, sum)]; for (int i = 0; i < n; i++) if (len[from + i] is byte l && l > 0) order[at[l]++] = i;
                for (int q = 0; q < quick.Length; q++) { int b = q << 15 - Fast; for (int l = 1; l <= Fast; l++) if (b < end[l]) { quick[q] = (ushort)(order[Math.Min(order.Length - 1, first[l] + (b >> 15 - l))] << 4 | l); break; } }
            }
            public int Next(Lz z) { int b = z.Peek(15), q = quick[b >> 15 - Fast]; if (q != 0) { z.bit += q & 15; return q >> 4; } for (int l = Fast + 1; l < 16; l++) if (b < end[l]) { z.bit += l; int k = first[l] + (b >> 15 - l); return order[k < order.Length ? k : 0]; } throw new InvalidDataException("RAR"); }
        }
        class Lz
        {
            readonly byte[] d, o; readonly long stop; public long bit; readonly List<(int kind, int at, int size, int wide)> filters = new List<(int, int, int, int)>();
            public Lz(byte[] packed, int n, int size) { d = packed; stop = n * 8L; o = new byte[size]; }
            public int Peek(int n) { int i = (int)(bit >> 3), s = (int)(bit & 7); if (i + 3 >= d.Length) throw new EndOfStreamException("RAR"); return (int)(((uint)d[i] << 24 | (uint)d[i + 1] << 16 | (uint)d[i + 2] << 8 | d[i + 3]) << s >> 32 - n); }
            int Bits(int n) { if (n == 0) return 0; int v = 0; if (n > 16) { v = Peek(n - 16) << 16; bit += n - 16; n = 16; } v |= Peek(n); bit += n; return v; }
            int Length(int s) { if (s < 8) return 2 + s; int b = s / 4 - 1; return 2 + ((4 | s & 3) << b) + Bits(b); }
            int Number() { int n = Bits(2) + 1, v = 0; for (int i = 0; i < n; i++) v |= Bits(8) << i * 8; return v; }
            public byte[] Run()
            {
                Tree lit = null, dist = null, low = null, rep = null; var old = new int[4]; int last = 0, at = 0; var len = new byte[430];
                while (at < o.Length)
                {
                    bit = bit + 7 & ~7L; if (bit >= stop) throw new EndOfStreamException("RAR"); int flags = Bits(8), check = Bits(8), n = (flags >> 3 & 3) + 1, size = 0, sum = 0x5A ^ flags; if (n > 3) throw new InvalidDataException("RAR"); for (int i = 0; i < n; i++) { int b = Bits(8); size |= b << i * 8; sum ^= b; } if (sum != check) throw new InvalidDataException("RAR");
                    long end = bit + (size - 1) * 8L + (flags & 7) + 1; if (end > stop) throw new EndOfStreamException("RAR");
                    if ((flags & 128) != 0)
                    {
                        var small = new byte[20]; for (int i = 0; i < 20;) { int v = Bits(4); if (v == 15) { int z = Bits(4); if (z != 0) { i += z + 2; continue; } } small[i++] = (byte)v; }
                        var t = new Tree(small, 0, 20); Array.Clear(len, 0, len.Length);
                        for (int i = 0; i < len.Length;) { int s = t.Next(this); if (s < 16) { len[i++] = (byte)s; continue; } int c = (s & 1) == 0 ? 3 + Bits(3) : 11 + Bits(7); byte v = 0; if (s < 18) { if (i == 0) throw new InvalidDataException("RAR"); v = len[i - 1]; } while (c-- > 0 && i < len.Length) len[i++] = v; }
                        lit = new Tree(len, 0, 306); dist = new Tree(len, 306, 64); low = new Tree(len, 370, 16); rep = new Tree(len, 386, 44);
                    }
                    if (lit == null) throw new InvalidDataException("RAR");
                    while (bit < end && at < o.Length)
                    {
                        int s = lit.Next(this); if (s < 256) { o[at++] = (byte)s; continue; } int l, far;
                        if (s >= 262)
                        {
                            l = Length(s - 262); int k = dist.Next(this); far = 1 + k; if (k > 3) { int b = k / 2 - 1; long w = 1 + ((2L | (long)(k & 1)) << b); if (b >= 4) { if (b > 4) w += (long)Bits(b - 4) << 4; w += low.Next(this); } else w += Bits(b); if (w > int.MaxValue) throw new InvalidDataException("RAR"); far = (int)w; }
                            if (far > 0x100) { l++; if (far > 0x2000) { l++; if (far > 0x40000) l++; } } old[3] = old[2]; old[2] = old[1]; old[1] = old[0]; old[0] = far;
                        }
                        else if (s == 256) { int a = at + Number(), m = Number(), kind = Bits(3); filters.Add((kind, a, m, kind == 0 ? Bits(5) + 1 : 0)); continue; }
                        else if (s == 257) { if (last == 0) continue; l = last; far = old[0]; }
                        else { int k = s - 258; far = old[k]; for (; k > 0; k--) old[k] = old[k - 1]; old[0] = far; l = Length(rep.Next(this)); }
                        last = l; if (far <= 0 || far > at) throw new InvalidDataException("RAR"); if (l > o.Length - at) l = o.Length - at; for (; l > 0; l--, at++) o[at] = o[at - far];
                    }
                    if (at < o.Length) { bit = end; if ((flags & 64) != 0) throw new EndOfStreamException("RAR"); }
                }
                foreach (var (kind, a, m, wide) in filters) { if (a < 0 || m < 0 || a + (long)m > o.Length) throw new InvalidDataException("RAR"); Undo(kind, a, m, wide); }
                return o;
            }
            /// <summary>What the packer had rearranged so that it packs better. Only now, as repetitions point at the rearranged bytes.</summary>
            void Undo(int kind, int a, int m, int wide)
            {
                if (kind == 0) { var s = new byte[m]; Array.Copy(o, a, s, 0, m); int k = 0; for (int c = 0; c < wide; c++) { byte p = 0; for (int i = c; i < m; i += wide) o[a + i] = p -= s[k++]; } }
                else if (kind < 3)
                    for (int i = 0; i + 4 < m;)
                    {
                        byte b = o[a + i++]; if (b != 0xE8 && (kind != 2 || b != 0xE9)) continue; int q = a + i; uint off = (uint)(i + a) % 0x1000000, v = BitConverter.ToUInt32(o, q), w = v; if ((v & 0x80000000) != 0) { if ((v + off & 0x80000000) == 0) w = v + 0x1000000; } else if ((v - 0x1000000 & 0x80000000) != 0) w = v - off;
                        for (int k = 0; k < 4; k++) o[q + k] = (byte)(w >> k * 8); i += 4;
                    }
                else if (kind == 3) for (int i = 0; i + 3 < m; i += 4) { int q = a + i; if (o[q + 3] != 0xEB) continue; uint v = (uint)(o[q] | o[q + 1] << 8 | o[q + 2] << 16) - (uint)(a + i) / 4; for (int k = 0; k < 3; k++) o[q + k] = (byte)(v >> k * 8); }
                else throw new InvalidDataException("RAR");
            }
        }
    }
}
