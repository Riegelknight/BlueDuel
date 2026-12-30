using System;
using System.Collections;
using System.Collections.Generic;
using Duell.Rules;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Lava Golem, as in the series: the card stays on the field, and whoever controls it sits in an iron cage. The golem itself towers behind that player, huge and half transparent, its hands left and right of the cage, and holds it by the chain that hangs out of its mouth. Both go wherever the player goes.
    /// Only one cage for each player; a second Lava Golem stands on the field like every other monster.
    /// </summary>
    public class Jail
    {
        public const int Golem = 102380; const float Wide = .74f, High = 2.62f, Tall = 5.8f, Behind = 3.4f, Foot = .43f, Back = Behind + .6f;
        static Mesh cageMesh, linkMesh; static readonly Color Hot = new Color(1.6f, .5f, .12f);
        readonly MonoBehaviour host; readonly FieldView field; readonly int player; Transform root, cage; Material iron; Sheet pit, glow; Monster giant; Transform mouth; readonly List<Transform> links = new List<Transform>(); int uid = -1; Vector3 at; bool walks, held; float next, heat;

        /// <summary>Wider for somebody larger than a person.</summary>
        readonly float size;
        public Jail(MonoBehaviour host, FieldView field, int player, float size = 1) { this.size = size; this.host = host; this.field = field; this.player = player; }
        /// <summary>The giant fights for its card.</summary>
        public Monster Of(int card) => card == uid && giant && giant.Dissolve < .5f ? giant : null; public bool Closed => root;

        /// <param name="card">the card that keeps this player in the cage, -1 = nobody does</param>
        public void Tick(int card, Vector3 head)
        {
            if (card != uid) { if (root) Open(); uid = card; if (card >= 0) Close(head); }
            if (!root) return; float dt = Time.deltaTime; var rides = field.Saddle(player); var to = rides?.position ?? Ground(head); float off = Vector3.Distance(at, to); if (off > .08f) walks = true; else if (off < .015f) walks = false; if (walks) at = Vector3.Lerp(at, to, 1 - Mathf.Exp(-dt * 7)); if (rides != null) at = to;      // on a motorbike both belong to that and not to the head. On foot: leaning over does not move it, with every step it comes along
            root.SetPositionAndRotation(at, field.Half(player).rotation * Quaternion.Euler(0, player == 0 ? 0 : 180, 0)); heat = Mathf.MoveTowards(heat, 0, dt * .35f); Hang(); var c = Hot; c.a = heat; iron.SetColor("_Glow", c);
            if ((next -= dt) < 0) { next = .16f; float a = UnityEngine.Random.value * 6.28f; if (giant) Fx.Burst(root.TransformPoint(Edge(a)), Hot, 2, .15f, .03f, .06f, 1.6f); }
        }
        /// <summary>Around the golem, where it stands in the ground.</summary>
        static Vector3 Edge(float a) => new Vector3(Mathf.Sin(a) * Tall * Foot, .04f, Mathf.Cos(a) * Tall * Foot - Back);
        /// <summary>The chain from the cage to the mouth of the golem, which breathes and sways.</summary>
        void Hang()
        {
            if (links.Count == 0 || !cage) return; var a0 = new Vector3(0, High + .05f, 0); var way = cage.InverseTransformPoint(mouth ? mouth.position : root.TransformPoint(new Vector3(0, Tall * .7f, -Behind * .6f))) - a0; for (int i = 0; i < links.Count; i++) if (links[i]) { links[i].localPosition = a0 + way * (i + .5f) / links.Count; links[i].localRotation = Quaternion.FromToRotation(Vector3.up, way) * Quaternion.Euler(0, i % 2 * 90, 0); }
        }
        Vector3 Ground(Vector3 head) => new Vector3(head.x, field.Base(player), head.z);

        void Close(Vector3 head)
        {
            at = Ground(head); root = new GameObject("Kaefig").transform; root.localScale = Vector3.one * Mathf.Lerp(1, size, .4f); iron = new Material(Shader.Find("Duell/Solid")); iron.SetColor("_BaseColor", Look.Hex("#4A4650")); iron.SetFloat("_Grain", 7); iron.SetColor("_Edge", Hot); heat = 1;
            cage = Part("Gitter", root, cageMesh ? cageMesh : cageMesh = Cage()); Tick(uid, head); host.StartCoroutine(DuelView.Safe(Coming(root)));
        }
        Transform Part(string name, Transform parent, Mesh m) { var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.GetComponent<MeshFilter>().sharedMesh = m; var r = g.GetComponent<Renderer>(); r.sharedMaterial = iron; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g.transform; }
        /// <summary>The golem may be gone again before all this is through: then nothing more of it comes.</summary>
        IEnumerator Coming(Transform mine)
        {
            bool Here() => mine && mine == root; var bars = cage; bars.localPosition = Vector3.up * 6; var hole = pit = new Sheet(Sheet.Pit, Parts.Disc, mine, new Vector3(0, .012f, -Back), new Vector3(Tall * Foot, 1, Tall * Foot), Stage.Hex("ff7a22", 1.5f), Stage.Hex("a83a10"), new Vector4(7, 0, 0, 0), 0).Order(2); Sfx.Play("rock", at); yield return Fx.Over(.5f, t => { if (Here()) hole.Age = t; }); if (!Here()) yield break;
            // the golem comes out of the ground behind the player
            GameObject p = null; AnimationClip[] a = null; if (Library.ModelIds.Contains(Golem)) yield return Library.LoadModel(Golem, (x, y) => { p = x; a = y; }); if (!Here()) { if (p) Library.Release(Golem); yield break; }
            // (its hands swing across the front: held apart they stay left and right of the cage)
            if (p) { held = true; giant = Monster.Create(p, a, mine, Library.Meters(Golem), Tall, Golem, true); giant.transform.localPosition = new Vector3(0, 0, -Behind); giant.Ghost(.52f); giant.Cut(.47f, .345f); mouth = giant.Without("kago"); giant.Apart("la_jnt1", "ra_jnt1", 42); Sfx.Play("roar", at); Sfx.Play("fire", at); giant.StartCoroutine(DuelView.Safe(giant.Rise(Hot, 1.7f))); for (int i = 0; i < 6 && Here(); i++) { Fx.Burst(mine.TransformPoint(new Vector3(UnityEngine.Random.Range(-1f, 1f), .1f, -Behind)), Hot, 14, 1.6f, .05f, .3f, 1f); yield return new WaitForSeconds(.16f); } if (!Here()) yield break; }
            // and lets the cage come down
            Sfx.Play("chain", at); yield return Fx.Over(.42f, t => { if (bars) bars.localPosition = Vector3.up * 6 * (1 - t * t); }); if (!Here()) yield break; heat = 1; Sfx.Play("boom", at); for (int i = 0; i < 10; i++) { float w = i * .628f; Fx.Burst(mine.TransformPoint(new Vector3(Mathf.Sin(w) * Wide, .05f, Mathf.Cos(w) * Wide)), Hot, 7, .7f, .03f, .05f, .4f); }
            Fx.Ring(at + Vector3.up * .03f, 2.6f, Hot, .7f); yield return Fx.Over(.5f, t => { if (bars) bars.localRotation = Quaternion.Euler(Mathf.Sin(t * 22) * (1 - t) * 1.6f, 0, Mathf.Cos(t * 18) * (1 - t) * 1.2f); }); if (!Here()) yield break;
            // the chain, up to the mouth of the golem
            float far = Vector3.Distance(new Vector3(0, High, 0), mouth ? mine.InverseTransformPoint(mouth.position) : new Vector3(0, Tall * .7f, -Behind * .6f)); for (int i = 0, n = Mathf.Clamp(Mathf.RoundToInt(far / .115f), 2, 50); i < n; i++) links.Add(Part("Glied", bars, linkMesh ? linkMesh : linkMesh = Link())); Hang();
        }
        /// <summary>The damage of the standby phase hits whoever sits in the cage: lava pours out of the mouth onto it and runs down the bars.</summary>
        public IEnumerator Drip()
        {
            Sfx.Play("roar", at); if (root) { Vector3 to = root.TransformPoint(Vector3.up * High), way = (mouth ? mouth.position : root.TransformPoint(new Vector3(0, Tall * .7f, -Behind * .6f))) - to; for (int i = 0; i <= 14 && root; i++) { float k = i / 14f; Fx.Burst(to + way * (1 - k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .35f, Hot, 9, .25f, .06f, .07f, -.6f); yield return new WaitForSeconds(.03f); } }
            Sfx.Play("fire", at); heat = 1; for (int i = 0; i < 16 && root; i++) { float w = UnityEngine.Random.value * 6.28f; var top = new Vector3(Mathf.Sin(w) * Wide, 2.1f, Mathf.Cos(w) * Wide); for (int k = 0; k < 4; k++) Fx.Burst(root.TransformPoint(top + Vector3.down * k * .5f), Hot, 3, .12f, .04f, .03f, -2f); yield return new WaitForSeconds(.05f); }
        }
        /// <summary>The cage bursts open, the golem sinks back.</summary>
        void Open() { var (r, m, g, q, h) = (root, iron, giant, pit, held); root = null; giant = null; mouth = null; links.Clear(); pit = null; held = false; if (r) host.StartCoroutine(Going(r, m, g, q, h)); }
        static IEnumerator Going(Transform r, Material m, Monster g, Sheet q, bool h)
        {
            Sfx.Play("glass", r.position); Sfx.Play("fire", r.position); yield return Fx.Over(.9f, t => { if (!r) return; if (m) m.SetFloat("_Dissolve", t); if (g) g.Dissolve = Mathf.Max(g.Dissolve, t); if (q != null) q.Age = Mathf.Min(q.Age, 1 - t); }); if (r) UnityEngine.Object.Destroy(r.gameObject); if (m) UnityEngine.Object.Destroy(m); q?.Kill(); if (h) Library.Release(Golem);
        }
        public void Dispose() { if (root) UnityEngine.Object.Destroy(root.gameObject); if (iron) UnityEngine.Object.Destroy(iron); pit?.Kill(); if (held) Library.Release(Golem); held = false; root = null; mouth = null; links.Clear(); uid = -1; }

        // ------------------------------------------------------------------ iron: round bars along a way
        class Iron
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<int> f = new List<int>(); const int Sides = 6;
            public void Bar(float r, bool round, params Vector3[] way)
            {
                int first = v.Count, k = way.Length; for (int i = 0; i < k; i++)
                {
                    var dir = ((round || i < k - 1 ? way[(i + 1) % k] : way[i]) - (round || i > 0 ? way[(i + k - 1) % k] : way[i])).normalized; var a = Vector3.Cross(dir, Mathf.Abs(dir.y) > .95f ? Vector3.forward : Vector3.up).normalized; var b = Vector3.Cross(dir, a);
                    for (int s = 0; s < Sides; s++) { float w = s * Mathf.PI * 2 / Sides; var o = a * Mathf.Cos(w) + b * Mathf.Sin(w); v.Add(way[i] + o * r); n.Add(o); }
                }
                for (int i = 0; i < (round ? k : k - 1); i++) for (int s = 0; s < Sides; s++) { int p = first + i * Sides + s, q = first + i * Sides + (s + 1) % Sides, p2 = first + (i + 1) % k * Sides + s, q2 = first + (i + 1) % k * Sides + (s + 1) % Sides; f.AddRange(new[] { p, p2, q, q, p2, q2 }); }
            }
            /// <summary>A round plate of solid iron.</summary>
            public void Plate(float r, float low, float high, int k)
            {
                int c = v.Count; v.Add(new Vector3(0, high, 0)); n.Add(Vector3.up); for (int i = 0; i < k; i++) { v.Add(Rim(i * 360f / k, high, r)); n.Add(Vector3.up); } for (int i = 0; i < k; i++) f.AddRange(new[] { c, c + 1 + i, c + 1 + (i + 1) % k });
                int s = v.Count; for (int i = 0; i < k; i++) { var o = Rim(i * 360f / k, 0, 1); v.Add(Rim(i * 360f / k, high, r)); n.Add(o); v.Add(Rim(i * 360f / k, low, r)); n.Add(o); } for (int i = 0; i < k; i++) { int p = s + i * 2, q = s + (i + 1) % k * 2; f.AddRange(new[] { q, p, p + 1, q, p + 1, q + 1 }); }
            }
            public Mesh Make(string name) { var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, new List<Vector2>(new Vector2[v.Count])); m.SetTriangles(f, 0); m.RecalculateBounds(); return m; }
        }
        static Vector3 Rim(float deg, float y, float r = Wide) => new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad) * r, y, Mathf.Cos(deg * Mathf.Deg2Rad) * r);
        static Vector3[] Way(int n, Func<int, Vector3> f) { var l = new Vector3[n]; for (int i = 0; i < n; i++) l[i] = f(i); return l; }
        /// <summary>Nine bars, 36 degrees apart; the tenth, straight ahead, is missing, so that one can look out. The hoops go all around. The floor is a solid plate.</summary>
        static Mesh Cage()
        {
            var m = new Iron(); for (float a = 36; a < 330; a += 36) m.Bar(.017f, false, Way(9, i => i < 2 ? Rim(a, i == 0 ? .02f : 2.02f) : Rim(a, 2.02f + (High - 2.02f) * Mathf.Sin((i - 1) / 7f * Mathf.PI / 2), Mathf.Lerp(.05f, Wide, Mathf.Cos((i - 1) / 7f * Mathf.PI / 2)))));
            m.Bar(.03f, true, Way(28, i => Rim(i * 360f / 28, .03f))); m.Bar(.022f, true, Way(28, i => Rim(i * 360f / 28, 2.02f, Wide + .012f))); m.Bar(.02f, true, Way(28, i => Rim(i * 360f / 28, .98f, Wide + .01f))); m.Plate(Wide, .004f, .022f, 40); m.Bar(.007f, true, Way(28, i => Rim(i * 360f / 28, .024f, Wide * .5f))); for (int s = 0; s < 8; s++) m.Bar(.007f, false, Rim(s * 45 + 22.5f, .024f, Wide * .5f), Rim(s * 45 + 22.5f, .024f, Wide * .97f)); m.Bar(.02f, true, Way(10, i => new Vector3(Mathf.Sin(i * .628f) * .07f, High + .04f + Mathf.Cos(i * .628f) * .07f, 0))); return m.Make("Kaefig");
        }
        static Mesh Link() { var m = new Iron(); m.Bar(.011f, true, Way(10, i => new Vector3(Mathf.Sin(i * .628f) * .036f, Mathf.Cos(i * .628f) * .068f, 0))); return m.Make("Kettenglied"); }
    }

    /// <summary>What Relinquished and its kind have swallowed: the monster shows in front of their body, small and pale, as long as it lies equipped behind them.</summary>
    public class Swallowed
    {
        readonly MonoBehaviour host; readonly FieldView field; readonly Dictionary<int, Monster> shown = new Dictionary<int, Monster>(); readonly HashSet<int> loads = new HashSet<int>(); static readonly HashSet<string> Eaters = new HashSet<string> { "Relinquished", "Thousand-Eyes Restrict", "Destiny HERO - Plasma" }; float next;
        public Swallowed(MonoBehaviour host, FieldView field) { this.host = host; this.field = field; }
        FieldCard Eater(int uid) { var c = field.Of(uid); if (!c || !c.rec.faceUp || c.rec.loc != Loc.Sp || c.rec.equip < 0 || c.Def?.IsMonster != true) return null; var e = field.Of(c.rec.equip); return e && e.Def != null && e.monster && Eaters.Contains(e.Def.name) ? e : null; }
        public void Tick()
        {
            if (shown.Count > 0) foreach (var k in new List<int>(shown.Keys)) { var m = shown[k]; var e = Eater(k); if (!e || !m) { shown.Remove(k); if (m) host.StartCoroutine(Away(m)); continue; } var b = e.monster.transform; m.transform.SetPositionAndRotation(b.position + b.forward * e.monster.Height * .24f + Vector3.up * (e.monster.Height * .42f + Mathf.Sin(Time.time * 1.3f) * .01f), b.rotation); }
            if ((next -= Time.deltaTime) > 0) return; next = .5f; foreach (var c in field.cards.Values) if (c && !shown.ContainsKey(c.rec.uid) && !loads.Contains(c.rec.uid) && Library.ModelIds.Contains(Library.Body(c.rec.id)) && Eater(c.rec.uid)) host.StartCoroutine(Come(c.rec.uid, Library.Body(c.rec.id)));
        }
        IEnumerator Come(int uid, int id)
        {
            loads.Add(uid); GameObject p = null; AnimationClip[] a = null; yield return Library.LoadModel(id, (x, y) => { p = x; a = y; }); loads.Remove(uid); if (!p) yield break; if (!Eater(uid) || shown.ContainsKey(uid)) { Library.Release(id); yield break; }
            var m = Monster.Create(p, a, field.root, Library.Meters(id), field.unit * .36f, id); m.gameObject.AddComponent<Returns>().id = id; m.Ghost(.7f, .1f); shown[uid] = m; yield return Fx.Over(.8f, t => { if (m) m.Dissolve = 1 - t; });
        }
        static IEnumerator Away(Monster m) { yield return Fx.Over(.5f, t => { if (m) m.Dissolve = t; }); if (m) UnityEngine.Object.Destroy(m.gameObject); }
        class Returns : MonoBehaviour { public int id; void OnDestroy() => Library.Release(id); }
    }
}
