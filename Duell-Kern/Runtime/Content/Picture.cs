using System;
using System.IO;
using System.IO.Compression;

namespace Duell
{
    /// <summary>A PNG made into what the graphics chip of the headset reads (ASTC 4x4, all sizes down to 1 x 1), beside the game and without Unity.</summary>
    public class Picture
    {
        public int w, h; public byte[] rgb;
        public Picture(int w, int h) { this.w = w; this.h = h; rgb = new byte[w * h * 3]; }

        public static Picture Png(byte[] d)
        {
            if (d.Length < 33 || d[0] != 0x89 || d[1] != 'P') throw new InvalidDataException("kein PNG"); int U(int o) => d[o] << 24 | d[o + 1] << 16 | d[o + 2] << 8 | d[o + 3];
            int w = U(16), h = U(20), deep = d[24], kind = d[25]; if (w < 1 || h < 1 || w > 8192 || h > 8192 || d[28] != 0) throw new InvalidDataException("PNG"); int parts = kind == 2 ? 3 : kind == 6 ? 4 : kind == 4 ? 2 : 1; byte[] pal = null; var z = new MemoryStream();
            for (int o = 8; o + 12 <= d.Length;) { int n = U(o); if (n < 0 || n > d.Length - o - 12) throw new EndOfStreamException("PNG"); string t = "" + (char)d[o + 4] + (char)d[o + 5] + (char)d[o + 6] + (char)d[o + 7]; if (t == "IDAT") z.Write(d, o + 8, n); else if (t == "PLTE") { pal = new byte[768]; Array.Copy(d, o + 8, pal, 0, Math.Min(n, 768)); } else if (t == "IEND") break; o += n + 12; }
            if (kind == 3 && pal == null) throw new InvalidDataException("PNG"); int line = (w * parts * deep + 7) / 8, step = Math.Max(1, parts * deep / 8); z.Position = 2; var p = new Picture(w, h); byte[] now = new byte[line], up = new byte[line];
            using var s = new DeflateStream(z, CompressionMode.Decompress);
            for (int y = 0; y < h; y++)
            {
                int f = s.ReadByte(); for (int k, at = 0; at < line; at += k) if ((k = s.Read(now, at, line - at)) <= 0) throw new EndOfStreamException("PNG");
                for (int i = 0; i < line; i++)
                {
                    int a = i >= step ? now[i - step] : 0, b = up[i]; if (f == 1) now[i] += (byte)a; else if (f == 2) now[i] += (byte)b; else if (f == 3) now[i] += (byte)(a + b >> 1);
                    else if (f == 4) { int c = i >= step ? up[i - step] : 0, q = a + b - c, x = Math.Abs(q - a), u = Math.Abs(q - b), v = Math.Abs(q - c); now[i] += (byte)(x <= u && x <= v ? a : u <= v ? b : c); }
                }
                for (int x = 0, o = y * w * 3; x < w; x++, o += 3)
                {
                    int V(int c) { int i = x * parts + c; if (deep == 8) return now[i]; if (deep == 16) return now[i * 2]; int v = now[i * deep >> 3] >> 8 - deep - (i * deep & 7) & (1 << deep) - 1; return kind == 3 ? v : v * 255 / ((1 << deep) - 1); }
                    if (kind == 3) { int i = V(0) * 3; p.rgb[o] = pal[i]; p.rgb[o + 1] = pal[i + 1]; p.rgb[o + 2] = pal[i + 2]; } else if (parts < 3) p.rgb[o] = p.rgb[o + 1] = p.rgb[o + 2] = (byte)V(0); else { p.rgb[o] = (byte)V(0); p.rgb[o + 1] = (byte)V(1); p.rgb[o + 2] = (byte)V(2); }
                }
                var q_ = up; up = now; now = q_;
            }
            return p;
        }
        static double Sinc(double x) => x == 0 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x);
        /// <summary>One direction at a time; every new point is made of all old ones that fall into it.</summary>
        static float[] Along(float[] s, int count, int from, int to, int step, int next, bool fine)
        {
            var o = new float[count * to * 3]; double k = (double)from / to, wide = Math.Max(1, k) * (fine ? 3 : .5); int oStep = step == 1 ? 1 : count, oNext = step == 1 ? to : 1;
            for (int x = 0; x < to; x++)
            {
                double mid = (x + .5) * k; int a = Math.Max(0, (int)(mid - wide + .5)), b = Math.Min(from, (int)(mid + wide + .5)); if (b <= a) { a = Math.Min(from - 1, (int)mid); b = a + 1; } var w = new float[b - a]; double sum = 0;
                for (int i = a; i < b; i++) { double t = (i + .5 - mid) / Math.Max(1, k); double v = fine ? Math.Abs(t) < 3 ? Sinc(t) * Sinc(t / 3) : 0 : 1; w[i - a] = (float)v; sum += v; } for (int i = 0; i < w.Length; i++) w[i] /= (float)sum;
                for (int l = 0; l < count; l++) for (int c = 0; c < 3; c++) { float v = 0; for (int i = a; i < b; i++) v += s[(l * next + i * step) * 3 + c] * w[i - a]; o[(l * oNext + x * oStep) * 3 + c] = v; }
            }
            return o;
        }
        Picture To(int nw, int nh, bool fine)
        {
            var s = new float[rgb.Length]; for (int i = 0; i < s.Length; i++) s[i] = rgb[i]; s = Along(s, h, w, nw, 1, w, fine); s = Along(s, nw, h, nh, nw, 1, fine); var p = new Picture(nw, nh); for (int i = 0; i < s.Length; i++) p.rgb[i] = (byte)Math.Max(0, Math.Min(255, s[i] + .5f)); return p;
        }
        /// <summary>Very large ones first get smaller the cheap way, that saves a lot of memory.</summary>
        Picture Half() { var p = new Picture(Math.Max(1, w / 2), Math.Max(1, h / 2)); for (int y = 0; y < p.h; y++) for (int x = 0; x < p.w; x++) for (int c = 0; c < 3; c++) { int a = (Math.Min(h - 1, y * 2) * w + Math.Min(w - 1, x * 2)) * 3 + c, r = x * 2 + 1 < w ? 3 : 0, d = y * 2 + 1 < h ? w * 3 : 0; p.rgb[(y * p.w + x) * 3 + c] = (byte)(rgb[a] + rgb[a + r] + rgb[a + d] + rgb[a + r + d] + 2 >> 2); } return p; }
        /// <summary>No side longer than most, upside down as Unity wants it.</summary>
        public (int w, int h, int levels, byte[] raw) Astc(int most)
        {
            if (Math.Max(w, h) >= most * 4) return Half().Astc(most); var p = this; if (Math.Max(w, h) > most) { double k = (double)most / Math.Max(w, h); p = To(Math.Max(1, (int)Math.Round(w * k)), Math.Max(1, (int)Math.Round(h * k)), true); }
            var q = new Picture(p.w, p.h); for (int y = 0; y < p.h; y++) Array.Copy(p.rgb, y * p.w * 3, q.rgb, (p.h - 1 - y) * p.w * 3, p.w * 3);
            int W = q.w, H = q.h, n = 0; var o = new MemoryStream(); while (true) { q.Pack(o); n++; if (q.w == 1 && q.h == 1) return (W, H, n, o.ToArray()); q = q.To(Math.Max(1, W >> n), Math.Max(1, H >> n), false); }
        }

