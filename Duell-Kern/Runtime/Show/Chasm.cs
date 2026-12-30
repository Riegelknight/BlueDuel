using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The bottomless pit under a monster. A crack runs around it in the real floor and closes to a circle, then the whole nearly round slab gives way at once, with the monster standing on it, tilts and goes down. Not piece after piece: that belongs to the one who loses (Abyss).
    /// Below is a real shaft: violet rock with faces in it, red light from the bottom. Afterwards the slab flies back up and shuts the hole.
    /// It is built in metres of its own, the whole then made smaller: its rim is always 1.25 from the middle.
    /// </summary>
    public class Chasm : Broken
    {
        const float Rim = 1.25f, Heavy = .45f, Hold = Abyss.Island - .5f, Slab = .17f, Round = 2.9f; const int Around = 108, Down = 26, Faces = 6;
        Material floor, wall, pool; GameObject cover, below; float clock, deep, seed; Vector3 mid, spin; protected override int Stones => 26;
        /// <summary>How far down the bottom is, in the world.</summary>
        public float Depth => deep * transform.lossyScale.y; public bool Open => clock > Abyss.Crack;

        /// <param name="radius">of the hole, in the stage</param><param name="depth">down to the red, in the stage</param>
        public static Chasm Make(Stage s, Vector3 at, float radius, float depth)
        {
            var g = new GameObject("Fallgrube"); g.transform.SetParent(s.transform, false); g.transform.localPosition = new Vector3(at.x, 0, at.z); g.transform.localRotation = Quaternion.Euler(0, Random.value * 360, 0); float k = radius / Rim; g.transform.localScale = Vector3.one * k;
            var y = g.AddComponent<Chasm>(); y.deep = depth / k; y.seed = Random.value * 50; y.rnd = new System.Random(Random.Range(0, 9999)); y.hx = y.hb = y.hf = Rim; y.bx = y.bb = y.bf = Rim + .6f; y.Build(); return y;
        }
        const int Parts_ = 16, Fine = 6;
        /// <summary>One slab, roughly round but broken out of the ground: uneven corners with straight breaks between them, rough at the edge, and the ground around it in sixteen parts that show no breaks between them. The crack begins at one side and runs around both ways.</summary>
        protected override List<Cell> Split()
        {
            int n = Parts_ * Fine, m_ = 9; var ring = new Vector2[n]; var turn = new float[m_]; var far = new float[m_]; for (int i = 0; i < m_; i++) { turn[i] = (i + R(-.3f, .3f)) / m_ * Mathf.PI * 2; far[i] = Rim * (i % 2 == 0 ? R(.90f, 1.02f) : R(.74f, .88f)); }
            Vector2 Corner(int i) { int k = (i + m_) % m_; return new Vector2(Mathf.Cos(turn[k]), Mathf.Sin(turn[k])) * far[k]; }
            for (int a = 0; a < n; a++)
            {
                float w = a * Mathf.PI * 2 / n; var d = new Vector2(Mathf.Cos(w), Mathf.Sin(w)); float best = Rim * .85f;
                for (int i = 0; i < m_; i++) { var x = Corner(i); var e = Corner(i + 1) - x; float k = d.x * e.y - d.y * e.x; if (Mathf.Abs(k) < 1e-6f) continue; float r = (x.x * e.y - x.y * e.x) / k, q = (x.x * d.y - x.y * d.x) / k; if (r > 0 && q >= 0 && q <= 1) { best = r; break; } } ring[a] = d * (best + R(-.03f, .03f));
            }
            var slab = new Cell { falls = true, at = Abyss.Island, tear = Round }; for (int a = 0; a < n; a++) { slab.p.Add(ring[a]); slab.next.Add(1 + a / Fine); } var m = Vector2.zero; foreach (var q in ring) m += q; m /= n; mid = new Vector3(m.x, -.08f, m.y);
            { float w = R(0, 6.283f); spin = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)) * R(.40f, .62f); slab.spin = spin; } var l = new List<Cell> { slab }; Vector2 Out(int i) { float w = i * Mathf.PI * 2 / Parts_; var d = new Vector2(Mathf.Cos(w), Mathf.Sin(w)); return d * (bx / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y))); }
            for (int i = 0; i < Parts_; i++)
            {
                float w = (i + .5f) * Mathf.PI * 2 / Parts_; var c = new Cell { site = new Vector2(Mathf.Cos(w), Mathf.Sin(w)) * 1.5f, at = 9999, tear = Abyss.Crack + (Round - Abyss.Crack - .5f) * Mathf.Min(i, Parts_ - i) / (Parts_ / 2f) }; c.p.Add(ring[i * Fine]); c.p.Add(Out(i)); c.p.Add(Out(i + 1)); for (int k = 0; k < 3; k++) c.next.Add(-1);
                for (int k = Fine; k > 0; k--) { c.p.Add(ring[(i * Fine + k) % n]); c.next.Add(0); } c.next.RemoveAt(c.next.Count - 1); c.next.Add(0); l.Add(c);
            }
            return l;
        }
        void Build()
        {
            var cells = Split(); var mask = Mat(0, 1980); mask.SetFloat("_Colors", 0); floor = Mat(2, 1995); floor.SetFloat("_Heavy", Heavy); floor.SetFloat("_Fog", 9); var rim = Mat(1, 1990); rim.SetFloat("_Fog", 9);
            Material Rock(int kind) { var m = new Material(Shader.Find("Duell/Chasm")) { renderQueue = 1990 }; m.SetFloat("_Kind", kind); m.SetFloat("_Deep", deep); m.SetTexture("_BaseMap", Resources.Load<Texture2D>("Beton")); own.Add(m); return m; }
            wall = Rock(0); pool = Rock(1); Show("Bruchboden", Floor(cells), floor); cover = Show("Rand", Cover(cells), mask); below = new GameObject("Schacht"); below.transform.SetParent(transform, false); var edge = Edge(cells); float[] foot = new float[Around];
            foreach (var g in new[] { Show("Abbruch", Shaft(cells), rim), Show("Wand", Walls(edge, foot), wall), Show("Grund", Bottom(foot), pool) }) g.transform.SetParent(below.transform, false); Set(0);
        }
        /// <summary>How far the opening reaches in every direction.</summary>
        float[] Edge(List<Cell> cells)
        {
            var far = new float[Around]; for (int a = 0; a < Around; a++)
            {
                float w = a * Mathf.PI * 2 / Around; var d = new Vector2(Mathf.Cos(w), Mathf.Sin(w)); far[a] = .5f;
                foreach (var c in cells) if (c.falls) for (int i = 0; i < c.p.Count; i++) { var x = c.p[i]; var e = c.p[(i + 1) % c.p.Count] - x; float k = d.x * e.y - d.y * e.x; if (Mathf.Abs(k) < 1e-6f) continue; float r = (x.x * e.y - x.y * e.x) / k, q = (x.x * d.y - x.y * d.x) / k; if (q >= 0 && q <= 1) far[a] = Mathf.Max(far[a], r); }
            }
            var l = new float[Around]; for (int a = 0; a < Around; a++) { float m = 0; for (int k = -2; k <= 2; k++) m = Mathf.Max(m, far[(a + k + Around) % Around]); l[a] = m; } for (int a = 0; a < Around; a++) far[a] = (l[(a + Around - 2) % Around] + l[(a + Around - 1) % Around] + l[a] * 2 + l[(a + 1) % Around] + l[(a + 2) % Around]) / 6 + .28f; return far;
        }
        Mesh Walls(float[] edge, float[] foot)
        {
            var s = new Shape(); var turn = new float[Faces]; var high = new float[Faces]; var size = new float[Faces]; for (int i = 0; i < Faces; i++) { turn[i] = (i + R(-.13f, .13f)) / Faces; size[i] = R(.33f, .42f); high[i] = Slab + size[i] * 1.05f + R(.02f, .3f); }
            for (int y = 0; y <= Down; y++) for (int a = 0; a <= Around; a++)
            {
                float d = Mathf.Pow(y / (float)Down, 1.7f), low = Slab * .8f + d * (deep - Slab * .8f), u = a / (float)Around, w = u * Mathf.PI * 2, r = edge[a % Around]; int near = 0; float best = 9; for (int i = 0; i < Faces; i++) { float q = Mathf.Abs(Mathf.Repeat(u - turn[i] + .5f, 1) - .5f); if (q < best) { best = q; near = i; } }
                var f = new Vector2((Mathf.Repeat(u - turn[near] + .5f, 1) - .5f) * Mathf.PI * 2 * r / size[near], (high[near] - low) / size[near]);
                // folds that run down like wax; the face pushes out between them, its sockets lie deep
                float wave = w * 17 + Mathf.Sin(w * 3 + low * 1.3f) * 1.1f + Mathf.Sin(low * 2.1f + w * 5) * .5f, ridge = .5f + .5f * Mathf.Sin(wave) * (.7f + .3f * Mathf.Sin(w * 7)), skull = Mathf.Exp(-(f.x * f.x * 1.1f + Mathf.Pow(f.y + .1f, 2) * .8f) * 1.15f); float ex = Mathf.Abs(f.x) - .43f, socket = Mathf.Exp(-(ex * ex * 14 + Mathf.Pow(f.y - .14f, 2) * 26));
                r = r * (1 - .08f * d) - ridge * .075f * (1 - skull * .8f) * Mathf.Clamp01(low * 3) - skull * .18f * size[near] / .38f + socket * .10f; if (y == Down) foot[a % Around] = r; s.C = new Color(Mathf.Lerp(ridge, .72f, skull), (near + .5f) / Faces, 0, 1);
                s.Add(new Vector3(Mathf.Cos(w) * r, -low, Mathf.Sin(w) * r), Vector3.zero, new Vector4(f.x, f.y, d, u));
            }
            // where the next face begins its measure jumps: those strips get corners of their own, so nothing is smeared across them
            int row = Around + 1; for (int y = 0; y < Down; y++) for (int a = 0; a < Around; a++)
            {
                int i = y * row + a, j = i + row; int b = i + 1, c = j + 1; if (s.uv[i].x * s.uv[b].x < 0 && Mathf.Abs(s.uv[i].x - s.uv[b].x) > 1.2f) { int Copy(int from, int like) { s.C = s.c[from]; s.C.g = s.c[like].g; var v = s.uv[from]; v.x = s.uv[like].x + Mathf.Sign(s.uv[like].x) * .3f; v.y = s.uv[like].y; return s.Add(s.v[from], Vector3.zero, v); } b = Copy(b, i); c = Copy(c, j); }
                s.t.AddRange(new[] { i, j, b, b, j, c });
            }
            var m = s.Make("Schachtwand", true); return m;
        }
        Mesh Bottom(float[] foot)
        {
            var s = new Shape(); int k = s.Add(new Vector3(0, -deep + .02f, 0), Vector3.up, Vector4.zero); for (int a = 0; a < Around; a++) { float w = a * Mathf.PI * 2 / Around; s.Add(new Vector3(Mathf.Cos(w) * (foot[a] + .1f), -deep + .02f, Mathf.Sin(w) * (foot[a] + .1f)), Vector3.up, new Vector4(Mathf.Cos(w), Mathf.Sin(w), 0, 0)); } for (int a = 0; a < Around; a++) s.t.AddRange(new[] { k, k + 1 + (a + 1) % Around, k + 1 + a }); return s.Make("Grund");
        }

        // ------------------------------------------------------------------ the course of it
        void Set(float c) { clock = c; bool open = c >= Abyss.Crack; if (below.activeSelf != open) { below.SetActive(open); cover.SetActive(open); } floor.SetFloat("_Clock", c); wall.SetFloat("_Wake", Stage.Ease(Mathf.Clamp01((c - 3.6f) / 1.6f))); }
        void Heat(float v) { wall.SetFloat("_Hot", v * .5f); pool.SetFloat("_Hot", v); }
        public override void Room() { var cam = Fx.Eye ? Fx.Eye.GetComponent<Camera>() : null; if (cam) floor.SetColor("_Room", cam.backgroundColor); }
        void LateUpdate() => Room();
        /// <summary>0..1: the crack runs around the monster until it is a circle, then it gapes and the slab is loose.</summary>
        public void Crumble(float t) => Set(t < Closed ? Mathf.Lerp(0, Round, t / Closed) : Mathf.Lerp(Round, Hold, (t - Closed) / (1 - Closed))); public const float Closed = .72f;
        /// <summary>The slab drops a little, then goes down as a whole. The monster stands on it, tilts and falls exactly as it does, until both sink into the red.</summary>
        public IEnumerator Take(Stage s, FieldCard k)
        {
            const float rate = 2.7f; float world = transform.lossyScale.y, tall = (s ? s.Tall(k) * s.U : .5f) + .1f, end = Mathf.Sqrt((deep + tall / world) / 4.9f) / Heavy, wet = Mathf.Sqrt(deep / 4.9f) / Heavy; var p = transform.InverseTransformPoint(k.transform.position); var q = k.transform.rotation; var own = transform.rotation; bool splash = false, loose = false; Vector3 at = transform.position; float w = spin.magnitude; if (s) s.Sound("snap", transform.localPosition);
            for (float t = -.5f; t < end; t += Time.deltaTime * rate * (s ? s.speed : 1))
            {
                if (!k) yield break; if (this) Set(Abyss.Island + t); if (!loose && t > 0) { loose = true; Sfx.Play("fall", at); if (s && this) { s.Sound("collapse", transform.localPosition); Crumbs(s); } }
                // the same way as the slab in the shader (_Kind 2)
                float f = Mathf.Max(0, t) * Heavy, sag = Stage.Ease(Mathf.Clamp01((t + .45f) / .4f)); var turn = Quaternion.AngleAxis((sag * .045f + w * f) * Mathf.Rad2Deg, spin / w); if (this) { var x = mid + turn * (p - mid); x += new Vector3(spin.z * .16f * f, -sag * .05f - 4.9f * f * f, spin.x * .16f * f); k.transform.position = transform.TransformPoint(x); k.transform.rotation = own * turn * Quaternion.Inverse(own) * q; }
                if (!splash && t > wet) { splash = true; if (s && this) { var low = transform.position + Vector3.down * Depth; Fx.Burst(low + Vector3.up * .02f, new Color(1.6f, .12f, .06f), 40, 1.1f * s.U, .05f * s.U, .1f * s.U, .5f); Sfx.Play("wave", low); s.Go(s.Over(.5f, x => { if (this) Heat(1 - x); })); } } yield return null;
            }
            k.Gone = 1;
        }
        /// <summary>Dust and stones along the break. No ring of light: nothing about this hole is a clean circle.</summary>
        void Crumbs(Stage s) { var at = transform.localPosition; float r = Rim * transform.localScale.x; s.Puff(at + Vector3.up * .03f, new Color(.55f, .48f, .40f), 7, .2f, r * .9f, .2f, .25f, 1.2f); s.Shards("stein1", at + Vector3.up * .04f, 6, .05f, .6f); }
        /// <summary>The slab flies up again, faster and faster, slams into its place, and the crack heals.</summary>
        public IEnumerator Shut(Stage s)
        {
            float from = Mathf.Min(clock, Abyss.Island + 1.6f); s.Sound("collapse", transform.localPosition); yield return s.Over(.5f, t => { if (this) Set(Mathf.Lerp(from, Hold, t)); }); if (!this) yield break;
            s.Sound("slam", transform.localPosition); Crumbs(s); below.SetActive(false); yield return s.Over(.5f, t => { if (this) floor.SetFloat("_Fade", 1 - Stage.Ease(t)); }); if (this) Destroy(gameObject);
        }
    }
}
