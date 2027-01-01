using System;
using System.Diagnostics;
using System.Linq;
using Duell;

/// <summary>What the app does with a downloaded archive of 3D models, on the PC.  lesen ARCHIVE: reads and checks every file.  bild PNG OUT: the picture as ASTC.  machen ARCHIVE cross-duel.txt FOLDER: all models of it.  eins FILE CARD FOLDER: one monster.</summary>
static class Program
{
    static int Main(string[] a)
    {
        var w = Stopwatch.StartNew(); if (a[0] == "lesen") { using var b = Box.Open(a[1]); long sum = 0; int bad = 0; for (int i = 0; i < b.names.Count; i++) try { sum += b.Read(i).Length; } catch (Exception e) { if (bad++ < 5) Console.WriteLine(b.names[i] + ": " + e.Message); } Console.WriteLine($"{b.names.Count} Dateien, {bad} Fehler, {sum >> 20} MB, {w.ElapsedMilliseconds} ms"); return bad; }
        if (a[0] == "bild") { var (x, y, n, raw) = Picture.Png(System.IO.File.ReadAllBytes(a[1])).Astc(1024); System.IO.File.WriteAllBytes(a[2], raw); Console.WriteLine($"{x} {y} {n} {w.ElapsedMilliseconds}"); return 0; }
        if (a[0] == "eins") { System.IO.Directory.CreateDirectory(a[3]); Console.WriteLine(ModelMaker.One(a[1], int.Parse(a[2]), a[3], Console.WriteLine) + " " + w.ElapsedMilliseconds + " ms"); return 0; }
        if (a[0] == "gleich") { foreach (var f in System.IO.Directory.GetFiles(a[1], "*.bdm")) if (System.IO.File.Exists(a[2] + "/" + System.IO.Path.GetFileName(f))) Console.WriteLine(Same(f, a[2] + "/" + System.IO.Path.GetFileName(f))); return 0; }
        if (a[0] == "machen")
        {
            var codes = new System.Collections.Generic.Dictionary<string, int>(); foreach (var l in System.IO.File.ReadAllLines(a[2])) { var p = l.Split(' '); if (p.Length > 1 && char.IsDigit(l[0])) codes[p[0]] = int.Parse(p[1]); }
            System.IO.Directory.CreateDirectory(a[3]); var own = ModelMaker.Make(a[1], codes, a[3], x => { }, () => false, Console.WriteLine); Console.WriteLine(string.Join(" / ", own)); Console.WriteLine($"{System.IO.Directory.GetFiles(a[3], "*.bdm").Length} Modelle, {w.ElapsedMilliseconds} ms, {Process.GetCurrentProcess().PeakWorkingSet64 >> 20} MB"); return 0;
        }
        if (a[0] == "holo")
        {
            Cutout.Jpg = Cutout.Png = Png; var ids = new System.Collections.Generic.HashSet<int>(); foreach (var l in System.IO.File.ReadAllLines(a[2])) if (int.TryParse(l.Trim(), out int id)) ids.Add(id); System.IO.Directory.CreateDirectory(a[3]); int sum = 0; var files = Cutout.Find(a[1]); int most = a.Length > 4 ? int.Parse(a[4]) : files.Count;
            foreach (var f in files.GetRange(0, most)) { long t = w.ElapsedMilliseconds; int n = Cutout.Make(f, ids, a[3], 4, x => { }, () => false, Console.WriteLine); sum += n; Console.WriteLine($"{System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(f)))} {n} {w.ElapsedMilliseconds - t} ms"); } Console.WriteLine($"{files.Count} Pakete, {sum} Figuren, {w.ElapsedMilliseconds} ms, {Process.GetCurrentProcess().PeakWorkingSet64 >> 20} MB"); return 0;
        }
        return 1;
    }
    /// <summary>gleich A B: the same card out of two sources. Compared is the space the figure fills, at rest and at three moments of every movement (six bounds, 1 = its height). With MASSSTAB in the environment both are first made equally high where they stand.</summary>
    static string Same(string a, string b)
    {
        ModelFile x = ModelFile.Load(System.IO.File.ReadAllBytes(a)), y = ModelFile.Load(System.IO.File.ReadAllBytes(b)); double[] p0 = null, q0 = null; if (Environment.GetEnvironmentVariable("MASSSTAB") != null) { var i = Array.Find(x.moves, m => m.name == "idle"); var k = Array.Find(y.moves, m => m.name == "idle"); p0 = Room(x, i, .1); q0 = Room(y, k, .1); } double[] One(double[] r, double[] z) => z == null ? r : r.Select((v, i) => (v - z[i % 3]) / (z[4] - z[1])).ToArray(); double worst = 0; string where = "", names = string.Join(",", x.moves.Select(m => m.name).OrderBy(n => n)), other = string.Join(",", y.moves.Select(m => m.name).OrderBy(n => n));
        void See(string what, double[] p, double[] q) { p = One(p, p0); q = One(q, q0); double d = p.Zip(q, (u, v) => Math.Abs(u - v)).Max(); if (d > worst) { worst = d; where = what + " " + string.Join(" ", p.Select(v => v.ToString("0.00"))) + " | " + string.Join(" ", q.Select(v => v.ToString("0.00"))); } }
        string more = ""; if (p0 == null) See("Ruhe", Room(x, null, 0), Room(y, null, 0)); foreach (var m in x.moves) { var n = Array.Find(y.moves, k => k.name == m.name); if (n != null) { foreach (double t in new[] { .1, .45, .8 }) See(m.name + " " + t, Room(x, m, t), Room(y, n, t)); if (Math.Abs(m.length - n.length) > .06) more += $" LAENGE {m.name} {m.length:0.00}/{n.length:0.00}"; if (m.loop != n.loop) more += " SCHLEIFE " + m.name; } }
        return $"{System.IO.Path.GetFileNameWithoutExtension(a)} {worst:0.000} Breite {x.wide:0.000}/{y.wide:0.000} Dreiecke {x.parts.Sum(p => p.tri.Length) / 3}/{y.parts.Sum(p => p.tri.Length) / 3} {(names == other ? "" : "NAMEN " + names + " | " + other)}{more} {where}";
    }
    static double[] Room(ModelFile f, Recording m, double share)
    {
        var w = new System.Numerics.Matrix4x4[f.nodes.Length]; int at = m == null ? 0 : (int)Math.Round(share * (m.steps - 1)); float[] Of(float[] v, float[] none, int n) => v == null ? none : v.Length > n ? v[(at * n)..(at * n + n)] : v;
        for (int i = 0; i < w.Length; i++) { var n = f.nodes[i]; var t = m == null ? null : Array.Find(m.tracks, k => k.node == i); var p = Of(t?.place, n.at, 3); var q = Of(t?.turn, n.turn, 4); var s = Of(t?.size, n.size, 3); w[i] = System.Numerics.Matrix4x4.CreateScale(s[0], s[1], s[2]) * System.Numerics.Matrix4x4.CreateFromQuaternion(System.Numerics.Quaternion.Normalize(new System.Numerics.Quaternion(q[0], q[1], q[2], q[3]))) * System.Numerics.Matrix4x4.CreateTranslation(p[0], p[1], p[2]); if (n.up >= 0) w[i] *= w[n.up]; }
        var b = f.bones.Select((n, i) => { var v = f.bind[(i * 16)..(i * 16 + 16)]; return new System.Numerics.Matrix4x4(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9], v[10], v[11], v[12], v[13], v[14], v[15]) * w[n]; }).ToArray(); double[] r = { 9e9, 9e9, 9e9, -9e9, -9e9, -9e9 };
        for (int i = 0; i < f.Count; i++) { var p = new System.Numerics.Vector3(f.pos[i * 3], f.pos[i * 3 + 1], f.pos[i * 3 + 2]); var o = System.Numerics.Vector3.Zero; for (int k = 0; k < 4; k++) if (f.w[i * 4 + k] > 0) o += System.Numerics.Vector3.Transform(p, b[f.j[i * 4 + k]]) * f.w[i * 4 + k]; for (int k = 0; k < 3; k++) { double v = (k == 0 ? o.X : k == 1 ? o.Y : o.Z) * f.scale + f.at[k]; r[k] = Math.Min(r[k], v); r[k + 3] = Math.Max(r[k + 3], v); } }
        return r;
    }
    /// <summary>For comparing only.</summary>
    static byte[] Png(byte[] rgb, int w, int h)
    {
        var o = new System.IO.MemoryStream(); void Big(System.IO.Stream s, uint v) { for (int i = 24; i >= 0; i -= 8) s.WriteByte((byte)(v >> i)); } void Part(string t, byte[] d) { var b = new byte[4 + d.Length]; for (int i = 0; i < 4; i++) b[i] = (byte)t[i]; Array.Copy(d, 0, b, 4, d.Length); Big(o, (uint)d.Length); o.Write(b); Big(o, Rar.Crc(b)); }
        o.Write(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 }); var k = new System.IO.MemoryStream(); Big(k, (uint)w); Big(k, (uint)h); k.Write(new byte[] { 8, 2, 0, 0, 0 }); Part("IHDR", k.ToArray());
        var z = new System.IO.MemoryStream(); using (var d = new System.IO.Compression.ZLibStream(z, System.IO.Compression.CompressionLevel.Fastest, true)) for (int y = 0; y < h; y++) { d.WriteByte(0); d.Write(rgb, y * w * 3, w * 3); } Part("IDAT", z.ToArray()); Part("IEND", new byte[0]); return o.ToArray();
    }
}
