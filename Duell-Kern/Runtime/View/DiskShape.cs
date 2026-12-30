using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The duel disk out of plain solids: a round body and two blades that turn around it. Proportions after "battle city duel disk" by Kiwis Cant Fly (Printables, CC BY 4.0).
    /// x = towards the hand, y = away from the wearer, -z = up. Everything is measured from the middle of the body; metres.
    /// </summary>
    public static class DiskShape
    {
        /// <summary>From pocket to pocket: exactly as wide as a card is long, so that cards lying across in defence touch each other, all of them in full size.</summary>
        public const float Pitch = .0672f, PocketH = .070f, Tilt = -21f, Slide = .056f; const float PocketW = .0484f, Row = 3 * Pitch, Low = .012f, Top = -.002f, Ground = .0030f, Level = .0020f;
        /// <summary>Where both blades meet at their inner edge.</summary>
        public static readonly Vector2 Seam = new Vector2(.013f, .087f); static readonly Vector2 SeamB = Seam;
        /// <summary>Middle of a pocket, counted from the left: 0-2 on the long blade, 3-4 on the short one.</summary>
        public static Vector2 Pocket(int i) => i < 3 ? Seam + new Vector2(-.004f - (2.5f - i) * Pitch, PocketH / 2) : SeamB + Turn(new Vector2(.004f + (i - 2.5f) * Pitch, PocketH / 2), Tilt);
        /// <summary>The slot in the outer edge under a pocket: half of the card looks out.</summary>
        public static Vector2 Slot(int i) => Pocket(i) + Turn(new Vector2(0, PocketH / 2 + .009f), Angle(i));
        public static float Angle(int i) => i < 3 ? 0 : Tilt;
        /// <summary>The tray for the field spell, pulled out.</summary>
        public static Vector2 Tray => Seam + new Vector2(-.004f - Row - Slide / 2, PocketH / 2);
        public static Vector2 Turn(Vector2 p, float deg) { float c = Mathf.Cos(deg * Mathf.Deg2Rad), s = Mathf.Sin(deg * Mathf.Deg2Rad); return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c); }
        /// <summary>The way from the middle of the body to the field, in the middle between both blades, and the one joint around which both fold. Out of the finished field: from here the inner edges of both blades are equally far away, so that folded they lie on both sides of the forearm, half inside the body.</summary>
        public static readonly Vector2 Axis = Turn(new Vector2(0, 1), Tilt / 2), Joint = Axis * .016f; /// <summary>How far the upper body stands above its place while the blades lie in it.</summary>
        public const float Lift = .006f;
        public static readonly Quaternion ScreenTurn = Quaternion.Euler(-Lean, 0, 0); const float Lean = 18; public static readonly Vector3 Screen = new Vector3(0, .0470f, -.0205f); public static readonly Vector2 ScreenSize = new Vector2(.112f, .042f);
        /// <summary>The flap that carries all keys. 0 = it lies flat in the lower shell like a drawer, the keys look up; then it runs out on that level to the wearer's side and, still running, comes up to the body and tips down a little; 1 = there. Origin: the middle of its inner edge.</summary>
        public static (Vector3 at, Quaternion turn) Flap(float k)
        {
            k = Mathf.Clamp01(k); float run = Mathf.Clamp01(k / .78f), up = Fx.Ease(Mathf.Clamp01((k - .5f) / .5f)); run = 1 - (1 - run) * (1 - run); float y = Mathf.Lerp(.028f, -Bow, run) - .005f * Mathf.Sin(Mathf.Clamp01((k - .45f) / .55f) * Mathf.PI);
            return (new Vector3(0, y, .0198f * (1 - up)), Quaternion.Euler(-Lean * up, 0, 0));
        }
        /// <summary>The two keys for the turn, side -1 and 1, and before them the row of three small ones, i from -1 to 1. On the flap.</summary>
        public static Vector3 BigKey(int side) => new Vector3(side * .0300f, -.0178f, -.0008f); public static Vector3 Key(int i) => new Vector3(i * .0405f, -.0436f, -.0008f); const float Bow = .0795f, FlapW = .064f;

        const int Shell = 0, Shade = 1, Blue = 2, Red = 3, Gold = 4, Dark = 5, Light = 6, Glass = 7, Pale = 8, Steel = 9; static readonly string[] tones = { "#E3E7EE", "#A9B2C4", "#1F4CC4", "#C9352B", "#D9AE4C", "#1A2138", "#6FA0FF", "#05070F", "#D3DAE6", "#7F8AA3" };
        static Material skin; public static Material Skin { get { if (skin) return skin; var t = new Texture2D(tones.Length, 1, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; for (int i = 0; i < tones.Length; i++) t.SetPixel(i, 0, Look.Hex(tones[i])); t.Apply(); skin = new Material(Shader.Find("Duell/Solid")); skin.SetTexture("_BaseMap", t); skin.SetFloat("_Lit", .85f); return skin; } }
        static Mesh body, under, clasp, bearer, longBlade, tip, shortBlade, flap; public static Mesh Body => body ? body : body = MakeBody(); /// <summary>The lower shell. Between it and the body is the gap in which the folded blades lie.</summary>
        public static Mesh Under => under ? under : under = MakeUnder(); /// <summary>Two rings that hold the field at the body once it is there.</summary>
        public static Mesh Clasp => clasp ? clasp : clasp = MakeClasp(); /// <summary>The arm underneath that carries both blades at their common joint.</summary>
        public static Mesh Bearer => bearer ? bearer : bearer = MakeBearer(); public static Mesh FlapMesh => flap ? flap : flap = MakeFlap(); public static Mesh Long => longBlade ? longBlade : longBlade = MakeLong(); public static Mesh Tip => tip ? tip : tip = MakeTip(); public static Mesh Short => shortBlade ? shortBlade : shortBlade = MakeShort();

        // ------------------------------------------------------------------ building blocks
        class Solid
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> t = new List<int>(); public Vector2 move; public float turn;
            Vector3 At(Vector2 p, float z) { p = Turn(p, turn) + move; return new Vector3(p.x, p.y, z); }
            void Add(Vector3 p, Vector3 nn, int c) { v.Add(p); n.Add(nn); uv.Add(new Vector2((c + .5f) / tones.Length, .5f)); }
            /// <summary>A flat face; the points go round, the side it is seen from is the one of "to".</summary>
            void Face(IList<Vector3> p, Vector3 to, int c)
            {
                var nn = Vector3.zero; for (int i = 1; i < p.Count - 1; i++) nn += Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]); if (nn.sqrMagnitude < 1e-16f) return; bool back = Vector3.Dot(nn, to) < 0; nn = (back ? -nn : nn).normalized; int o = v.Count; foreach (var q in p) Add(q, nn, c);
                for (int i = 1; i < p.Count - 1; i++) { t.Add(o); t.Add(o + (back ? i + 1 : i)); t.Add(o + (back ? i : i + 1)); }
            }
            /// <summary>Between a lower and an upper outline with the same number of corners, both convex.</summary>
            public void Prism(Vector2[] low, Vector2[] high, float zLow, float zHigh, int side, int top)
            {
                int k = low.Length; var a = new Vector3[k]; var b = new Vector3[k]; var mid = Vector3.zero; for (int i = 0; i < k; i++) { a[i] = At(low[i], zLow); b[i] = At(high[i], zHigh); mid += (a[i] + b[i]) / (2 * k); }
                Face(b, Vector3.back, top); Face(a, Vector3.forward, side); for (int i = 0; i < k; i++) { int j = (i + 1) % k; Face(new[] { a[i], a[j], b[j], b[i] }, (a[i] + a[j] + b[i] + b[j]) / 4 - mid, side); }
            }
            public void Prism(Vector2[] p, float zLow, float zHigh, int side, int top) => Prism(p, p, zLow, zHigh, side, top);
            public void Box(float x0, float y0, float x1, float y1, float zLow, float zHigh, int c, float slope = 0) => Prism(new[] { V(x0, y0), V(x1, y0), V(x1, y1), V(x0, y1) }, new[] { V(x0 + slope, y0 + slope), V(x1 - slope, y0 + slope), V(x1 - slope, y1 - slope), V(x0 + slope, y1 - slope) }, zLow, zHigh, c, c);
            public void Patch(int c, Vector3 to, params (Vector2 p, float z)[] l) { var a = new Vector3[l.Length]; for (int i = 0; i < a.Length; i++) a[i] = At(l[i].p, l[i].z); var d = At(new Vector2(to.x, to.y), 0) - At(Vector2.zero, 0); Face(a, new Vector3(d.x, d.y, to.z), c); }
            /// <summary>Turned on a lathe: outline of (radius, z, colour of the piece that starts here) from bottom to top.</summary>
            public void Lathe((float r, float z, int c)[] p, float from, float to, int steps)
            {
                bool part = to - from < 359; for (int i = 0; i < p.Length - 1; i++)
                {
                    var d = new Vector2(p[i + 1].r - p[i].r, p[i + 1].z - p[i].z); if (d.sqrMagnitude < 1e-12f) continue; var flat = new Vector2(-d.y, d.x).normalized;
                    for (int s = 0; s < steps; s++)
                    {
                        float a0 = Mathf.Lerp(from, to, s / (float)steps), a1 = Mathf.Lerp(from, to, (s + 1f) / steps); Vector3 R(float r, float a, float z) => At(Turn(new Vector2(r, 0), a), z); Vector3 N(float a) { var x = Turn(new Vector2(flat.x, 0), a); return new Vector3(x.x, x.y, flat.y); } int o = v.Count;
                        Add(R(p[i].r, a0, p[i].z), N(a0), p[i].c); Add(R(p[i].r, a1, p[i].z), N(a1), p[i].c); Add(R(p[i + 1].r, a1, p[i + 1].z), N(a1), p[i].c); Add(R(p[i + 1].r, a0, p[i + 1].z), N(a0), p[i].c); bool back = Vector3.Dot(Vector3.Cross(v[o + 1] - v[o], v[o + 2] - v[o]) + Vector3.Cross(v[o + 2] - v[o], v[o + 3] - v[o]), n[o] + n[o + 1]) < 0;
                        foreach (int q in back ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 }) t.Add(o + q);
                    }
                }
                if (part) foreach (var (a, s) in new[] { (from, -1f), (to, 1f) }) { var l = new List<Vector3>(); foreach (var q in p) l.Add(At(Turn(new Vector2(q.r, 0), a), q.z)); var d = Turn(new Vector2(0, s), a); Face(l, new Vector3(d.x, d.y, 0), p[0].c); }
            }
            public Mesh Done(string name) { var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); return m; }
        }
        static Vector2 V(float x, float y) => new Vector2(x, y);

        // ------------------------------------------------------------------ the parts
        static void Ring(Solid s, float z0, float z1) => s.Lathe(new[] { (.0755f, z0, Shade), (.0775f, (z0 + z1) / 2, Shade), (.0755f, z1, Shade), (.060f, z1, Shade) }, 0, 360, 56);
        /// <summary>Half of the broad strip between two pockets. At both ends it is a wall that keeps an upright card in its pocket; it soon falls to the height on which the cards lie, and there a card lying across rests on it.</summary>
        static void Rail(Solid s, float x0, float x1)
        {
            var p = new (float y, float z)[] { (0f, Top), (.0035f, Top), (.0105f, Level), (PocketH - .0105f, Level), (PocketH - .0035f, Top), (PocketH, Top) };
            for (int i = 0; i < p.Length - 1; i++) { var (a, c) = (p[i], p[i + 1]); s.Patch(Shell, Vector3.back, (V(x0, a.y), a.z), (V(x1, a.y), a.z), (V(x1, c.y), c.z), (V(x0, c.y), c.z)); foreach (var (x, d) in new[] { (x0, -1f), (x1, 1f) }) s.Patch(Shade, new Vector3(d, 0, 0), (V(x, a.y), a.z), (V(x, c.y), c.z), (V(x, c.y), Ground + .0002f), (V(x, a.y), Ground + .0002f)); }
        }
        /// <summary>The pockets from u0 on, with their frame and the slots for the spell and trap cards in the outer edge.</summary>
        static void Pockets(Solid s, float u0, int n)
        {
            float u1 = u0 + n * Pitch; s.Box(u0, 0, u1, PocketH, Low, Ground, Blue);
            s.Prism(new[] { V(u0, -.012f), V(u1, -.012f), V(u1, 0), V(u0, 0) }, new[] { V(u0, -.008f), V(u1, -.008f), V(u1, 0), V(u0, 0) }, Low, Top, Shell, Shell); s.Prism(new[] { V(u0, PocketH), V(u1, PocketH), V(u1, .083f), V(u0, .083f) }, new[] { V(u0, PocketH), V(u1, PocketH), V(u1, .075f), V(u0, .075f) }, Low, Top, Shell, Shell);
            for (int i = 0; i < n; i++)
            {
                float m = u0 + (i + .5f) * Pitch, w = PocketW / 2; { const float g = .0022f, l = .0009f, z = Ground - .0003f; float a = m - w + g, b = m + w - g, h = PocketH - g; void Line(float x0, float y0, float x1, float y1) => s.Patch(Light, Vector3.back, (V(x0, y0), z), (V(x1, y0), z), (V(x1, y1), z), (V(x0, y1), z)); Line(a, g, b, g + l); Line(a, h - l, b, h); Line(a, g + l, a + l, h - l); Line(b - l, g + l, b, h - l); } s.Prism(new[] { V(m - .007f, .029f), V(m + .007f, .029f), V(m, .042f) }, new[] { V(m - .005f, .0302f), V(m + .005f, .0302f), V(m, .0395f) }, Ground, Ground - .0009f, Red, Red);
                Rail(s, u0 + i * Pitch, m - w); Rail(s, m + w, u0 + (i + 1) * Pitch);
                Vector2 E(float x, float k) => V(x, Mathf.Lerp(.083f, .075f, k) + .0005f); float Z(float k) => Mathf.Lerp(Low, Top, k); s.Patch(Gold, new Vector3(0, 1, -.5f), (E(m - w + .0005f, .12f), Z(.12f)), (E(m + w - .0005f, .12f), Z(.12f)), (E(m + w - .003f, .88f), Z(.88f)), (E(m - w + .003f, .88f), Z(.88f))); Vector2 G(float x, float k) => E(x, k) + V(0, .0004f); s.Patch(Dark, new Vector3(0, 1, -.5f), (G(m - w + .0014f, .2f), Z(.2f)), (G(m + w - .0014f, .2f), Z(.2f)), (G(m + w - .0036f, .8f), Z(.8f)), (G(m - w + .0036f, .8f), Z(.8f)));
            }
        }
        /// <summary>From the common joint to the inner edge of a blade, under it.</summary>
        static void Lug(Solid s, float turn, float high, float low)
        {
            s.turn = turn; var j = Turn(Joint, -turn); s.Box(j.x - .0170f, j.y, j.x + .0170f, .068f, low, high, Shade); s.move = Joint; s.Lathe(new[] { (0f, low, Shade), (.0195f, low, Shade), (.0195f, high, Shade), (0f, high, Shade) }, 0, 360, 28); s.move = Vector2.zero; s.turn = 0;
        }
        /// <summary>The front piece carries the joint, the rear one runs out half as far: together they are a telescope, short enough to vanish in the shell.</summary>
        static Mesh MakeBearer()
        {
            var s = new Solid { turn = Tilt / 2 }; float j = Joint.magnitude; s.Box(-.0220f, j - .045f, .0220f, j, .0186f, .0154f, Shade); s.Box(-.0090f, j - .043f, .0090f, j - .022f, .0189f, .0184f, Dark); s.move = Joint; s.Lathe(new[] { (0f, .0194f, Dark), (.009f, .0194f, Gold), (.012f, .0194f, Shell), (.0235f, .0188f, Shell), (.0235f, .0151f, Shell), (0f, .0151f, Shell) }, 0, 360, 24); return s.Done("Traeger");
        }
        static Mesh sleeve; public static Mesh Sleeve => sleeve ? sleeve : sleeve = MakeSleeve();
        static Mesh MakeSleeve() { var s = new Solid { turn = Tilt / 2 }; s.Box(-.0265f, -.005f, .0265f, .040f, .0194f, .0147f, Shell, .0004f); s.Box(-.0215f, -.003f, .0215f, .0405f, .0190f, .0152f, Dark); return s.Done("Traegerhuelse"); }
        static Mesh MakeClasp()
        {
            var s = new Solid(); Ring(s, .0055f, .0015f); Ring(s, .0110f, .0065f); return s.Done("Halterung");
        }
        static Mesh MakeUnder()
        {
            // the dark band is the groove out of which the bearer runs; the core is narrow, so that the folded blades find room beside it
            var s = new Solid(); s.Lathe(new[] { (0f, .0275f, Dark), (.036f, .0275f, Gold), (.039f, .0275f, Shade), (.0675f, .0275f, Shade), (.0725f, .0225f, Shade), (.0725f, .0197f, Dark), (.0725f, .0143f, Shade), (.071f, .0125f, Gold), (.071f, .0115f, Shade), (.012f, .0115f, Dark), (.012f, .0012f, Dark), (0f, .0012f, Dark) }, 0, 360, 56);
            // the mouth of the drawer with the keys
            s.Lathe(new[] { (.0682f, .0270f, Dark), (.0729f, .0224f, Dark), (.0729f, .0128f, Dark) }, 270 - 60, 270 + 60, 24);
            return s.Done("Unterschale");
        }
        /// <summary>How far the straight inner edge of the whole field lies from the middle of the body. It runs across to the axis, so folded back by a right angle both edges are parallel.</summary>
        static float Edge => Vector2.Dot(Seam + V(-.004f - Row, -.012f), Axis);
        /// <summary>The solid piece between the pockets and that edge: widest where both blades meet. It falls a little towards the body and slides under it. side: 1 = long blade, -1 = short one; "end": where it ends on the inner line, "cut": the way from there to the edge.</summary>
        static void Wedge(Solid s, int side, Vector2 end, Vector2 cut)
        {
            var a = V(side * Axis.x, Axis.y); float seam = Vector2.Dot(Seam, Axis); Vector2 Down(Vector2 p, Vector2 way) => p + way * ((Edge - seam - Vector2.Dot(p, a)) / Vector2.Dot(way, a)); const float flat = .0022f, low = .0115f;
            Vector2 mid = V(-side * .0007f, -.010f), far = end + V(0, .002f), e1 = Down(far, cut), e0 = Down(mid, -a); var l = new[] { mid, far, e1, e0 }; s.Prism(l, l, low, flat, Shade, Shell); Vector2 m2 = V(-side * .0013f, -.0078f), f2 = end + V(0, .0042f); s.Patch(Shell, new Vector3(0, -.2f, -1), (m2, Top), (f2, Top), (e1, flat), (e0, flat));
            s.Patch(Shade, new Vector3(-side, 0, 0), (f2, Top), (e1, flat), (far, flat)); s.Patch(Shade, new Vector3(side, 0, 0), (m2, Top), (e0, flat), (mid, flat));
        }
        static Mesh MakeLong()
        {
            var s = new Solid(); Lug(s, 0, .0120f, .0133f); s.move = Seam; Pockets(s, -.004f - Row, 3); Wedge(s, 1, V(-.004f - Row, -.012f), -Axis);
            s.Prism(new[] { V(-.004f, -.012f), V(-.0007f, -.012f), V(.0170f, .083f), V(-.004f, .083f) }, new[] { V(-.004f, -.008f), V(-.0015f, -.008f), V(.0155f, .075f), V(-.004f, .075f) }, Low, Top, Shell, Shell); return s.Done("Lange Platte");
        }
        static Mesh MakeTip()
        {
            var s = new Solid { move = Seam }; const float e = -.004f - Row; s.Prism(new[] { V(e, -.012f), V(e - .062f, -.0005f), V(e - .010f, .082f), V(e, .083f) }, new[] { V(e, -.008f), V(e - .053f, .0018f), V(e - .009f, .073f), V(e, .075f) }, Low, Top, Shell, Shell);
            s.Prism(new[] { V(e - .007f, -.0020f), V(e - .040f, .0042f), V(e - .0135f, .050f), V(e - .007f, .051f) }, new[] { V(e - .009f, .0006f), V(e - .0365f, .0060f), V(e - .0125f, .0475f), V(e - .009f, .0482f) }, Top, Top - .0018f, Steel, Pale); s.Box(e - .0005f, -.002f, e + Slide + .004f, PocketH + .002f, .0112f, .0062f, Gold); s.Box(e - .0002f, 0, e + Slide + .002f, PocketH, .0070f, .0058f, Dark); return s.Done("Spitze mit Fach");
        }
        static Mesh MakeShort()
        {
            var s = new Solid(); Lug(s, Tilt, .0134f, .0149f); s.move = SeamB; s.turn = Tilt; Pockets(s, .004f, 2); float e = .004f + 2 * Pitch; Wedge(s, -1, V(e + .012f, -.012f), V(-.046f, -.092f).normalized);
            s.Prism(new[] { V(.0007f, -.012f), V(.004f, -.012f), V(.004f, .083f), V(-.0170f, .083f) }, new[] { V(.0015f, -.008f), V(.004f, -.008f), V(.004f, .075f), V(-.0155f, .075f) }, Low, Top, Shell, Shell);
            s.Prism(new[] { V(e, -.012f), V(e + .012f, -.012f), V(e + .058f, .080f), V(e, .083f) }, new[] { V(e, -.008f), V(e + .010f, -.008f), V(e + .0505f, .073f), V(e, .075f) }, Low, Top, Shell, Shell); s.Prism(new[] { V(e + .006f, .004f), V(e + .0100f, .004f), V(e + .0385f, .062f), V(e + .006f, .064f) }, new[] { V(e + .008f, .0065f), V(e + .0095f, .0065f), V(e + .0355f, .0600f), V(e + .008f, .0615f) }, Top, Top - .0018f, Steel, Pale); return s.Done("Kurze Platte");
        }
        static Mesh MakeBody()
        {
            var s = new Solid(); s.Lathe(new[] { (0f, .0100f, Dark), (.0115f, .0100f, Dark), (.0115f, .0012f, Shade), (.0765f, .0010f, Shell), (.0745f, -.0030f, Gold), (.0735f, -.0035f, Red), (.063f, -.0088f, Shell), (.061f, -.0100f, Shell), (0f, -.0100f, Shell) }, 0, 360, 56);
            foreach (var (a, b) in new[] { (146f, 165f), (15f, 34f) }) s.Lathe(new[] { (.079f, .0010f, Shell), (.0785f, -.006f, Shell), (.073f, -.0105f, Shell), (.066f, -.0110f, Shade), (.063f, -.008f, Shade) }, a, b, 10);
            // deck: a tray towards the hand, open at its end
            s.Prism(new[] { V(.020f, -.040f), V(.092f, -.040f), V(.098f, -.034f), V(.098f, .010f), V(.092f, .016f), V(.020f, .016f) }, .0010f, -.0105f, Shell, Dark); foreach (int k in new[] { -1, 1 }) s.Prism(new[] { V(.020f, -.012f + k * .0245f), V(.094f, -.012f + k * .0245f), V(.090f, -.012f + k * .029f), V(.020f, -.012f + k * .029f) }, new[] { V(.022f, -.012f + k * .0245f), V(.078f, -.012f + k * .0245f), V(.076f, -.012f + k * .0275f), V(.022f, -.012f + k * .0275f) }, -.0090f, -.0215f, Shell, Red); s.Box(.0175f, -.038f, .0208f, .014f, -.0090f, -.0215f, Shell, .0004f);
            // graveyard: a frame on the dome; extra deck: a narrow box towards the elbow
            s.Box(-.0515f, -.0478f, -.0005f, .0232f, -.003f, -.0108f, Shell, .0010f); s.Box(-.0497f, -.0460f, -.0023f, .0214f, -.0100f, -.0112f, Dark); s.Prism(new[] { V(-.101f, -.034f), V(-.094f, -.040f), V(-.040f, -.040f), V(-.040f, .016f), V(-.094f, .016f), V(-.101f, .010f) }, .0010f, -.0055f, Shell, Dark); foreach (int k in new[] { -1, 1 }) s.Box(-.094f, -.012f + k * .026f - .0018f, -.050f, -.012f + k * .026f + .0018f, -.005f, -.0092f, Shade, .0005f);
            // life points: a wedge that carries the screen
            var size = ScreenSize; Vector2 at = Screen; float c = Mathf.Cos(Lean * Mathf.Deg2Rad), sin = Mathf.Sin(Lean * Mathf.Deg2Rad), h = size.y / 2 + .003f, w = size.x / 2 + .003f; Vector2 L(float x, float y) => at + V(x, y * c); (Vector2, float) P(float x, float y, float d) => (L(x, y) + V(0, sin * d), Screen.z - y * sin + d * c);
            Vector2[] foot = { L(-w - .004f, -h), L(w + .004f, -h), L(w + .004f, h + .004f), L(-w - .004f, h + .004f) }; void Side(Vector3 to, params (Vector2, float)[] l) => s.Patch(Shell, to, l); var a0 = P(-w, -h, .001f); var a1 = P(w, -h, .001f); var a2 = P(w, h, .001f); var a3 = P(-w, h, .001f); const float g = .0005f; Side(Vector3.down, (foot[0], g), (foot[1], g), a1, a0); Side(Vector3.right, (foot[1], g), (foot[2], g), a2, a1); Side(Vector3.up, (foot[2], g), (foot[3], g), a3, a2); Side(Vector3.left, (foot[3], g), (foot[0], g), a0, a3); s.Patch(Gold, new Vector3(0, -.5f, -1), a0, a1, a2, a3); s.Patch(Shade, Vector3.forward, (foot[0], g), (foot[1], g), (foot[2], g), (foot[3], g));      // closed underneath as well: the corners reach over the rim
            s.Patch(Glass, new Vector3(0, -.5f, -1), P(-size.x / 2, -size.y / 2, .0004f), P(size.x / 2, -size.y / 2, .0004f), P(size.x / 2, size.y / 2, .0004f), P(-size.x / 2, size.y / 2, .0004f));
            return s.Done("Hauptteil");
        }
        /// <summary>A plain plate with round corners; two arms reach into the body to the hinge.</summary>
        static Mesh MakeFlap()
        {
            var s = new Solid(); Vector2[] Plate(float x, float low, float high, float r) { var l = new List<Vector2>(); for (int q = 0; q < 4; q++) for (int i = 0; i <= 5; i++) { float a = (q + i / 5f) * Mathf.PI / 2; l.Add(V((q == 0 || q == 3 ? x - r : r - x) + r * Mathf.Cos(a), (q < 2 ? high - r : low + r) + r * Mathf.Sin(a))); } return l.ToArray(); }
            s.Prism(Plate(FlapW - .002f, -.0545f, -.002f, .008f), Plate(FlapW, -.0565f, 0, .010f), .0065f, 0, Shade, Shell); s.Prism(Plate(.0605f, -.0345f, -.0030f, .007f), .001f, -.0006f, Dark, Dark);
            foreach (int k in new[] { -1, 1 }) s.Box(k * .030f - .007f, -.012f, k * .030f + .007f, .0170f, .0064f, .0034f, Shade); return s.Done("Ausklappteil");
        }
    }
}