        // ------------------------------------------------------------------ ASTC: always the same kind of block, 16 points with 8 steps each between two full colours
        void Pack(Stream to)
        {
            var b = new byte[16]; var p = new float[48]; var e = new float[6]; var step = new int[16]; var best = new int[16]; var q = new int[6]; var keep = new int[6];
            for (int by = 0; by < h; by += 4) for (int bx = 0; bx < w; bx += 4)
                {
                    float mr = 0, mg = 0, mb = 0; for (int i = 0; i < 16; i++) { int o = (Math.Min(h - 1, by + i / 4) * w + Math.Min(w - 1, bx + i % 4)) * 3; mr += p[i * 3] = rgb[o]; mg += p[i * 3 + 1] = rgb[o + 1]; mb += p[i * 3 + 2] = rgb[o + 2]; } mr /= 16; mg /= 16; mb /= 16;
                    // the line through the colours along which they differ most
                    float rr = 0, rg = 0, rb = 0, gg = 0, gb = 0, bb = 0; for (int i = 0; i < 48; i += 3) { float r = p[i] - mr, g = p[i + 1] - mg, u = p[i + 2] - mb; rr += r * r; rg += r * g; rb += r * u; gg += g * g; gb += g * u; bb += u * u; }
                    float ax = rr >= gg && rr >= bb ? rr : gg >= bb ? rg : rb, ay = rr >= gg && rr >= bb ? rg : gg >= bb ? gg : gb, az = rr >= gg && rr >= bb ? rb : gg >= bb ? gb : bb;
                    for (int k = 0; k < 6; k++) { float x = rr * ax + rg * ay + rb * az, y = rg * ax + gg * ay + gb * az, z = rb * ax + gb * ay + bb * az, l = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z))); if (l < 1e-6f) break; ax = x / l; ay = y / l; az = z / l; }
                    float len = ax * ax + ay * ay + az * az, lo = 0, hi = 0; if (len > 1e-9f) for (int i = 0; i < 48; i += 3) { float t = ((p[i] - mr) * ax + (p[i + 1] - mg) * ay + (p[i + 2] - mb) * az) / len; lo = Math.Min(lo, t); hi = Math.Max(hi, t); }
                    e[0] = mr + ax * lo; e[1] = mg + ay * lo; e[2] = mb + az * lo; e[3] = mr + ax * hi; e[4] = mg + ay * hi; e[5] = mb + az * hi; float least = float.MaxValue;
                    for (int go = 0; go < 4; go++)
                    {
                        for (int c = 0; c < 6; c++) q[c] = (int)Math.Max(0, Math.Min(255, e[c] + .5f)); float r0 = q[0], g0 = q[1], b0 = q[2], dr = q[3] - r0, dg = q[4] - g0, db = q[5] - b0, dd = dr * dr + dg * dg + db * db, err = 0;
                        for (int i = 0; i < 16; i++)
                        {
                            float r = p[i * 3] - r0, g = p[i * 3 + 1] - g0, u = p[i * 3 + 2] - b0, t = dd > 0 ? (r * dr + g * dg + u * db) / dd : 0; int s = (int)(Math.Max(0, Math.Min(1, t)) * 7 + .5f); step[i] = s; t = Steps[s]; r -= dr * t; g -= dg * t; u -= db * t; err += r * r + g * g + u * u;
                        }
                        if (err >= least) break; least = err; Array.Copy(step, best, 16); Array.Copy(q, keep, 6); if (err < 16) break;
                        // the two colours that fit these steps best
                        float aa = 0, ab = 0, cc = 0; for (int c = 0; c < 6; c++) e[c] = 0; for (int i = 0; i < 16; i++) { float t = Steps[step[i]], n = 1 - t; aa += n * n; ab += n * t; cc += t * t; for (int c = 0; c < 3; c++) { e[c] += n * p[i * 3 + c]; e[3 + c] += t * p[i * 3 + c]; } }
                        float det = aa * cc - ab * ab; if (Math.Abs(det) < 1e-4f) break; for (int c = 0; c < 3; c++) { float u = e[c], v = e[3 + c]; e[c] = (u * cc - v * ab) / det; e[3 + c] = (v * aa - u * ab) / det; }
                    }
                    int s0 = keep[0] + keep[1] + keep[2], s1 = keep[3] + keep[4] + keep[5]; bool turn = s1 < s0;      // the brighter colour has to come second, else the chip reads them in another way
                    Array.Clear(b, 0, 16); int at = 0; void Put(int v, int n) { for (int i = 0; i < n; i++, at++) if ((v >> i & 1) != 0) b[at >> 3] |= (byte)(1 << (at & 7)); }
                    Put(0x53, 11); Put(0, 2); Put(8, 4); for (int c = 0; c < 6; c++) Put(keep[c / 2 + ((c & 1) == 1 != turn ? 3 : 0)], 8);
                    for (int i = 0; i < 16; i++) { int s = turn ? 7 - best[i] : best[i]; for (int k = 0, o = 127 - i * 3; k < 3; k++, o--) if ((s >> k & 1) != 0) b[o >> 3] |= (byte)(1 << (o & 7)); }
                    to.Write(b, 0, 16);
                }
        }
        static readonly float[] Steps = { 0, 9 / 64f, 18 / 64f, 27 / 64f, 37 / 64f, 46 / 64f, 55 / 64f, 1 };
    }
}
