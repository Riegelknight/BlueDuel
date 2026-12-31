using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using UnityEngine;

namespace Duell
{
    /// <summary>A card that was activated: who, which, on what.</summary>
    public class Cast { public int uid, player, effect = -1; public CardDef def; public readonly List<int> targets = new List<int>(); public Vector3 from; public bool negated; }

    /// <summary>
    /// How one card looks when it does something. Everything is optional; what is missing falls back to the usual picture.
    /// play: while the card is shown. open: when the effect happens. leave / arrive / draw: how cards go and come through this effect. put: a card from the deck goes out of the game through it; with dig also every card turned over from the deck. hold: what stays as long as the card lies there (fresh = the game was just restored).
    /// </summary>
    public class Show
    {
        public Func<Stage, IEnumerator> play, open, close; public Func<Stage, FieldCard, IEnumerator> leave, arrive; public Func<Stage, bool, IEnumerator> hold; public Func<Stage, int, IEnumerator> put; /// <summary>With helper: who fetches the card out of the deck of this player, in place of the usual likeness.</summary>
        public Func<Stage, int, IEnumerator> pull;
        /// <summary>For what stays: pay = its player pays life points for it, sign = something the rules tell only this card, bring = the next monster comes through it (Stage.waits).</summary>
        public Func<Stage, IEnumerator> pay; public Func<Stage, int, string, IEnumerator> sign; public Func<Stage, FieldCard, IEnumerator> bring;
        /// <summary>Cards thrown away from the hands fly to the place of this effect (Stage.spot) in place of the graveyard, eat is called for each of them.</summary>
        public Action<Stage> eat;
        /// <summary>quick: the arrival runs on by itself. rift: destroyed monsters are pulled into rifts over the graveyards. guards: this turn blows glance off the player. helper: a small likeness of the monster fetches the card from the deck at the disk.</summary>
        /// <summary>With helper: whose likeness it is, 0 = the one of the card itself.</summary>
        public int figure;
        /// <summary>How large the picture is played, around its card: the monsters are the main thing, what a card brings stays smaller than they are (Shows.Sizes). own: the monster comes out of a prop of the picture, so it plays on the same stage.</summary>
        public float size = 1; public bool own;
        /// <summary>What stays belongs to the monster this card hangs on (Stage.Linked) and goes with it, even if the card itself stays.</summary>
        public bool bound;
        public bool draw, keep, dig, quick, rift, guards, fetch, helper; /// <summary>It stands before the other player and goes along with their half of the field (Ride).</summary>
        public bool there;
        public float gap = .16f; public string note = "";
    }

    /// <summary>
    /// The place where one effect plays: props, large lights, ways in and out for cards. Its root lies on the arena and is scaled so that
    /// 1 = half the way between the players; monsters stand at z = ±.36, laid cards at z = ±.86, player 0 on the negative side.
    /// </summary>
    public class Stage : MonoBehaviour
    {
        public DuelView view; public FieldView field; public Cast cast; public Show act; public float speed = 1; public bool closing, holds, opened, waits, whole;
        /// <summary>Free places for an effect to remember its things between open, leave and close.</summary>
        public Vector3 spot; public Part a, b, c; public Sheet x, y, z; public float power; public object own; public Transform group; /// <summary>The small likeness that fetches a card from the deck.</summary>
        public Monster little; /// <summary>Puts what stands on a moving thing, the likeness on the duel disk, in its place again in every picture, whether it does something right now or not.</summary>
        public Action keep; public bool sized, low, leaving; public int pulls; void LateUpdate() => keep?.Invoke();
        /// <summary>An attack may show a weapon or fist that hangs in the air by itself. Not with a real model, which strikes itself, and never before the face of a player.</summary>
        public bool loose = true;
        readonly List<Part> parts = new List<Part>(); readonly List<Sheet> sheets = new List<Sheet>(); readonly List<CardObj> cards = new List<CardObj>(); readonly List<Material> mats = new List<Material>(); float dim, dimWant; bool dims;

        public static Stage Make(DuelView view, FieldView field, Cast cast, Show act, float speed, float size = 1)
        {
            var s = new GameObject("Buehne " + (cast.def?.name ?? "")).AddComponent<Stage>(); s.side = act != null && act.there ? 1 - cast.player : cast.player; var half = field.Half(s.side); s.transform.SetParent(half, false); s.size = size; s.transform.localScale = Vector3.one * (field.unit * size);
            if (size != 1 && !(field.Split && s.side != cast.player)) { var card = field.Of(cast.uid); var hub = card && card.rec.OnField ? half.InverseTransformPoint(card.Ground) : new Vector3(0, 0, .86f * Side(cast.player) * field.unit); hub.y = 0; s.transform.localPosition = hub * (1 - size); }
            s.view = view; s.field = field; s.cast = cast; s.act = act; s.speed = speed; s.spot = new Vector3(0, .35f, 0); Shader.SetGlobalFloat("_DuellGround", field.Split ? field.Base(s.side) : field.root.position.y); return s;
        }

