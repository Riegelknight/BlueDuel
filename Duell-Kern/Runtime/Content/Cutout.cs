using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Duell
{
    /// <summary>
    /// Makes the holograms out of the folders of YGO Omega ("holograms0" and so on), just as they lie on the PC: for every card of the game holo_ID.jpg (the colours) and form_ID.png (red: what belongs to the figure, green: how far it stands out).
    /// Needs nothing of Unity but the two writers of pictures, runs beside the game.
    /// </summary>
    public static class Cutout
    {
        /// <summary>Red, green, blue from the upper row on, width and height: a JPEG, a PNG.</summary>
        public static Func<byte[], int, int, byte[]> Jpg, Png;
        const int N = 512, M = 320;
        /// <summary>The bundles in this folder: in holograms* right here or one folder further down ("Bundles").</summary>
        public static List<string> Find(string folder)
        {
            var l = new List<string>(); void In(string d) { foreach (var h in Directory.GetDirectories(d)) if (Regex.IsMatch(Path.GetFileName(h), @"^holograms\d*$", RegexOptions.IgnoreCase)) l.AddRange(Directory.GetFiles(h, "__data", SearchOption.AllDirectories)); }
            if (!Directory.Exists(folder)) return l; In(folder); foreach (var d in Directory.GetDirectories(folder)) if (Path.GetFileName(d) != "Android") try { In(d); } catch (UnauthorizedAccessException) { } l.Sort(StringComparer.OrdinalIgnoreCase); return l;
        }
        /// <summary>Every wanted figure of one bundle into the folder; those that are there stay. Returns how many of its figures the game now has.</summary>
        public static int Make(string file, HashSet<int> wanted, string to, int threads, Action<float> progress, Func<bool> hold, Action<string> log)
        {
            var box = new Omega(file); var jobs = box.pics.Where(p => int.TryParse(p.name, out int id) && wanted.Contains(id)).ToList(); int next = -1, done = 0, good = 0; Exception stop = null; if (jobs.Count == 0) return 0;
            void Work()
            {
                var h = new Omega.Hold(); int i; while (stop == null && (i = Interlocked.Increment(ref next)) < jobs.Count)
                {
                    while (hold()) Thread.Sleep(300); var p = jobs[i]; string holo = Path.Combine(to, "holo_" + p.name + ".jpg"), form = Path.Combine(to, "form_" + p.name + ".png");
                    try { if (File.Exists(holo) && File.Exists(form) || Save(box.Open(p, h), p.w, p.h, holo, form)) Interlocked.Increment(ref good); else log(p.name + ": leer"); }
                    catch (IOException e) when (!(e is EndOfStreamException)) { stop = e; }      // no space: the others would fail as well
                    catch (Exception e) { log(p.name + ": " + e.Message); }
                    progress(Interlocked.Increment(ref done) / (float)jobs.Count);
                }
            }
            var t = Enumerable.Range(1, Math.Max(0, threads - 1)).Select(_ => new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal }).ToList(); foreach (var x in t) x.Start(); Work(); foreach (var x in t) x.Join(); if (stop != null) throw stop; return good;
        }
        static bool Save(byte[] rgba, int w, int h, string holo, string form)
        {
            if (!Shape(rgba, w, h, out var c, out var f)) return false; File.WriteAllBytes(form + ".neu", Png(f, M, M)); File.WriteAllBytes(holo + ".neu", Jpg(c, N, N)); foreach (var x in new[] { form, holo }) { File.Delete(x); File.Move(x + ".neu", x); } return true;      // the colours come last: they are the sign that both are there
        }
        /// <summary>From light to the number a picture keeps for it.</summary>
        static float Coded(float v) => v <= .0031308f ? v * 12.92f : 1.055f * (float)Math.Pow(v, 1 / 2.4) - .055f;
        static readonly float[] code = Enumerable.Range(0, 4097).Select(i => Coded(i / 4096f)).ToArray();
        /// <summary>A figure with nothing around it: put into a square with its feet at the lower edge, in the middle from left to right. False when there is nothing in it.</summary>
        public static bool Shape(byte[] s, int w, int h, out byte[] colours, out byte[] form)
        {
            colours = form = null; int x0 = w, x1 = -1, y0 = h, y1 = -1, sum = 0; for (int y = 0, o = 3; y < h; y++) for (int x = 0; x < w; x++, o += 4) if (s[o] > 63) { sum++; if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; } if (sum < 400) return false; x1++; y1++;      // faint dust does not count for the borders
            int size = Math.Max(y1 - y0, x1 - x0), p = (int)(size * .03) + 2, S = size + 2 * p, ox = S / 2 - (x0 + x1) / 2, oy = S - 1 - y1; var q = new float[S * S * 4]; var near = new int[S * S]; bool any = false;
            for (int y = Math.Max(0, -oy); y < Math.Min(h, S - oy); y++) for (int x = Math.Max(0, -ox); x < Math.Min(w, S - ox); x++) { int a = (y * w + x) * 4, b = (y + oy) * S + x + ox; for (int k = 0; k < 4; k++) q[b * 4 + k] = s[a + k]; if (s[a + 3] > 127) { near[b] = b + 1; any = true; } } if (!any) return false;
            // around the figure its own colours go on, otherwise it gets a dark rim: for every point the nearest one of the figure, found in two walks over the picture
            void Look(int i, int x, int y, int dx, int dy) { int X = x + dx, Y = y + dy; if (X < 0 || Y < 0 || X >= S || Y >= S) return; int n = near[Y * S + X]; if (n == 0) return; if (near[i] == 0 || Far(n - 1, x, y) < Far(near[i] - 1, x, y)) near[i] = n; } int Far(int n, int x, int y) { int a = n % S - x, b = n / S - y; return a * a + b * b; }
            for (int y = 0; y < S; y++) { for (int x = 0; x < S; x++) { int i = y * S + x; Look(i, x, y, -1, 0); Look(i, x, y, 0, -1); Look(i, x, y, -1, -1); Look(i, x, y, 1, -1); } for (int x = S - 1; x >= 0; x--) Look(y * S + x, x, y, 1, 0); }
            for (int y = S - 1; y >= 0; y--) { for (int x = S - 1; x >= 0; x--) { int i = y * S + x; Look(i, x, y, 1, 0); Look(i, x, y, 0, 1); Look(i, x, y, 1, 1); Look(i, x, y, -1, 1); } for (int x = 0; x < S; x++) Look(y * S + x, x, y, -1, 0); }
            for (int i = 0; i < near.Length; i++) if (q[i * 4 + 3] <= 30.6f) { int n = (near[i] - 1) * 4; q[i * 4] = q[n]; q[i * 4 + 1] = q[n + 1]; q[i * 4 + 2] = q[n + 2]; }
            q = Along(Along(q, S, S, N, true), N, S, N, false); colours = new byte[N * N * 3]; var m = new float[N * N]; for (int i = 0; i < m.Length; i++) { for (int k = 0; k < 3; k++) colours[i * 3 + k] = (byte)Math.Max(0, Math.Min(255, q[i * 4 + k] + .5f)); m[i] = Math.Max(0, Math.Min(1, q[i * 4 + 3] / 255)); }
            // how far it stands out: the soft mask, a narrow and a wide one. Both are so soft that a quarter of the size is enough; the lower edge goes on, feet do not fade
            const int D = 4, n4 = N / D, more = 64 / D; var low = new float[n4 * (n4 + more)]; for (int y = 0; y < n4 + more; y++) for (int x = 0; x < n4; x++) { float v = 0; for (int j = 0; j < D; j++) for (int i = 0; i < D; i++) v += m[Math.Min(N - 1, y * D + j) * N + x * D + i]; low[y * n4 + x] = v / (D * D); }
            float[] g = Blur(low, n4, n4 + more, 9f / D), b_ = Blur(low, n4, n4 + more, 34f / D); for (int i = 0; i < g.Length; i++) g[i] = Math.Max(0, Math.Min(1, g[i] * .35f + b_[i] * b_[i] * .65f));
            var two = new float[N * N * 2]; for (int y = 0; y < N; y++) { float v = Math.Max(0, (y + .5f) / D - .5f); int a = (int)v; v -= a; for (int x = 0; x < N; x++) { float u = Math.Max(0, (x + .5f) / D - .5f); int b = Math.Min(n4 - 1, (int)u), c = Math.Min(n4 - 1, b + 1); u -= (int)u; float d = (g[a * n4 + b] * (1 - u) + g[a * n4 + c] * u) * (1 - v) + (g[(a + 1) * n4 + b] * (1 - u) + g[(a + 1) * n4 + c] * u) * v; int i = y * N + x; two[i * 2] = code[(int)(m[i] * 4096)]; two[i * 2 + 1] = code[(int)(d * 4096)]; } }
            form = new byte[M * M * 3]; const float K = (float)N / M; for (int y = 0; y < M; y++) for (int x = 0; x < M; x++) { int a = (int)(y * K + .5f), b = Math.Max(a + 1, (int)((y + 1) * K + .5f)), c = (int)(x * K + .5f), d = Math.Max(c + 1, (int)((x + 1) * K + .5f)); float r = 0, e = 0; for (int i = a; i < b; i++) for (int j = c; j < d; j++) { r += two[(i * N + j) * 2]; e += two[(i * N + j) * 2 + 1]; } int z = (b - a) * (d - c), o = (y * M + x) * 3; form[o] = (byte)(Math.Round(r / z * 40) / 40 * 255 + .5); form[o + 1] = (byte)(Math.Round(e / z * 40) / 40 * 255 + .5); }
            return true;
        }
        static float[] Blur(float[] s, int w, int h, float sigma)
        {
            int r = (int)(4 * sigma + .5f); var k = new float[2 * r + 1]; float sum = 0; for (int i = -r; i <= r; i++) sum += k[i + r] = (float)Math.Exp(-.5 * i * i / (sigma * sigma)); int In(int i, int n) { while (i < 0 || i >= n) i = i < 0 ? -1 - i : 2 * n - 1 - i; return i; }
            var t = new float[s.Length]; var o = new float[s.Length]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float v = 0; for (int i = -r; i <= r; i++) v += k[i + r] * s[y * w + In(x + i, w)]; t[y * w + x] = v / sum; } for (int y = 0; y < h; y++) for (int i = -r; i <= r; i++) { int a = In(y + i, h) * w; float f = k[i + r] / sum; for (int x = 0; x < w; x++) o[y * w + x] += t[a + x] * f; } return o;
        }
        /// <summary>One direction at a time, four values a point, every new point made of all old ones that fall into it (Lanczos).</summary>
        static float[] Along(float[] s, int w, int h, int to, bool across)
        {
            int from = across ? w : h, count = across ? h : w; var o = new float[count * to * 4]; double k = (double)from / to, big = Math.Max(1, k), wide = big * 3; double Sinc(double x) => x == 0 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x);
            for (int x = 0; x < to; x++)
            {
                double mid = (x + .5) * k, sum = 0; int a = Math.Max(0, (int)(mid - wide + .5)), b = Math.Min(from, (int)(mid + wide + .5)); var f = new float[b - a]; for (int i = a; i < b; i++) { double t = (i + .5 - mid) / big, v = Math.Abs(t) < 3 ? Sinc(t) * Sinc(t / 3) : 0; f[i - a] = (float)v; sum += v; }
                for (int i = a; i < b; i++) { float g = f[i - a] / (float)sum; if (across) for (int l = 0; l < count; l++) { int p = (l * w + i) * 4, q = (l * to + x) * 4; o[q] += s[p] * g; o[q + 1] += s[p + 1] * g; o[q + 2] += s[p + 2] * g; o[q + 3] += s[p + 3] * g; } else for (int l = 0, p = i * w * 4, q = x * w * 4; l < w * 4; l++) o[q + l] += s[p + l] * g; }
            }
            return o;
        }
    }
}
