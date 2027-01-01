using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>A piece of the real floor that breaks: the pieces show the camera picture of the room. What opens below, and when, is up to the heirs.</summary>
    public abstract class Broken : MonoBehaviour
    {
        protected float hx, hb, hf, bx, bb, bf; protected System.Random rnd = new System.Random(7); protected readonly List<Object> own = new List<Object>(); protected virtual int Stones => 90;
        protected float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
        /// <summary>Does the floor fall at this place?</summary>
        protected virtual bool Inside(Vector2 p) { float x = p.x / hx, z = p.y / (p.y > 0 ? hf : hb); return x * x * x * x + z * z * z * z < 1; }
        /// <summary>When a piece so far from the middle breaks off.</summary>
        protected virtual float When(float far) => Mathf.Max(Abyss.Crack + far * .33f + .6f, Abyss.Break + 4.4f * Mathf.Pow(Mathf.Clamp01(1 - far / 2.3f), .85f) + R(-.1f, .75f));
        protected GameObject Show(string n, Mesh k, Material m) { own.Add(k); var g = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(transform, false); g.GetComponent<MeshFilter>().sharedMesh = k; var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g; }
        protected Material Mat(int kind, int queue) { var m = new Material(Shader.Find("Duell/Abyss")) { renderQueue = queue }; m.SetFloat("_Kind", kind); m.EnableKeyword("_K" + kind); m.SetTexture("_BaseMap", Resources.Load<Texture2D>("Beton")); own.Add(m); return m; }
        /// <summary>The pieces of the floor look like the empty picture does right now.</summary>
        public abstract void Room();
        protected virtual void OnDestroy() { foreach (var o in own) Destroy(o); }

        protected class Shape
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector4> uv = new List<Vector4>(), a = new List<Vector4>(), b = new List<Vector4>(); public readonly List<Color> c = new List<Color>(); public readonly List<int> t = new List<int>();
            public Vector4 A, B; public Color C = Color.white;
            public int Add(Vector3 p, Vector3 q, Vector4 u) { v.Add(p); n.Add(q); uv.Add(u); a.Add(A); b.Add(B); c.Add(C); return v.Count - 1; }
            public void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 s, float kind, bool flatUv = false) { var m = Vector3.Cross(q - p, r - p).normalized; int i = v.Count; foreach (var x in new[] { p, q, r, s }) Add(x, m, U(x, m, kind)); t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            /// <summary>Normals out of the triangles; corners at the same place share them, so no seam shows.</summary>
            static void Smooth(Mesh m) { m.RecalculateNormals(); var p = m.vertices; var q = m.normals; var d = new Dictionary<Vector3, Vector3>(); Vector3 K(Vector3 a) => new Vector3(Mathf.Round(a.x * 2000), Mathf.Round(a.y * 2000), Mathf.Round(a.z * 2000)); for (int i = 0; i < p.Length; i++) { var k = K(p[i]); d.TryGetValue(k, out var s); d[k] = s + q[i]; } for (int i = 0; i < p.Length; i++) q[i] = d[K(p[i])].normalized; m.normals = q; }
            public static Vector4 U(Vector3 x, Vector3 m, float kind) => Mathf.Abs(m.y) > .7f ? new Vector4(x.x, x.z, 1, kind) : Mathf.Abs(m.x) > Mathf.Abs(m.z) ? new Vector4(x.z, x.y, 1, kind) : new Vector4(x.x, x.y, 1, kind);
            /// <summary>A bar from p to q with a rectangular cut.</summary>
            public void Bar(Vector3 p, Vector3 q, float w, float h, float kind)
            {
                var d = (q - p).normalized; var s = Vector3.Cross(Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up, d).normalized * w / 2; var u = Vector3.Cross(d, s).normalized * h / 2;
                void Side(Vector3 x, Vector3 y) => Quad(p + x, p + y, q + y, q + x, kind); Side(s + u, s - u); Side(-s - u, -s + u); Side(-s + u, s + u); Side(s - u, -s - u); Quad(p - s - u, p + s - u, p + s + u, p - s + u, kind); Quad(q + s - u, q - s - u, q - s + u, q + s + u, kind);
            }
            public Mesh Make(string name, bool shade = false) { var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, a); m.SetUVs(2, b); m.SetColors(c); m.SetTriangles(t, 0); if (shade) Smooth(m); m.bounds = new Bounds(Vector3.down * 40, new Vector3(100, 100, 100)); m.UploadMeshData(true); return m; }
        }
        protected class Cell { public Vector2 site; public List<Vector2> p = new List<Vector2>(); public List<int> next = new List<int>(); public bool falls; public float at, tear = -1; public Vector3? spin; }      // tear: when its cracks show, spin: how it turns while it falls; both else by chance

        /// <summary>Breaks run outward from the feet and around them: places on uneven rings, each piece is what lies nearest to its place.</summary>
        protected virtual List<Cell> Split()
        {
            var l = new List<Cell> { new Cell { site = Vector2.zero } }; float r = 0; int[] n = { 5, 8, 11, 14, 17, 20, 23 }; for (int k = 0; k < n.Length; k++) { r += .40f + k * .035f; for (int i = 0; i < n[k]; i++) { float w = (i + R(-.62f, .62f) + k * .5f) / n[k] * 6.2832f, q = r + R(-.2f, .24f); var s = new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * q; if (Mathf.Abs(s.x) < bx + .3f && s.y > -bb - .3f && s.y < bf + .3f) l.Add(new Cell { site = s }); } }
            foreach (var c in l)
            {
                var p = new List<Vector2> { new Vector2(-bx, -bb), new Vector2(bx, -bb), new Vector2(bx, bf), new Vector2(-bx, bf) }; var e = new List<int> { -1, -1, -1, -1 };
                for (int j = 0; j < l.Count && p.Count > 0; j++)
                {
                    var o = l[j]; if (o == c) continue; var d = o.site - c.site; float lim = (o.site.sqrMagnitude - c.site.sqrMagnitude) / 2; var p2 = new List<Vector2>(); var e2 = new List<int>();
                    for (int i = 0; i < p.Count; i++) { var x = p[i]; var y = p[(i + 1) % p.Count]; float a = Vector2.Dot(x, d) - lim, b = Vector2.Dot(y, d) - lim; if (a <= 0) { p2.Add(x); e2.Add(e[i]); if (b > 0) { p2.Add(Vector2.Lerp(x, y, a / (a - b))); e2.Add(j); } } else if (b <= 0) { p2.Add(Vector2.Lerp(x, y, a / (a - b))); e2.Add(e[i]); } } p = p2; e = e2;
                }
                // no break is straight: every edge gets a few corners, the same ones for both neighbours
                for (int i = 0; i < p.Count; i++)
                {
                    var x = p[i]; var y = p[(i + 1) % p.Count]; if ((x - y).sqrMagnitude < 1e-6f) continue; c.p.Add(x); c.next.Add(e[i]); if (e[i] < 0) continue; bool turn = x.x > y.x || x.x == y.x && x.y > y.y; if (Mathf.Abs(x.x - y.x) < 1e-3f) turn = x.y > y.y; var u = turn ? y : x; var w = turn ? x : y; var side = new Vector2(-(w - u).y, (w - u).x); int m = side.magnitude > .16f ? 3 : 1;
                    for (int k = 1; k <= m; k++) { float t = (turn ? m + 1 - k : k) / (m + 1f); var q = Vector2.Lerp(u, w, t); q += side * ((Mathf.PerlinNoise(Mathf.Round(q.x * 200) * .083f + 40, Mathf.Round(q.y * 200) * .083f + 40) - .5f) * .2f); c.p.Add(q); c.next.Add(e[i]); }
                }
                float far = c.site.magnitude; c.falls = Inside(c.site) || far < .01f; c.at = far < .01f ? Abyss.Island : c.falls ? When(far) : 9999;
            }
            return l;
        }
        protected Mesh Floor(List<Cell> cells)
        {
            var s = new Shape(); const float thick = .17f; var down = Vector3.down * thick;
            foreach (var c in cells)
            {
                if (c.p.Count < 3) continue; var mid = Vector2.zero; foreach (var q in c.p) mid += q; mid /= c.p.Count; float far = mid.magnitude; s.A = new Vector4(mid.x, mid.y, c.at, Abyss.Crack + far * .33f + R(0, .12f) + (far > 1.1f ? .22f : 0)); var axis = new Vector3(R(-1, 1), R(-.3f, .3f), R(-1, 1)).normalized * R(.6f, 2.2f); if (c.tear >= 0) s.A.w = c.tear; if (c.spin is Vector3 own_) axis = own_; s.B = new Vector4(axis.x, axis.y, axis.z, c.at == Abyss.Island ? .05f : R(.004f, .045f));
                var top = new Vector3(mid.x, 0, mid.y); for (int i = 0; i < c.p.Count; i++)
                {
                    var x = c.p[i]; var y = c.p[(i + 1) % c.p.Count]; var e = (y - x).normalized; float off = c.next[i] < 0 ? 1 : Mathf.Abs((mid.x - x.x) * e.y - (mid.y - x.y) * e.x), rim = c.next[i] < 0 ? 1 : 0; var X = new Vector3(x.x, 0, x.y); var Y = new Vector3(y.x, 0, y.y);
                    int k = s.Add(top, Vector3.up, new Vector4(mid.x, mid.y, off, 0)); s.Add(X, Vector3.up, new Vector4(x.x, x.y, rim, 0)); s.Add(Y, Vector3.up, new Vector4(y.x, y.y, rim, 0)); s.t.AddRange(new[] { k, k + 2, k + 1 });
                    var X2 = Vector3.Lerp(X, top, c.falls ? .09f : -.03f) + down; var Y2 = Vector3.Lerp(Y, top, c.falls ? .09f : -.03f) + down; var m = new Vector3(e.y, 0, -e.x); if (Vector3.Dot(m, X - top) < 0) m = -m; float L = (y - x).magnitude, u0 = x.x * 3 + x.y;
                    if (c.next[i] >= 0) { k = s.Add(X, m, new Vector4(u0, 0, 1, 1)); s.Add(Y, m, new Vector4(u0 + L * 2, 0, 1, 1)); s.Add(Y2, m, new Vector4(u0 + L * 2, thick * 2, 1, 1)); s.Add(X2, m, new Vector4(u0, thick * 2, 1, 1)); s.t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
                    if (c.falls) { k = s.Add(top + down, Vector3.down, new Vector4(mid.x, mid.y, 1, 2)); s.Add(X2, Vector3.down, new Vector4(x.x, x.y, 1, 2)); s.Add(Y2, Vector3.down, new Vector4(y.x, y.y, 1, 2)); s.t.AddRange(new[] { k, k + 1, k + 2 }); }
                }
            }
            // stones from the edge, some much later: they show how long the way down is
            for (int i = 0; i < Stones; i++)
            {
                float w = R(0, 6.283f), z = Mathf.Sin(w), q = R(.86f, .98f), size = R(.012f, .05f) * (i % 9 == 0 ? 1.8f : 1); var p = new Vector3(Mathf.Cos(w) * hx * q, -.07f, z * (z > 0 ? hf : hb) * q); s.A = new Vector4(p.x, p.z, Abyss.Break + R(.1f, 6.5f), 9999); var ax = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)).normalized * R(2, 8); s.B = new Vector4(ax.x, ax.y, ax.z, 0);
                var o = new Vector3[5]; for (int k = 0; k < 5; k++) o[k] = p + new Vector3(R(-1, 1), k == 0 ? 1 : k == 4 ? -1 : R(-.4f, .4f), R(-1, 1)) * size; int[] f = { 0, 1, 2, 0, 2, 3, 0, 3, 1, 4, 2, 1, 4, 3, 2, 4, 1, 3 }; for (int k = 0; k < 18; k += 3) { var a = o[f[k]]; var b = o[f[k + 1]]; var c = o[f[k + 2]]; var m = Vector3.Cross(b - a, c - a).normalized; if (Vector3.Dot(m, a - p) < 0) m = -m; int j = s.Add(a, m, new Vector4(a.x * 4, a.z * 4, 1, 3)); s.Add(b, m, new Vector4(b.x * 4, b.z * 4, 1, 3)); s.Add(c, m, new Vector4(c.x * 4, c.z * 4, 1, 3)); s.t.AddRange(new[] { j, j + 1, j + 2 }); }
            }
            return s.Make("Bruchboden");
        }
        /// <summary>Everything that stays closed, seen by nobody: it hides the shaft under the real floor.</summary>
        protected Mesh Cover(List<Cell> cells)
        {
            var s = new Shape(); const float y = -.004f, big = 45; foreach (var c in cells) if (!c.falls && c.p.Count > 2) { int k = s.v.Count; foreach (var q in c.p) s.Add(new Vector3(q.x, y, q.y), Vector3.up, Vector4.zero); int m = s.Add(new Vector3(c.site.x, y, c.site.y), Vector3.up, Vector4.zero); var mid = Vector2.zero; foreach (var q in c.p) mid += q; mid /= c.p.Count; s.v[m] = new Vector3(mid.x, y, mid.y); for (int i = 0; i < c.p.Count; i++) s.t.AddRange(new[] { m, k + i, k + (i + 1) % c.p.Count }); }
            void Plate(float x0, float x1, float z0, float z1) => s.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), 0); Plate(-big, -bx, -big, big); Plate(bx, big, -big, big); Plate(-bx, bx, -big, -bb); Plate(-bx, bx, bf, big); return s.Make("Rand");
        }
        /// <summary>The torn rim of the ground around the hole.</summary>
        protected Mesh Shaft(List<Cell> cells)
        {
            var s = new Shape();
            foreach (var c in cells) if (!c.falls) for (int i = 0; i < c.p.Count; i++)
            {
                int j = c.next[i]; if (j < 0 || !cells[j].falls) continue; var x = c.p[i]; var y = c.p[(i + 1) % c.p.Count]; var d = (c.site - cells[j].site).normalized; var back = new Vector3(d.x, 0, d.y); Vector3 A = new Vector3(x.x, -.172f, x.y), B = new Vector3(y.x, -.172f, y.y);
                for (int k = 0; k < 2; k++) { float L = R(.25f, .7f) + (k == 0 ? R(0, 1.3f) * R(0, 1) : 0); var tip = Vector3.Lerp(A, B, R(.2f, .8f)) + back * (.12f + L * R(.15f, .45f)) + Vector3.down * L; var o = back * (.02f + k * .1f); var n = Vector3.Cross(B - A, tip - A).normalized; if (Vector3.Dot(n, back) > 0) n = -n; s.C = new Color(R(.55f, 1), 0, 0, 1); int q = s.v.Count; foreach (var v in new[] { A + o, B + o, tip + o }) s.Add(v, n, Shape.U(v, n, 0)); s.t.AddRange(new[] { q, q + 1, q + 2 }); }
            }
            return s.Make("Abbruch");
        }
    }

    /// <summary>
    /// The fear of falling. The real floor under the feet cracks and breaks away slowly, piece after piece, from the edge towards the feet: the pieces show the camera picture of the room, so it is the player's own floor that falls. Below there is no bottom:
    /// a black deep without walls in which shadows turn far down, one layer under the other without end. For a moment only the piece under the feet is left, then that falls too.
    /// Ghostly hands climb out of the black, each by strokes of its own, faster and faster. For the opponent they come through the gaps, take hold when the last piece has gone and pull it down. Under this player the floor goes first, all of it; only then they come, from far below, and in the end one or two at a time seize the feet, pull and let go again. It stays open right where the duel was lost, until the next one begins: then everything flies back and slams shut. Real geometry with real depth for both eyes, in five draw
    /// calls; the pieces and the hands are moved by the shader, which also works out the layers of shadow for each eye, at the corners of a net and not for every point: the PICO has no time for that.
    /// </summary>
    public class Abyss : Broken
    {
        // when what happens, in seconds; Slam and Gone count from the moment it is told to shut
        public const float Crack = .15f, Break = 1.1f, Island = 6.55f, Dark = 7.05f, Hands = 1.6f, Reach = Island + 1.1f, Seize = Reach + 5.6f, Quiet = 7.45f, Back = Island + 2.6f, Slam = 1.9f, Gone = 3.2f; const float Settled = .6f;
        /// <summary>How far down the last piece is, so many seconds after it has gone (before that it sags): the same reckoning as in the shader.</summary>
        public static float Fallen(float f) => .05f * Stage.Ease(Mathf.Clamp01((f + .45f) / .4f)) + 4.9f * Mathf.Max(0, f) * Mathf.Max(0, f);
        static readonly int ClockId = Shader.PropertyToID("_Clock"), RoomId = Shader.PropertyToID("_Room"), FadeId = Shader.PropertyToID("_Fade"), FogId = Shader.PropertyToID("_Fog"), LiftId = Shader.PropertyToID("_Lift"), LitId = Shader.PropertyToID("_Lit"), RiseId = Shader.PropertyToID("_Rise"), FeetId = Shader.PropertyToID("_Feet"), GrabId = Shader.PropertyToID("_Grab"), DragId = Shader.PropertyToID("_Drag");
        Stage stage; Material floor, shaft, deep, arms; GameObject below, abyss, reach, cover; 
        static readonly List<Abyss> all = new List<Abyss>(); float pace = 1, shut = -1, haste = 1, from; bool mine; /// <summary>For the one who lost: the hands feel it shut.</summary>
        public System.Action<float, float> buzz; public float Age { get; private set; }

        /// <param name="feet">where the loser stands, in the stage</param><param name="front">metres to the middle of the arena</param><param name="turn">looks to the middle</param><param name="mine">under the player of this headset</param>
        public static Abyss Make(Stage s, Vector3 feet, float front, Quaternion turn, bool mine)
        {
            var g = new GameObject("Abgrund"); g.transform.SetParent(s.transform, false); g.transform.localPosition = feet; g.transform.localRotation = turn; g.transform.localScale = Vector3.one / s.U; var y = g.AddComponent<Abyss>(); y.stage = s; y.pace = s.speed; y.mine = mine; all.Add(y);
            y.hx = 1.6f; y.hb = 1.25f; y.hf = Mathf.Clamp(front - .35f, .55f, 1.9f); y.bx = y.hx + .95f; y.bb = y.hb + .9f; y.bf = y.hf + .45f; y.Build(); return y;
        }
        /// <summary>A place over the hole, in the stage; k = 1 on the edge.</summary>
        public Vector3 On(float w, float k, float y = 0) { float c = Mathf.Cos(w), s = Mathf.Sin(w); return transform.localPosition + transform.localRotation * new Vector3(c * hx * k, y, s * (s > 0 ? hf : hb) * k) / stage.U; }
        /// <summary>The duel is put away. What opened under this player stays where it is, below somebody else it shuts.</summary>
        public static void Keep() { foreach (var y in all.ToArray()) { y.transform.SetParent(null, true); if (!y.mine) y.Shut(); } }
        /// <summary>The next duel begins, or the disk folds away because this was the last one: whatever is still open goes shut. haste: so many times as fast.</summary>
        public static void ShutAll(float haste = 1) { foreach (var y in all.ToArray()) { y.haste = Mathf.Max(y.haste, haste); y.Shut(); } }
        void Shut() { if (shut >= 0) return; if (Age < Crack) { Destroy(gameObject); return; } from = Mathf.Min(Age, Island + 1.5f); shut = 0; Sfx.Play("collapse", transform.position); buzz?.Invoke(.35f, 1.2f); }

        // ------------------------------------------------------------------ building

        void Build()
        {
            var mask = Mat(0, 1980); mask.SetFloat("_Colors", 0); deep = Mat(4, 1985); shaft = Mat(1, 1990); arms = Mat(3, 1991); arms.SetFloat("_Dst", 10); arms.SetFloat("_Cull", 2); arms.SetFloat("_Pace", mine ? 5.5f : 4.5f); floor = Mat(2, 1995);
            var cells = Split(); Show("Bruchboden", Floor(cells), floor); cover = Show("Rand", Cover(cells), mask); abyss = Show("Schacht", Net(), deep); below = Show("Abbruch", Shaft(cells), shaft); reach = Show("Arme", Arms(cells, 14), arms); arms.SetFloat("_High", mine ? 0 : 1.15f); cover.SetActive(false); abyss.SetActive(false); below.SetActive(false); reach.SetActive(false); Set(0); Room();
        }
        /// <summary>What the empty picture looks like right now: see-through to the room, darkened a little. The unbroken floor and the top of every piece look exactly like that.</summary>
        public override void Room() { var cam = Fx.Eye ? Fx.Eye.GetComponent<Camera>() : null; if (cam) floor.SetColor(RoomId, cam.backgroundColor); }
        void LateUpdate() => Room();
        /// <summary>The endless deep: a net just under the floor, a little wider than the hole. The shader works out at every corner what one sees through it, and puts it behind everything else.</summary>
        Mesh Net()
        {
            var s = new Shape(); const float step = .06f; float x0 = -hx - .4f, z0 = -hb - .4f; int nx = Mathf.CeilToInt((hx * 2 + .8f) / step), nz = Mathf.CeilToInt((hb + hf + .8f) / step); for (int z = 0; z <= nz; z++) for (int x = 0; x <= nx; x++) s.Add(new Vector3(x0 + x * step, -.01f, z0 + z * step), Vector3.up, Vector4.zero);
            for (int z = 0; z < nz; z++) for (int x = 0; x < nx; x++) { int k = z * (nx + 1) + x; s.t.AddRange(new[] { k, k + nx + 1, k + 1, k + 1, k + nx + 1, k + nx + 2 }); } return s.Make("Tiefe");
        }
        /// <summary>Under this player every hand waits for the last piece, below the opponent only until the floor over it has gone.</summary>
        Mesh Arms(List<Cell> cells, int count)
        {
            var b = Resources.Load<TextAsset>("Arm").bytes; int n = System.BitConverter.ToInt32(b, 0), ni = System.BitConverter.ToInt32(b, 4); float F(int o) => System.BitConverter.ToSingle(b, o); Vector3 P(int o) => new Vector3(F(o), F(o + 4), F(o + 8)); var v = new Vector3[n]; var m = new Vector3[n]; var v2 = new Vector3[n]; var m2 = new Vector3[n]; var c = new Color[n]; var ix = new int[ni];
            for (int i = 0; i < n; i++) { int o = 8 + i * 52; v[i] = P(o); m[i] = P(o + 12); v2[i] = P(o + 24); m2[i] = P(o + 36); c[i] = new Color32(b[o + 48], b[o + 49], b[o + 50], 255); } for (int i = 0; i < ni; i++) ix[i] = System.BitConverter.ToUInt16(b, 8 + n * 52 + i * 2);
            var s = new Shape(); for (int k = 0; k < count; k++)
            {
                float w = k * 2.4f + R(-.3f, .3f), r = .42f + .66f * Mathf.Sqrt((k + .5f) / count), size = R(1.5f, 1.95f) * (k % 5 == 0 ? 1.2f : 1), z = Mathf.Sin(w) * r; int at = s.v.Count; s.A = new Vector4(Mathf.Cos(w) * r * hx * .8f, 0, z * (z > 0 ? hf : hb) * .8f, k * 1.37f + R(0, 1)); var place = new Vector2(s.A.x, s.A.z); float free = 0, near = 9; foreach (var g in cells) near = Mathf.Min(near, (g.site - place).magnitude); foreach (var g in cells) if (g.falls && g.at < Island && (g.site - place).magnitude < Mathf.Max(.26f, near + .06f)) free = Mathf.Max(free, g.at); float wait = mine ? Reach + R(0, 1.8f) : Mathf.Max(Hands + R(0, .4f), free - .5f);
                for (int i = 0; i < n; i++) { s.B = new Vector4(m2[i].x, m2[i].y, m2[i].z, wait); s.C = c[i]; s.Add(v[i], m[i], new Vector4(v2[i].x, v2[i].y, v2[i].z, size)); } foreach (int i in ix) s.t.Add(at + i);
            }
            return s.Make("Arme");
        }

        // ------------------------------------------------------------------ the course of it
        static float Part(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));
        void Set(float t)
        {
            // shutting: what fell comes flying up again, the last piece first, and the arms are drawn down
            bool back = shut >= 0; float settled = Mathf.Min(from, Settled), clock = !back ? Mathf.Min(t, 14) : shut < Slam ? Mathf.Lerp(from, settled, Mathf.Pow(Part(shut, .15f, Slam), .8f)) : Mathf.Lerp(settled, 0, Part(shut, Slam, Slam + .7f)), down = 1 - Stage.Ease(Part(shut, 0, 1.1f));
            bool open = t >= Crack && shut < Slam; if (below.activeSelf != open) { below.SetActive(open); abyss.SetActive(open); cover.SetActive(open); } bool grab = t > (mine ? Reach : Hands) && down > 0; if (reach.activeSelf != grab) reach.SetActive(grab);
            floor.SetFloat(ClockId, clock); floor.SetFloat(FadeId, 1 - Stage.Ease(Part(shut, Slam + .45f, Gone)));
            float night = Stage.Ease(Part(t, Dark, Dark + 1.2f)), fog = Mathf.Lerp(24, 7, night); shaft.SetFloat(FogId, fog); floor.SetFloat(FogId, shut < Slam ? fog : 99); arms.SetFloat(FogId, 5.6f); deep.SetFloat(LitId, Mathf.Lerp(1, .45f, night));
            // the shadows sink without end; when the last piece falls they rush upwards for a second. 
            float d = Part(t, Island + .12f, Island + 1.6f); deep.SetFloat(LiftId, t * .07f + 2.6f * Stage.Ease(d)); arms.SetFloat(RiseId, down);
            // the opponent: when the last piece has gone they take hold and go down with it, and after a while they come up once more. This player: now and then one of them gets hold of a foot
            bool again = !mine && t > Back; float after = t - Island; arms.SetFloat(ClockId, again ? Hands + (t - Back) * .8f : t); arms.SetFloat(FeetId, mine ? .3f * Stage.Ease(Part(t, Seize, Seize + 1.5f)) : 0);
            arms.SetFloat(GrabId, mine || again ? 0 : Stage.Ease(Part(after, .02f, .35f)) * down); arms.SetFloat(DragId, mine || again ? 0 : Mathf.Min(30, Fallen(after)));
        }
        void Update()
        {
            Age += Time.deltaTime * pace; if (shut >= 0)
            {
                float old = shut; shut += Time.deltaTime * haste; bool At(float t) => old < t && shut >= t; if (At(Slam - .5f)) Sfx.Play("lunge", transform.position);
                if (At(Slam)) { Sfx.Play("slam", transform.position); Sfx.Play("boom", transform.position); buzz?.Invoke(1, .5f); for (int i = 0; i < 12; i++) { float w = i * .5236f, z = Mathf.Sin(w); Stage.Smoke(transform.TransformPoint(new Vector3(Mathf.Cos(w) * hx, .03f, z * (z > 0 ? hf : hb))), new Color(.36f, .35f, .34f), 1, .3f, .08f, .12f, .5f, .7f); } }
                if (shut > Gone) { Destroy(gameObject); return; }
            }
            Set(Age);
        }
        protected override void OnDestroy() { all.Remove(this); base.OnDestroy(); }
    }
}