        // ------------------------------------------------------------------ places
        public float U => field.unit * size; public float Ground => transform.position.y; float size = 1; Stage full;
        /// <summary>The same place in full size, for what happens to monsters: how they come and how they go is measured by them and not by the picture of the card.</summary>
        public Stage Full
        {
            get { if (size == 1) return this; if (!full) { full = Make(view, field, cast, new Show(), speed); full.whole = whole; full.holds = holds; full.loose = loose; } full.speed = speed; full.late = late; full.spot = full.L(W(spot)); return full; }
        }
        int side; /// <summary>A place on the common field. When each player has an own half (Ride) the one it lies on is somewhere else, and that is where it is meant.</summary>
        public Vector3 At(Vector3 v) { if (!field.Split || Mathf.Abs(v.z) < .01f) return v; int p = v.z < 0 ? 0 : 1; return p == (side == 1 ? 1 : 0) ? v : L(field.Half(p).TransformPoint(v * field.unit)); }
        public Vector3 W(Vector3 local) => transform.TransformPoint(local); public Vector3 L(Vector3 world) => transform.InverseTransformPoint(world);
        public int Foe => 1 - cast.player; public static float Side(int p) => p == 0 ? -1 : 1; public float Mine => Side(cast.player); public float Theirs => -Mine;
        public FieldCard Card => field.Of(cast.uid);
        public IEnumerable<FieldCard> Targets => cast.targets.Select(field.Of).Where(c => c);
        public FieldCard Target => Targets.FirstOrDefault();
        /// <summary>The monster this card hangs on (equipped, brought back), as the rules say.</summary>
        public FieldCard Linked { get { var k = Card; return k && k.rec.equip >= 0 ? field.Of(k.rec.equip) : null; } }
        /// <summary>On whose half a card stands: -1 = near player 0, 1 = near player 1.</summary>
        public static float Side2(FieldCard c) => c ? Side(c.rec.ctrl) : 0;
        public Vector3 Foot(FieldCard c) => c ? L(c.transform.position) : At(new Vector3(0, 0, .36f * Theirs));
        public Vector3 Chest(FieldCard c) => c ? L(c.Aim) : At(new Vector3(0, .3f, .36f * Theirs));
        public Vector3 Home => Card ? Foot(Card) : At(new Vector3(0, 0, .86f * Mine));
        public float Tall(FieldCard c) => c && c.monster ? c.monster.Height / U : .3f; public float Wide(FieldCard c) => c ? Mathf.Clamp(c.Radius / U * 1.3f, .2f, .6f) : .25f;
        public Vector3 Person(int p) => L(field.PlayerPoint(p));
        public Vector3 Row(int p, bool monsters) => At(new Vector3(0, 0, Side(p) * (monsters ? .36f : .86f)));
        public IEnumerable<FieldCard> On(int p, bool? monsters = null) => field.cards.Values.Where(c => c && !c.dying && c.rec.ctrl == p && (monsters == null || c.IsMonster == monsters));
        public IEnumerable<FieldCard> Everyone => field.cards.Values.Where(c => c && !c.dying);
        public Quaternion Facing(int p) => Quaternion.Euler(0, p == 0 ? 180 : 0, 0);      // front of a prop (-z) towards the other player's side
        public Quaternion ToEye(Vector3 at) { var d = Fx.Eye ? W(at) - Fx.Eye.position : Vector3.forward; d.y = 0; return Quaternion.Inverse(transform.rotation) * Quaternion.LookRotation(d.sqrMagnitude < 1e-4f ? Vector3.forward : d); }

        // ------------------------------------------------------------------ time
        public IEnumerator Over(float time, Action<float> step) { for (float t = 0; t < 1; t += Time.deltaTime * speed / Mathf.Max(.01f, time)) { step(t); yield return null; } step(1); }
        public object Wait(float time) => new WaitForSeconds(time / speed);
        public void Go(IEnumerator e) { if (this && isActiveAndEnabled) StartCoroutine(e); }
        public void After(float time, Action a) => Go(Later(time, a)); IEnumerator Later(float t, Action a) { yield return Wait(t); a(); }
        /// <summary>Side by side; goes on when the last one is through.</summary>
        public IEnumerator All(params IEnumerator[] l) { int n = l.Length; foreach (var e in l) StartCoroutine(Count(e, () => n--)); while (n > 0) yield return null; }
        IEnumerator Count(IEnumerator e, Action done) { yield return e; done(); }
        /// <summary>Every frame until the curtain falls.</summary>
        public void Always(Action<float> f) => Go(Loop(f)); IEnumerator Loop(Action<float> f) { while (!closing) { f(Time.deltaTime * speed); yield return null; } }
        public static float Ease(float t) => t * t * (3 - 2 * t); public static float Back(float t) { t -= 1; return 1 + t * t * (2.7f * t + 1.7f); }
        public static float Rnd(float a, float b) => UnityEngine.Random.Range(a, b);
        public static Color Hex(string s, float k = 1) { var c = Look.Hex("#" + s); return new Color(c.r * k, c.g * k, c.b * k, c.a); }

