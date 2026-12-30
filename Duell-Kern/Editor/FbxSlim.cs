using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Duell.EditorTools
{
    /// <summary>
    /// Many FBX files list the same bone several times, each time with other points, plus hundreds of entries without any point.
    /// Unity only reads the first entry of a bone and hangs the points of the others on a wrong one: arms, hair and weapons
    /// end up beside the figure. This writes a copy in which every bone stands once with all its points.
    /// </summary>
    public static class FbxSlim
    {
        class Node { public string name; public uint count; public byte[] props; public List<Node> kids = new List<Node>(); public bool closed; }

        /// <summary>false: the file is fine as it is, nothing was written.</summary>
        public static bool Write(string from, string to, out string report)
        {
            var d = File.ReadAllBytes(from); report = ""; if (d.Length < 100 || Encoding.ASCII.GetString(d, 0, 18) != "Kaydara FBX Binary") return false;
            uint ver = BitConverter.ToUInt32(d, 23); bool big = ver >= 7500; long at = 27; var top = new List<Node>(); for (Node n; (n = Read(d, ref at, big)) != null;) top.Add(n); long tail = at;
            var objects = top.Find(n => n.name == "Objects"); var links = top.Find(n => n.name == "Connections"); if (objects == null || links == null) return false;
            var clusters = objects.kids.Where(n => n.name == "Deformer" && Text(n.props, 2) == "Cluster").ToList(); if (clusters.Count == 0) return false; long Id(Node n) => BitConverter.ToInt64(n.props, 1);
            // a connection is "OO", child, parent: the bone is a child of its entry, the entry a child of the skin
            var known = new HashSet<long>(clusters.Select(Id)); var bone = new Dictionary<long, long>(); var skin = new Dictionary<long, long>();
            foreach (var c in links.kids.Where(c => c.name == "C" && c.props.Length >= 25)) { long child = BitConverter.ToInt64(c.props, 8), parent = BitConverter.ToInt64(c.props, 17); if (known.Contains(parent) && !bone.ContainsKey(parent)) bone[parent] = child; if (known.Contains(child) && !skin.ContainsKey(child)) skin[child] = parent; }
            var gone = new HashSet<long>(); int used = 0;
            foreach (var g in clusters.GroupBy(c => (skin.TryGetValue(Id(c), out long s) ? s : 0, bone.TryGetValue(Id(c), out long b) ? b : Id(c))))
            {
                var full = g.Where(c => Points(c) > 0).ToList(); foreach (var c in g) if (full.Count == 0 || c != full[0]) gone.Add(Id(c)); if (full.Count == 0) continue; used++; if (full.Count == 1) continue;
                var sum = new SortedDictionary<int, double>(); foreach (var c in full) { var ix = Array(c.kids.Find(k => k.name == "Indexes").props, 4); var wt = Array(c.kids.Find(k => k.name == "Weights").props, 8); for (int i = 0; i * 4 < ix.Length; i++) { int v = BitConverter.ToInt32(ix, i * 4); sum.TryGetValue(v, out double old); sum[v] = old + BitConverter.ToDouble(wt, i * 8); } }
                full[0].kids.Find(k => k.name == "Indexes").props = Pack('i', sum.Count, sum.Keys.SelectMany(BitConverter.GetBytes).ToArray()); full[0].kids.Find(k => k.name == "Weights").props = Pack('d', sum.Count, sum.Values.SelectMany(BitConverter.GetBytes).ToArray());
            }
            if (gone.Count == 0) return false; objects.kids.RemoveAll(n => n.name == "Deformer" && gone.Contains(Id(n)));
            links.kids.RemoveAll(c => c.name == "C" && c.props.Length >= 25 && (gone.Contains(BitConverter.ToInt64(c.props, 8)) || gone.Contains(BitConverter.ToInt64(c.props, 17))));
            using (var w = new BinaryWriter(File.Create(to)))
            {
                w.Write(d, 0, 27); foreach (var n in top) Put(w, n, big); w.Write(new byte[big ? 25 : 13]);
                w.Write(d, (int)tail, 16); w.Write(new byte[4]); long o = w.BaseStream.Position; w.Write(new byte[(int)(16 - o % 16)]); w.Write(ver); w.Write(new byte[120]); w.Write(d, d.Length - 16, 16);
            }
            report = $"Knocheneintraege {clusters.Count} -> {used}"; return true;
        }
        static uint Points(Node c) { var i = c.kids.Find(k => k.name == "Indexes"); return i == null || i.props.Length < 13 ? 0 : BitConverter.ToUInt32(i.props, 1); }
        /// <summary>An array is: type, count, packed or not, length, data.</summary>
        static byte[] Array(byte[] p, int size)
        {
            int n = BitConverter.ToInt32(p, 1), len = BitConverter.ToInt32(p, 9); var o = new byte[n * size]; if (BitConverter.ToInt32(p, 5) == 0) { Buffer.BlockCopy(p, 13, o, 0, o.Length); return o; }
            using var z = new DeflateStream(new MemoryStream(p, 15, len - 2), CompressionMode.Decompress); int at = 0; for (int r; at < o.Length && (r = z.Read(o, at, o.Length - at)) > 0;) at += r; if (at < o.Length) throw new InvalidDataException("FBX ist unvollstaendig"); return o;
        }
        static byte[] Pack(char type, int count, byte[] data) { var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write((byte)type); w.Write(count); w.Write(0); w.Write(data.Length); w.Write(data); return m.ToArray(); }

        static string Text(byte[] p, int index)
        {
            int at = 0; for (int i = 0; at < p.Length; i++) { char t = (char)p[at]; if (i == index) return t == 'S' ? Encoding.UTF8.GetString(p, at + 5, BitConverter.ToInt32(p, at + 1)) : null; at += 1 + (t == 'S' || t == 'R' ? 4 + BitConverter.ToInt32(p, at + 1) : t == 'L' || t == 'D' ? 8 : t == 'I' || t == 'F' ? 4 : t == 'Y' ? 2 : t == 'C' || t == 'B' ? 1 : 12 + BitConverter.ToInt32(p, at + 9)); }
            return null;
        }
        static Node Read(byte[] d, ref long at, bool big)
        {
            int o = (int)at; long end = big ? BitConverter.ToInt64(d, o) : BitConverter.ToUInt32(d, o); long count = big ? BitConverter.ToInt64(d, o + 8) : BitConverter.ToUInt32(d, o + 4), len = big ? BitConverter.ToInt64(d, o + 16) : BitConverter.ToUInt32(d, o + 8); o += big ? 24 : 12; int name = d[o++];
            if (end == 0) { at = o; return null; } if (end > d.Length) throw new InvalidDataException("FBX ist unvollstaendig");
            var n = new Node { name = Encoding.ASCII.GetString(d, o, name), count = (uint)count, props = new byte[len] }; o += name; Buffer.BlockCopy(d, o, n.props, 0, (int)len); at = o + len;
            while (at < end) { var k = Read(d, ref at, big); if (k == null) { n.closed = true; break; } n.kids.Add(k); } at = end; return n;
        }
        static void Put(BinaryWriter w, Node n, bool big)
        {
            long start = w.BaseStream.Position; void Head(long end) { if (big) { w.Write(end); w.Write((long)n.count); w.Write((long)n.props.Length); } else { w.Write((uint)end); w.Write(n.count); w.Write((uint)n.props.Length); } }
            Head(0); w.Write((byte)n.name.Length); w.Write(Encoding.ASCII.GetBytes(n.name)); w.Write(n.props); foreach (var k in n.kids) Put(w, k, big); if (n.closed) w.Write(new byte[big ? 25 : 13]);
            long stop = w.BaseStream.Position; w.BaseStream.Position = start; Head(stop); w.BaseStream.Position = stop;
        }
    }
}