        // ------------------------------------------------------------------ things
        /// <summary>Everything comes out of the place in the arena where the card was laid: what begins somewhere else is reached by an arc of light from there.</summary>
        void Origin(Vector3 at) { if (origin || !opened || holds || !Card) return; origin = true; var from = Home + Vector3.up * .3f; if (new Vector2(at.x - from.x, at.z - from.z).magnitude < .35f) return; var c = cast.def.IsTrap ? Hex("ff8ac8", 1.4f) : cast.def.IsSpell ? Hex("8affe0", 1.4f) : CardFace.AttrColor(cast.def.attr) * 1.4f; Go(Arc(from, at + Vector3.up * .1f, c)); }
        bool origin; IEnumerator Arc(Vector3 p, Vector3 q, Color c) { Ring(new Vector3(p.x, .02f, p.z), .4f, c, .4f); yield return Over(.28f, t => { var a = Vector3.Lerp(p, q, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * .3f; Sparks(a, c, 2, .08f, .05f, .01f, 0); }); Sparks(q, c, 16, .6f); }
        public Part Part(string name, Vector3 at, float size, float yaw = 0, Color? tint = null, Transform parent = null) { var p = new Part(name, parent ? parent : transform, at, size, Quaternion.Euler(0, yaw, 0), tint); if (!parent) Origin(at); parts.Add(p); return p; }
        public Part Part(string name, Vector3 at, float size, Quaternion turn, Color? tint = null, Transform parent = null) { var p = new Part(name, parent ? parent : transform, at, size, turn, tint); if (!parent) Origin(at); parts.Add(p); return p; }
        public Sheet Add(Sheet s) { sheets.Add(s); return s; }
        public Sheet Flat(int form, Vector3 at, float radius, Color c, Color c2, Vector4? p = null, float open = 0) => Add(new Sheet(form, Parts.Disc, transform, at + Vector3.up * .006f, Vector3.one * radius, c, c2, p, open));
        /// <summary>A round effect that stands upright; n = where it looks.</summary>
        public Sheet Round(int form, Vector3 at, float radius, Vector3 n, Color c, Color c2, Vector4? p = null, float open = 0) => Add(new Sheet(form, Parts.Disc, transform, at, Vector3.one * radius, c, c2, p, open).Turn(Quaternion.FromToRotation(Vector3.up, n)));
        public Sheet Tornado(Vector3 at, float height, float width, Color c, Color c2, float spin = 1, float thick = .5f) => Add(new Sheet(Sheet.Tornado, Parts.Funnel, transform, at, new Vector3(width, height, width), c, c2, new Vector4(spin, thick, 0, 0), 0));
        /// <summary>A tube around the player's own head, over everything else.</summary>
        public Sheet Wall(int form, Color c, Color c2) => Add(new Sheet(form, Parts.Tube, transform, Vector3.zero, Vector3.one * .01f, c, c2, null, 0)).Over();
        public Sheet Pillar(Vector3 at, float radius, float height, Color c, float fade = 1.5f) => Add(new Sheet(Sheet.Pillar, Parts.Tube, transform, at, new Vector3(radius, height, radius), c, c, new Vector4(fade, 0, 0, 0), 0));
        public Sheet Dome(Vector3 at, float radius, Color c, Color c2) => Add(new Sheet(Sheet.Dome, Parts.Ball, transform, at, Vector3.one * radius, c, c2, new Vector4(0, 1, 0, 0), 0));
        public Sheet Stand(int form, Vector3 at, float w, float h, Color c, Color c2, Vector4? p = null, float open = 0) => Add(new Sheet(form, Parts.Upright, transform, at, new Vector3(w, h, 1), c, c2, p, open).Turn(ToEye(at)));
        public CardObj Mini(int id, Vector3 at, float width, Quaternion? turn = null) { var k = new CardObj(transform, width * (width * U > .16f ? Fit(at) : 1), id); k.root.localPosition = at; k.root.localRotation = turn ?? ToEye(at); cards.Add(k); return k; }
        /// <summary>A small likeness of a monster, for fusions: first its card, then the model or the hologram as soon as it is loaded.</summary>
        public Transform Figure(int id, Vector3 at, float scale, Action<Monster> ready = null) { var g = Group("Figur", at); g.localScale = Vector3.one * scale; var c = new CardObj(g, .32f, id); if (ready != null) c.Dissolve = 1; c.root.localPosition = Vector3.up * .26f; c.root.localRotation = Quaternion.Euler(0, 180, 0); cards.Add(c); view.StartCoroutine(DuelView.Safe(Likeness(id, g, c, ready))); return g; }
        /// <summary>Loads a model in advance, while the player still chooses. Nothing is to be seen of it.</summary>
        public void Warm(int id) => view.StartCoroutine(DuelView.Safe(Library.LoadModel(id, (p, _) => { if (!p) return; if (this) models.Add(id); else Library.Release(id); })));
        IEnumerator Likeness(int id, Transform g, CardObj c, Action<Monster> ready)
        {
            GameObject p = null; AnimationClip[] a = null; yield return Library.LoadModel(id, (x, y) => { p = x; a = y; }); var d = Library.Get(id); Monster m;
            if (p) { if (!this || !g) { Library.Release(id); yield break; } models.Add(id); m = Monster.Create(p, a, g, Library.Meters(id), 1, id); }
            else { Texture art = null, mask = null; yield return Hologram.Load(id, (x, y) => { art = x; mask = y; }); if (!art) yield break; if (!this || !g) { Destroy(art); Destroy(mask); yield break; } m = Monster.Project(art, mask, g, id, 1, CardFace.AttrColor(d?.attr)); }
            if (ready != null) { m.Dissolve = 0; ready(m); yield break; }
            for (float t = 0; t < 1; t += Time.deltaTime / .2f) { if (!this || !m) yield break; m.Dissolve = 1 - t; c.Dissolve = t; yield return null; } if (this && m) { m.Dissolve = 0; c.Dissolve = 1; }
        }
        readonly List<int> models = new List<int>();
        public Transform Group(string name, Vector3 at) { var g = new GameObject(name).transform; g.SetParent(transform, false); g.localPosition = at; return g; }
        /// <summary>A group that walks with a monster.</summary>
        public Transform Follow(FieldCard c) { var g = Group("bei " + c.name, Foot(c)); Always(dt => { if (c && !c.dying && g) g.localPosition = Vector3.Lerp(g.localPosition, Foot(c), 1 - Mathf.Exp(-dt * 10)); }); return g; }

        static ParticleSystem smoke; static readonly Dictionary<int, float> none = new Dictionary<int, float>();
        /// <summary>The field grows with the distance between the players, their hands and duel disks do not. Everything that plays there is therefore made smaller by this: never larger than on a field of unit 1.</summary>
        public float Worn => Mathf.Min(1, 1 / U);
        /// <summary>A card that leaves a hand or a disk for the field grows to the size it has there: t = 0 at the player, 1 on the field.</summary>
        public void Grow(CardObj k, float width, float t) { if (k.root) k.root.localScale = Vector3.one * width * Mathf.Lerp(Worn, 1, t); }
        /// <summary>Worn for a place at a hand or a duel disk, 1 everywhere else.</summary>
        public float Fit(Vector3 at)
        {
            if (Worn >= 1 || !view) return 1; var w = W(at); for (int p = 0; p < 2; p++) { bool Near(Vector3 q) => (w - q).sqrMagnitude < .45f * .45f; if (Near(view.HandPoint(p)) || Near(view.PilePoint(p, Zone.Deck)) || Near(view.PilePoint(p, Zone.Grave))) return Worn; } return 1;
        }
        public void Sparks(Vector3 at, Color c, int n, float speed1 = .6f, float size = .04f, float spread = .05f, float lift = .4f) { float u = U * Fit(at); Fx.Burst(W(at), c, n, speed1 * u, size * u, spread * u, lift); }
        public void Puff(Vector3 at, Color c, int n, float size = .22f, float spread = .12f, float rise = .15f, float out1 = .25f, float life = 1.3f) { float u = U * Fit(at); Smoke(W(at), c, n, size * u, spread * u, rise * u, out1 * u, life); }
        /// <param name="on">goes along with this; without it the clouds stay where they are in the world</param>
        public static ParticleSystem Puffs(string name, int max, Transform on = null)
        {
            var g = new GameObject(name); g.SetActive(false); if (on) g.transform.SetParent(on, false); var smoke = g.AddComponent<ParticleSystem>(); var m = smoke.main; m.simulationSpace = on ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World; m.maxParticles = max; m.loop = true; m.playOnAwake = true; var e = smoke.emission; e.enabled = false; var s = smoke.shape; s.enabled = false;
            var z = smoke.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .45f, 1, 1.25f)); var k = smoke.colorOverLifetime; k.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .14f), new GradientAlphaKey(.7f, .5f), new GradientAlphaKey(0, 1) }); k.color = gr; var d = smoke.limitVelocityOverLifetime; d.enabled = true; d.dampen = .08f; d.limit = .2f;
            var r = g.GetComponent<ParticleSystemRenderer>(); Sheet.Noise(); var mat = new Material(Shader.Find("Duell/Show")); mat.SetFloat("_Form", Sheet.Smoke); mat.SetColor("_BaseColor", Color.white); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.maxParticleSize = 2; g.SetActive(true); smoke.Play(); return smoke;
        }
        public static void Smoke(Vector3 at, Color c, int n, float size, float spread, float rise, float out1, float life)
        {
            if (!smoke) smoke = Puffs("Rauch", 260);
            for (int i = 0; i < n; i++) { var d = UnityEngine.Random.insideUnitSphere; d.y = Mathf.Abs(d.y) * .4f; smoke.Emit(new ParticleSystem.EmitParams { position = at + UnityEngine.Random.insideUnitSphere * spread, velocity = d * out1 + Vector3.up * rise * Rnd(.5f, 1.3f), startColor = c * Rnd(.8f, 1.15f), startSize = size * Rnd(.7f, 1.3f), startLifetime = life * Rnd(.7f, 1.25f), rotation = Rnd(0, 360) }, 1); }
        }
        public void Ring(Vector3 at, float size, Color c, float time = .6f, Vector3? n = null) => Fx.Ring(W(at), size * 2 * U * Fit(at), c, time / speed, n.HasValue ? transform.TransformDirection(n.Value) : (Vector3?)null);
        public void Beam(Vector3 p, Vector3 q, float width, Color c, float time = .5f) => Fx.Beam(W(p), W(q), width * U, c, time / speed);
        public void Say(Vector3 at, string s, Color c, float h = .13f, float time = 1.4f) => Fx.Say(W(at), s, c, h * U, time);
        public void Sound(string name, Vector3? at = null) => Sfx.Play(name, W(at ?? spot));
        LineRenderer Line(float width, Color c, int n) { var g = new GameObject("Linie"); g.transform.SetParent(transform, false); var l = g.AddComponent<LineRenderer>(); l.useWorldSpace = true; l.positionCount = n; l.widthMultiplier = width * U; l.alignment = LineAlignment.View; l.textureMode = LineTextureMode.Stretch; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var m = new Material(Shader.Find("Duell/Show")); m.SetFloat("_Form", 15); m.SetColor("_BaseColor", c); mats.Add(m); l.sharedMaterial = m; return l; }
        /// <summary>A flash that jumps and flickers from p to q.</summary>
        public void Bolt(Vector3 p, Vector3 q, Color c, float width = .09f, float time = .45f) => Go(BoltRun(p, q, c, width, time));
        IEnumerator BoltRun(Vector3 p, Vector3 q, Color c, float width, float time)
        {
            const int n = 13; var l = Line(width, c, n); var side = Line(width * .5f, c, 7); float next = 0; for (float t = 0; t < time; t += Time.deltaTime * speed)
            {
                if ((next -= Time.deltaTime) <= 0)
                {
                    next = .045f; var a1 = W(p); var b1 = W(q); float len = Vector3.Distance(a1, b1), j = 0; var pts = new Vector3[n]; for (int i = 0; i < n; i++) { float k = i / (n - 1f); j = Mathf.Sin(k * Mathf.PI) * len * .085f; pts[i] = Vector3.Lerp(a1, b1, k) + UnityEngine.Random.insideUnitSphere * j; }
                    l.SetPositions(pts); int s = UnityEngine.Random.Range(3, 8); var d = UnityEngine.Random.insideUnitSphere * len * .3f; for (int i = 0; i < 7; i++) side.SetPosition(i, pts[s] + d * (i / 6f) + UnityEngine.Random.insideUnitSphere * len * .025f * i / 3f);
                }
                float w = width * U * (1 - t / time) * Rnd(.7f, 1.3f); l.widthMultiplier = w; side.widthMultiplier = w * .45f; yield return null;
            }
            foreach (var x in new[] { l, side }) { mats.Remove(x.sharedMaterial); Destroy(x.sharedMaterial); Destroy(x.gameObject); }
        }
        /// <summary>A string between two moving places, until the curtain falls.</summary>
        public LineRenderer Thread(Func<Vector3> p, Func<Vector3> q, Color c, float width = .02f, float sag = .0f) { var l = Line(width, c, 9); Always(_ => { if (!l) return; var a1 = p(); var b1 = q(); for (int i = 0; i < 9; i++) { float k = i / 8f; l.SetPosition(i, W(Vector3.Lerp(a1, b1, k) + Vector3.down * Mathf.Sin(k * Mathf.PI) * sag)); } }); return l; }
        /// <summary>Darkens the real room a little, 0..1.</summary>
        public void Dim(float v) { dims = true; dimWant = v; }
        float age; bool late;
        /// <summary>Two to three seconds are enough for any effect: what takes longer hurries up by itself. whole: an answer of the other player, it is shown from the beginning to the end.</summary>
        Vector3? place;
        /// <summary>What stays on the field for longer goes along with its card when the places go about (Herd).</summary>
        void Along() { if (!holds || !field.Split || side != cast.player || !(Card is FieldCard k) || !k) { place = null; return; } var p = transform.parent.InverseTransformPoint(k.Ground); if (place.HasValue) transform.localPosition += p - place.Value; place = p; }
        void Update() { Along(); if (!holds && !whole && !late && !closing && (age += Time.deltaTime) > 1.5f) { late = true; speed *= 2.2f; } if (dims && dim != dimWant) { dim = Mathf.MoveTowards(dim, dimWant, Time.deltaTime * 1.8f); view.Dark(this, dim); } }

        // ------------------------------------------------------------------ moves for props
        public IEnumerator Rise(Part p, float time = .7f, float deep = 1.1f)
        {
            var h = p.home; p.Floor(W(new Vector3(h.x, 0, h.z)).y); float soft = Mathf.Min(.14f, p.size * .3f) * U; if (p.size > .2f) Ring(new Vector3(h.x, .015f, h.z), p.size * .55f, Hex("ffe9c0", .9f), .5f); After(time * .9f, () => Go(Over(.35f, t => p.Soft(soft * (1 - t))))); p.Soft(soft); var up = Vector3.up * deep * p.size; var turn = p.t.localRotation; int k = 0; yield return Over(time, t => { if (!p.Alive) return; float e = Back(t); p.t.localPosition = h - up * (1 - e); p.t.localRotation = turn * Quaternion.Euler(0, 0, Mathf.Sin(t * 40) * 2.5f * (1 - t)); if (++k % 5 == 0) Puff(new Vector3(h.x, .02f, h.z), Hex("6a5846"), 1, .14f * p.size + .06f, .08f, .08f, .15f, .8f); });
        }
        public IEnumerator Drop(Part p, float height = 1.6f, float time = .45f, bool dust = true) { var h = p.home; yield return Over(time, t => { if (p.Alive) p.t.localPosition = h + Vector3.up * height * (1 - t * t); }); if (dust) Dust(h, p.size * .6f); }
        public void Dust(Vector3 at, float size, Color? c = null) { at.y = .03f; Puff(at, c ?? Hex("8a7a68"), 7, .16f + size * .2f, size * .35f, .08f, size * .9f, .9f); Ring(at, size, Hex("ffe2b0", 1.1f), .45f); }
        public IEnumerator Pop(Part p, float time = .35f) { var s = p.t.localScale; yield return Over(time, t => { if (p.Alive) p.t.localScale = s * Mathf.Max(.001f, Back(t)); }); }
        public IEnumerator Fade(Part p, float time = .4f) { yield return Over(time, t => p.Dissolve = t); }
        public IEnumerator Open(Sheet s, float time = .5f, float to = 1) { float a0 = s.Age; yield return Over(time, t => { if (s.Alive) s.Age = Mathf.Lerp(a0, to, Ease(t)); }); }
        public IEnumerator Fly(Transform o, Vector3 to, float arc, float time, Vector3 spin = default, float shrink = 1) { var p = o.localPosition; var s = o.localScale; var r = o.localRotation; if (o.parent == transform) shrink *= Fit(to) / Fit(p); yield return Over(time, t => { if (!o) return; o.localPosition = Vector3.Lerp(p, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * arc; o.localRotation = r * Quaternion.Euler(spin * t); o.localScale = s * Mathf.Lerp(1, shrink, t); }); }
        public void Spin(Transform o, Vector3 perSecond) => Always(dt => { if (o) o.Rotate(perSecond * dt, Space.Self); });
        public void Bob(Transform o, float amount = .03f, float rate = 2) { var h = o.localPosition; float f = Rnd(0, 6); Always(_ => { if (o) o.localPosition = h + Vector3.up * Mathf.Sin(Time.time * rate + f) * amount; }); }
        /// <summary>Broken pieces flying from a place.</summary>
        public void Shards(string part, Vector3 at, int n, float size, float speed1 = .9f, Color? tint = null, float life = 1.1f) { for (int i = 0; i < n; i++) Go(Shard(Part(part, at + UnityEngine.Random.insideUnitSphere * .08f, size * Rnd(.5f, 1.2f), UnityEngine.Random.rotation, tint), speed1, life * Rnd(.7f, 1.2f))); }
        IEnumerator Shard(Part p, float v, float life) { var d = UnityEngine.Random.onUnitSphere * v; d.y = Mathf.Abs(d.y) * 1.2f + v * .3f; var s = UnityEngine.Random.insideUnitSphere * 500; for (float t = 0; t < life && p.Alive; t += Time.deltaTime * speed) { float dt = Time.deltaTime * speed; d.y -= 2.4f * dt; var q = p.t.localPosition + d * dt; if (q.y < .02f) { q.y = .02f; d.y = -d.y * .35f; d.x *= .6f; d.z *= .6f; s *= .5f; } p.t.localPosition = q; p.t.Rotate(s * dt); p.Dissolve = Mathf.Clamp01((t / life - .6f) / .4f); yield return null; } parts.Remove(p); p.Kill(); }
        /// <summary>All laid cards or monsters tremble.</summary>
        public void Shake(IEnumerable<FieldCard> l, float v) { foreach (var k in l) k.shake = v; }

        // ------------------------------------------------------------------ ways out for cards (run on the card itself, so they end even when the stage is gone)
        IEnumerator Way(float time, Action<float> f) { float v = speed; for (float t = 0; t < 1; t += Time.deltaTime * v / time) { f(t); yield return null; } f(1); }
        /// <summary>Spirals into a point and vanishes there.</summary>
        public IEnumerator Suck(FieldCard k, Vector3 mid, float turns = 1.3f, float time = 1f, Color? edge = null)
        {
            var m = W(mid); var d = k.transform.position - m; float an = Mathf.Atan2(d.x, d.z), r = new Vector2(d.x, d.z).magnitude, h = d.y; var q = k.transform.rotation; k.Edges(edge ?? Hex("9b6bff", 2));
            yield return Way(time, t => { float e = t * t; an += Time.deltaTime * turns * 6.28f * (.3f + e * 2.2f) / time; float w = r * (1 - e); k.transform.position = m + new Vector3(Mathf.Sin(an) * w, h * (1 - e) + Mathf.Sin(t * Mathf.PI) * .12f * U, Mathf.Cos(an) * w); k.transform.rotation = Quaternion.AngleAxis(e * 420, Vector3.up) * q; float s = Mathf.Pow(1 - e, .8f); k.transform.localScale = new Vector3(s * (1 - e * .4f), s * (1 + e), s * (1 - e * .4f)) + Vector3.one * .001f; });
        }
        /// <summary>Is caught by a whirlwind at mid and carried up to its top.</summary>
        public IEnumerator Whirl(FieldCard k, Vector3 mid, float top = 1.6f, float time = 1.35f, Color? edge = null)
        {
            var m = W(mid); m.y = Ground; var d = k.transform.position - m; float an = Mathf.Atan2(d.x, d.z), r = new Vector2(d.x, d.z).magnitude; k.Edges(edge ?? Hex("bfe6ff", 1.6f)); var axis = UnityEngine.Random.onUnitSphere;
            yield return Way(time, t => { an += Time.deltaTime * (5 + t * 9); float w = Mathf.Lerp(r, .12f * U, Mathf.Clamp01(t * 2.2f)) + Mathf.Max(0, t - .45f) * .7f * U; k.transform.position = m + new Vector3(Mathf.Sin(an) * w, top * U * t * t, Mathf.Cos(an) * w); k.transform.Rotate(axis * Time.deltaTime * 620, Space.World); k.transform.localScale = Vector3.one * Mathf.Lerp(1, .45f, t); k.Gone = Mathf.Clamp01((t - .7f) / .3f); });
        }
        /// <summary>The ground gives way.</summary>
        public IEnumerator Fall(FieldCard k, float time = .95f) { k.Cut(Ground); var p = k.transform.position; var q = k.transform.rotation; float h = (Tall(k) + .35f) * U; Sfx.Play("fall", p); yield return Way(.22f, t => k.transform.position = p + UnityEngine.Random.insideUnitSphere * .015f * U); yield return Way(time, t => { k.transform.position = p + Vector3.down * h * t * t; k.transform.rotation = q * Quaternion.Euler(t * 14, t * 40, t * 9); k.transform.localScale = Vector3.one * Mathf.Lerp(1, .72f, t); }); k.Gone = 1; }
        /// <summary>Flies in an arc to a place and gets small, for hand, deck and graveyard.</summary>
        public static IEnumerator Travel(FieldCard k, Vector3 to, float up, float time = .8f) { var p = k.transform.position; var q = k.transform.rotation; k.Edges(Look.Mint * 1.6f); for (float t = 0; t < 1; t += Time.deltaTime / time) { float e = Ease(t); k.transform.position = Vector3.Lerp(p, to, e * e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * up; k.transform.rotation = q * Quaternion.Euler(0, e * 360, 0); k.transform.localScale = Vector3.one * Mathf.Lerp(1, .22f, e); k.Gone = Mathf.Clamp01((t - .8f) / .2f); yield return null; } k.Gone = 1; }
        /// <summary>Bursts into pieces.</summary>
        public IEnumerator Shatter(FieldCard k, Color c, string part = "scherbe") { var p = Chest(k); k.Edges(c); yield return Way(.14f, t => k.Light(c, t)); if (this) { Shards(part, p, 9, .09f, 1.1f, Color.Lerp(Color.white, c, .4f)); Sparks(p, c, 30, 1, .04f); Ring(p, .35f, c, .4f, Vector3.back); } Sfx.Play("glass", k.transform.position); yield return Way(.3f, t => k.Gone = t); k.Gone = 1; }
        /// <summary>Hit from above: flat as a pancake, then gone.</summary>
        public IEnumerator Squash(FieldCard k) { yield return Way(.09f, t => k.transform.localScale = new Vector3(1 + t * .5f, 1 - t * .94f, 1 + t * .5f)); yield return Way(.4f, t => k.transform.localScale = new Vector3(1.5f + Mathf.Sin(t * 20) * .06f * (1 - t), .06f, 1.5f - Mathf.Sin(t * 20) * .06f * (1 - t))); k.Edges(Hex("ffb443", 1.6f)); yield return Way(.45f, t => k.Gone = t); }
        /// <summary>Burns down with flames around it.</summary>
        public IEnumerator Burn(FieldCard k, Color c, float time = .95f) { var p = Foot(k); if (this) { for (int i = 0; i < 4; i++) { var f = Stand(Sheet.Flame, p + new Vector3(Mathf.Cos(i * 1.6f), 0, Mathf.Sin(i * 1.6f)) * .13f, .3f, Mathf.Max(.45f, Tall(k) * 1.05f), c, Color.Lerp(c, Color.red, .5f), new Vector4(i * 3.1f, 0, 0, 0), 1); Go(Shut(f, time * .6f, time * .5f)); } Puff(p + Vector3.up * .3f, Hex("2a2622"), 5, .25f, .15f, .35f); } k.Edges(c); Sfx.Play("fire", k.transform.position); yield return Way(time, t => { k.Light(c, 1 - t); k.Gone = t; }); }
        public IEnumerator Shut(Sheet s, float after, float time) { yield return Wait(after); yield return Open(s, time, 0); sheets.Remove(s); s.Kill(); }
        /// <summary>Gets long and thin and is pulled through a rift.</summary>
        public IEnumerator Warp(FieldCard k, Vector3 rift, Color c, float time = .75f) { var p = k.transform.position; var to = W(rift); float h = k.Aim.y - p.y; k.Edges(c); yield return Way(time, t => { float e = t * t * t; k.transform.position = Vector3.Lerp(p, to - Vector3.up * h * (1 - e), e); k.transform.localScale = new Vector3(1 - e * .92f, 1 + Mathf.Sin(t * Mathf.PI) * .5f - e * .9f, 1 - e * .92f); k.Light(c, t); }); k.Gone = 1; }
        /// <summary>Is washed away in one direction.</summary>
        public IEnumerator Wash(FieldCard k, Vector3 dir, float time = 1f, Color? c = null) { var p = k.transform.position; var d = transform.TransformDirection(dir.normalized) * U; k.Edges(c ?? Hex("8fe0ff", 1.6f)); float f = Rnd(-1, 1); yield return Way(time, t => { k.transform.position = p + d * t * t * 1.3f + Vector3.up * (Mathf.Sin(t * 9 + f) * .07f + t * .12f) * U; k.transform.Rotate(Time.deltaTime * 200 * f, Time.deltaTime * 160, Time.deltaTime * 260); k.Gone = Mathf.Clamp01((t - .45f) / .55f); }); }
        /// <summary>Becomes grey, a small ghost rises from it.</summary>
        public IEnumerator Soul(FieldCard k, Color? tint = null) { if (this) { var g = Part("geist", Chest(k), .3f, ToEye(Foot(k)), tint); Go(Fly(g.t, g.home + Vector3.up * 1.1f, 0, 1.5f, new Vector3(0, 60, 0), .6f)); Go(Later(.9f, () => Go(Fade(g, .6f)))); } k.Edges(tint ?? Hex("bfe6ff", 1.6f)); yield return Way(.9f, t => k.Gone = t); }
        /// <summary>Bone hands pull it into the ground.</summary>
        public IEnumerator Drag(FieldCard k) { var p = Foot(k); if (this) for (int i = 0; i < 4; i++) { var h = Part("knochenhand", p + new Vector3(Mathf.Cos(i * 1.57f + .5f), 0, Mathf.Sin(i * 1.57f + .5f)) * .2f, .36f, Rnd(0, 360)); Go(Grab(h, i * .07f)); } Sfx.Play("ghost", k.transform.position); yield return Way(.55f, t => k.shake = .02f); k.shake = 0; yield return Fall(k, 1f); }
        IEnumerator Grab(Part h, float w) { yield return Wait(w); yield return Rise(h, .4f, .7f); yield return Wait(.25f); var q = h.t.localPosition; yield return Over(.9f, t => { if (h.Alive) h.t.localPosition = q + Vector3.down * .5f * t * t; }); }
        /// <summary>A block of ice, then splinters.</summary>
        public IEnumerator Freeze(FieldCard k) { var p = Foot(k); Part i = null; if (this) { i = Part("eis", p, Mathf.Max(.45f, Tall(k)), Rnd(0, 90)); Go(Rise(i, .3f, .9f)); } Sfx.Play("ice", k.transform.position); yield return Way(.75f, t => k.Light(Hex("a9dcf7"), t)); if (this) { Go(Fade(i, .2f)); Shards("scherbe", p + Vector3.up * .25f, 10, .08f, 1f, Hex("bfeaff")); } Sfx.Play("glass", k.transform.position); yield return Way(.3f, t => k.Gone = t); }

        // ------------------------------------------------------------------ the end
        public IEnumerator Close()
        {
            if (closing) yield break; if (opened && act?.close != null) yield return DuelView.Safe(act.close(this)); closing = true; if (full) view.StartCoroutine(DuelView.Safe(full.Close())); dimWant = 0; var from = parts.Where(p => p.Alive).Select(p => (p, p.Dissolve)).ToList(); var ages = sheets.Where(s => s.Alive).Select(s => (s, s.Age)).ToList(); var cs = cards.Select(k => (k, k.Dissolve)).ToList();
            yield return Over(holds ? .9f : .4f, t => { foreach (var (p, d) in from) if (p.Alive) p.Dissolve = Mathf.Lerp(d, 1, t); foreach (var (s, a0) in ages) if (s.Alive) s.Age = a0 * (1 - t); foreach (var (k, d) in cs) if (k.root) k.Dissolve = Mathf.Lerp(d, 1, t); }); while (dims && dim > 0) yield return null; if (this) Destroy(gameObject);
        }
        void OnDestroy() { closing = true; if (full && !full.closing) Destroy(full.gameObject); foreach (int id in models) Library.Release(id); if (dims && dim > 0) view.Dark(this, 0); foreach (var p in parts) p.Kill(); foreach (var s in sheets) s.Kill(); foreach (var k in cards) k.Dispose(); foreach (var m in mats) Destroy(m); if (field != null) foreach (var k in field.cards.Values) if (k && k.shake > 0 && !k.dying) k.shake = 0; }
    }
}
