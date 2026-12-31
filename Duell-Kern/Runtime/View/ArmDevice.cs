using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    public enum Zone { None, Monster, Spell, Field, Deck, Grave, Extra }

    /// <summary>
    /// The duel disk on the left forearm: a round body with deck, graveyard, extra deck and life points, and two blades that turn around it.
    /// Before a duel both blades lie folded along the arm, half inside the body, and the menu key fills the screen. For the duel they run forward, fold open in front of the hand, turn to the outer side as one field and are drawn in (Fold). Monsters lie open in the five pockets; spells and traps are pushed into the slot
    /// under the same pocket, half of the card looks out. The tray for a field spell comes out of the tip of the long blade when it is needed.
    /// </summary>
    public class ArmDevice
    {
        const float CardW = .046f, CardH = CardW * CardObj.Ratio;
        /// <summary>Everything that belongs to the disk; the settings move this.</summary>
        public readonly Transform root, hold; readonly Transform keys, slots, model, bladeA, bladeB, tip, flap, lid, clasp, bearer, sleeve; readonly bool mine; Vector3 dir;
        public readonly TextMeshPro lp; readonly TextMeshPro deckText, graveText, extraText, lost; readonly Transform bar; readonly Material barM; float hit;
        public readonly PokeButton menu, battle, end, foe, log; readonly Dictionary<(Zone, int), PokeButton> zones = new Dictionary<(Zone, int), PokeButton>();
        readonly Dictionary<(Zone, int), CardObj> small = new Dictionary<(Zone, int), CardObj>(); readonly Transform pile;
        public event Action<Zone, int> Touched; public event Action FoeTouched, LogTouched; /// <summary>The two blades have just slammed together in front of the hand.</summary>
        public event Action Struck;

        bool flip; /// <summary>Worn on the right arm: this player is left-handed.</summary>
        public bool Flipped => flip;
        /// <summary>The middle of the body, seen from the middle of the forearm.</summary>
        static readonly Vector3 Mid = new Vector3(.02f, -.03f, 0);
        readonly List<(Transform t, Vector3 at, float turn)> fixedParts = new List<(Transform, Vector3, float)>();
        /// <summary>Puts something on the disk for the left arm; on the right arm it changes sides, but stays readable.</summary>
        T Fix<T>(T c, Vector3 at, float turn = 0) where T : Component { fixedParts.Add((c.transform, Mid + at, turn)); Place(c.transform, Mid + at, turn); return c; }
        void Place(Transform t, Vector3 at, float turn) { if (flip) { at.x = -at.x; turn = -turn; } t.localPosition = at; t.localRotation = Quaternion.Euler(0, 0, turn); }
        /// <summary>right: worn on the right arm. Everything changes sides so that the deck stays near the hand; the five places still count from left to right.</summary>
        public void Side(bool right)
        {
            if (flip == right) return; flip = right; dir = Vector3.zero; foreach (var f in fixedParts) if (f.t) Place(f.t, f.at, f.turn); foreach (var k in zones) Put(k.Key.Item1, k.Key.Item2); foreach (var k in small) { var p = Spot(k.Key.Item1, k.Key.Item2); p.z = k.Value.root.localPosition.z; k.Value.root.localPosition = p; k.Value.root.localRotation = Quaternion.Euler(0, 0, Turn(k.Key.Item1, k.Key.Item2)); }
            model.localScale = new Vector3(flip ? -1 : 1, 1, 1); model.localPosition = new Vector3(flip ? -Mid.x : Mid.x, Mid.y, 0); Seat(); Screen(); PlacePile(); Wear(worn, rigid);
        }
        void Put(Zone z, int i) { var t = zones[(z, i)].root; float a = Turn(z, i); t.localPosition = Spot(z, i) + (z == Zone.Spell ? Quaternion.Euler(0, 0, a) * new Vector3(0, .02f, 0) : z == Zone.Extra ? new Vector3(flip ? .012f : -.012f, 0, -.0058f) : Vector3.zero); t.localRotation = Quaternion.Euler(0, 0, a); }
        Vector3 Spot(Zone z, int i) { bool row = z == Zone.Monster || z == Zone.Spell; var p = Mid + Base(z, flip && row ? 4 - i : i); if (flip) p.x = -p.x; return p; }
        /// <summary>How far a card on this place is turned on the disk.</summary>
        float Turn(Zone z, int i) { float a = z == Zone.Monster || z == Zone.Spell ? DiskShape.Angle(flip ? 4 - i : i) : z == Zone.Deck || z == Zone.Extra ? 90 : 0; return flip ? -a : a; }
        static Vector3 Base(Zone z, int i)
        {
            Vector3 At(Vector2 p, float h) => new Vector3(p.x, p.y, h);
            switch (z)
            {
                case Zone.Monster: return At(DiskShape.Pocket(i), .0015f); case Zone.Spell: return At(DiskShape.Slot(i), .0065f); case Zone.Field: return At(DiskShape.Tray, .0048f);
                case Zone.Grave: return new Vector3(-.026f, -.0123f, -.0118f); case Zone.Extra: return new Vector3(-.061f, -.012f, -.0062f); default: return new Vector3(.055f, -.012f, -.0112f);
            }
        }

        public ArmDevice(string name, bool mine, Action onMenu = null, Action onBattle = null, Action onEnd = null)
        {
            this.mine = mine; root = new GameObject(name).transform; Transform New(string n, Transform p) { var t = new GameObject(n).transform; t.SetParent(p, false); return t; }
            hold = New("Disk", root); model = New("Modell", hold); model.localPosition = Mid; Transform Part(string n, Mesh m, Transform p) { var t = New(n, p); t.gameObject.AddComponent<MeshFilter>().sharedMesh = m; t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = DiskShape.Skin; return t; }
            lid = Part("Hauptteil", DiskShape.Body, model); Part("Unterschale", DiskShape.Under, model); clasp = Part("Halterung", DiskShape.Clasp, model); bearer = Part("Traeger", DiskShape.Bearer, model); sleeve = Part("Traegerhuelse", DiskShape.Sleeve, model); bladeA = Part("Lange Platte", DiskShape.Long, model); tip = Part("Spitze", DiskShape.Tip, bladeA); bladeB = Part("Kurze Platte", DiskShape.Short, model); flap = Part("Ausklappteil", DiskShape.FlapMesh, model);
            keys = New("Felder", hold); slots = New("Plaetze", keys);
            void Add(Zone z, int i, Transform p, float w, float h) { zones[(z, i)] = new PokeButton(p, Vector3.zero, new Vector2(w, h), "", Look.Slate, () => Touched?.Invoke(z, i), .008f) { quiet = !mine }.Bare(); Put(z, i); }
            for (int i = 0; i < 5; i++) { Add(Zone.Monster, i, slots, .060f, .068f); Add(Zone.Spell, i, slots, CardW, .032f); }
            Add(Zone.Field, 0, slots, CardW, CardH); Add(Zone.Deck, 0, keys, CardW, CardH); Add(Zone.Grave, 0, keys, CardW, CardH); Add(Zone.Extra, 0, keys, CardW, .046f);      // its area reaches onto the body, above the hidden part of the cards
            pile = Look.Prim(PrimitiveType.Cube, keys, Vector3.zero, new Vector3(CardW, CardH, .01f), Look.Hex("#D8D2C4")).transform; deckText = Small(Zone.Deck); graveText = Small(Zone.Grave); extraText = Small(Zone.Extra);
            barM = Fx.Mat(7, Look.Slate, 1); barM.renderQueue = 2990; bar = Fx.Quad("Lebensbalken", keys, barM).transform; bar.localScale = new Vector3(.108f, .033f, 1);      // the same bar as over the opponent
            lp = Look.Text(keys, Vector3.zero, new Vector2(.108f, .04f), .034f, "", Color.white); lp.fontStyle = FontStyles.Bold; lp.outlineWidth = .3f; lp.outlineColor = Color.black; lost = Look.Text(keys, Vector3.zero, new Vector2(.12f, .026f), .024f, "", Look.Coral); lost.fontStyle = FontStyles.Bold; lost.outlineWidth = .25f; lost.outlineColor = Color.black; lostSize = lost.transform.localScale;
            if (mine)
            {
                PokeButton K(int i, string t, Color c, Action a) { var b = new PokeButton(keys, Vector3.zero, new Vector2(.038f, .0165f), Txt.Of(t), c, a, .0066f); rim.Add((b, i)); return b; }
                PokeButton Big(int side, string t, Color c, Action a) { var b = new PokeButton(keys, Vector3.zero, new Vector2(.057f, .0305f), Txt.Of(t), c, a, .02f); top.Add((b, side)); return b; }
                foe = K(-1, "foe.key", Look.Slate, () => FoeTouched?.Invoke()); menu = K(0, "menu", Look.Slate, onMenu); log = K(1, "log", Look.Slate, () => LogTouched?.Invoke()); battle = Big(-1, "battle", Look.Amber, onBattle); end = Big(1, "end", Look.Blue, onEnd);
            }
            Seat(); Idle(true); open = 0; Fold(); Wear(worn, rigid);
        }
        // ------------------------------------------------------------------ the keys, all on the flap that lies in the lower shell and runs out on the wearer's side
        /// <summary>The two for the turn: left the next phase, right always the end phase.</summary>
        readonly List<(PokeButton key, int side)> top = new List<(PokeButton, int)>();
        readonly List<(PokeButton key, int i)> rim = new List<(PokeButton, int)>(); readonly HashSet<PokeButton> given = new HashSet<PokeButton>();
        /// <summary>0 = the flap lies in the lower shell and the menu key stands on the screen, 1 = the flap is out with all keys.</summary>
        float Down => Mathf.Clamp01((open - Clear) / (1 - Clear)); /// <summary>From here on the flap runs out; the short blade has long left that side.</summary>
        float high;      // how far the upper body, and all that lies on it, stands above its place
        void Seat()
        {
            float d = Down; var (o, turn) = DiskShape.Flap(d); flap.localPosition = o; flap.localRotation = turn; Vector3 On(Vector3 p) => new Vector3(flip ? -Mid.x : Mid.x, Mid.y, high) + o + turn * p;
            foreach (var (b, i) in rim)
            {
                var at = On(DiskShape.Key(flip ? -i : i)); b.root.localPosition = at; b.root.localRotation = turn; if (b != menu) continue;
                var (p, q) = OnScreen(0, 0, .002f); float k = Fx.Ease(Mathf.Clamp01(d * 2 - 1)); b.root.localPosition = Vector3.Lerp(p, at, k) + Vector3.back * (k * (1 - k) * .16f); b.root.localRotation = Quaternion.Slerp(q, turn, k); b.root.localScale = Vector3.one * Mathf.Lerp(1.55f, 1, k);
            }
            foreach (var (b, side) in top) { b.root.localPosition = On(DiskShape.BigKey(side)); b.root.localRotation = turn; }
        }
        /// <summary>This key can be used at the moment. During a duel all keys stay where they are and only turn pale; outside of one there is only the menu key.</summary>
        public void Give(PokeButton b, bool on) { if (on ? given.Add(b) : given.Remove(b)) b.Dull(!on); }
        void Keys() { foreach (var (b, _) in rim.Concat(top)) b.root.gameObject.SetActive(b == menu || !idle && Down > 0); }
        bool idle = true;
        /// <summary>The screen over the deck: rainbow bar with the number on it. No words anywhere on the disk.</summary>
        void Screen()
        {
            void On(Transform t, float x, float y, float z = -.0008f) { var (p, q) = OnScreen(x, y, z); t.localPosition = p; t.localRotation = q; }
            On(lp.transform, 0, 0, -.0016f); On(lost.transform, 0, .038f, -.006f); On(bar, 0, 0);
        }
        (Vector3, Quaternion) OnScreen(float x, float y, float z) { var p = DiskShape.Screen + DiskShape.ScreenTurn * new Vector3(x, y, z); return (new Vector3((flip ? -1 : 1) * (Mid.x + p.x) + (flip ? 2 * x : 0), Mid.y + p.y, p.z), DiskShape.ScreenTurn); }
        float lostFor; Vector3 lostSize; int goal = -1, written = -1;
        /// <summary>v: the number that is shown; to: where it is going, -1 before the duel has begun.</summary>
        public void Life(float v, int to, bool turn)
        {
            int n = Mathf.RoundToInt(v); if (n != written) { written = n; lp.text = n.ToString(); } var tone = v <= 1000 ? HeadPlate.Tone(v) : Color.white; if (gone) tone.a = lp.alpha; lp.color = tone; if (mine && to >= 0 && goal >= 0 && to != goal) { lost.text = (to > goal ? "+" : "-") + Mathf.Abs(to - goal); lost.color = to > goal ? Look.Mint : Look.Hex("#FF5540"); lostFor = 2.2f; if (to < goal) hit = 1; } goal = to; hit = Mathf.MoveTowards(hit, 0, Time.deltaTime * 2.5f);
            if (lostFor > 0) { lostFor -= Time.deltaTime; lost.alpha = Mathf.Clamp01(lostFor * 2); lost.transform.localScale = lostSize * Mathf.Lerp(1.35f, 1, (2.2f - lostFor) * 5); if (lostFor <= 0) lost.text = ""; } barM.SetFloat("_Size", Mathf.Clamp01(v / 8000)); barM.SetColor("_BaseColor", Color.Lerp(turn ? (mine ? Look.Mint : Look.Coral) * 1.25f : Look.Slate, Color.white, hit * .8f));
        }
        // ------------------------------------------------------------------ the blades
        float open, tray; bool wantTray, fieldThere;
        /// <summary>The blades wait at the arm until the word "Duel" stands in the room.</summary>
        public bool Shut;
        /// <summary>The blades have swung out and stand.</summary>
        public bool Ready => open >= 1; /// <summary>0 = the tray is in the blade, 1 = it is out.</summary>
        public float Tray => tray;
        /// <summary>A field spell is in the hand: the tray comes out.</summary>
        public void Reach(bool field) => wantTray = field;
        void Move(float dt)
        {
            float was = open; open = Mathf.MoveTowards(open, idle || Shut ? 0 : 1, dt / (idle ? 1.2f : Took)); bool want = !idle && open >= 1 && (wantTray || fieldThere); float t0 = tray; tray = Mathf.MoveTowards(tray, want ? 1 : 0, dt / .35f);
            if (was == open && t0 == tray) return; if (was == 0 && open > 0) { Sfx.Play("lunge", root.position); Sfx.Play("clunk", root.position); } if (was < Off && open >= Off) Sfx.Play("gears", root.position); foreach (float stop in new[] { Gone, There, In }) if (was < stop && open >= stop) Sfx.Play("clunk", root.position);
            if (was < Hit && open >= Hit) { var s = Carried(DiskShape.Seam, Front, Reach_, 0); var at = model.TransformPoint(new Vector3(s.x, s.y, 0)); Sfx.Play("hit", at); Sfx.Play("shield", at); Fx.Burst(at, Look.Gold * 1.7f, 36, .8f, .01f, .03f); Fx.Ring(at, .45f, Look.Gold * 1.5f, .4f, Out); Struck?.Invoke(); }
            if (was < 1 && open >= 1) { Sfx.Play("place", root.position); Fx.Ring(keys.TransformPoint(Mid), .3f, Look.Mint * 1.3f, .5f, Out); } if (t0 == 0 && tray > 0) Sfx.Play("gears", Point(Zone.Field)); Fold();
        }
        /// <summary>
        /// How the device unfolds; worked out backwards from the finished field, which stays as it is. Closed, the blades lie on both sides of the forearm, their inner halves in the gap of the body, a right angle back, so that their straight inner edges are parallel and the pockets come closer to each other towards the elbow. Five short moves, each with a hard stop:
        /// the bearer runs forward out of the body from below and takes both with it; in front of the hand they fold open around their one joint until they strike together; the finished field turns to the outer side around the middle of the body;
        /// the bearer draws it in, and at the same time the drawer with the keys runs out on the other side and tips down; the upper body comes down.
        /// </summary>
        const float Took = 2f, Front = -90 - DiskShape.Tilt / 2, Bent = 90, Near = .066f, Reach_ = .121f; const float Go = .03f, Gone = .17f, Bend = .215f, Hit = .355f, Off = .425f, There = .595f, Pull = .64f, In = .75f, Clear = .66f, Down_ = .82f;      // of the time Took
        /// <summary>One move from a to b: 0 to 1, and a small recoil after the stop.</summary>
        float Step(float a, float b, float recoil, bool hard = false) { float x = Mathf.Clamp01((open - a) / (b - a)); return (hard ? x * x : x * x * (3 - 2 * x)) - recoil * Mathf.Sin(Mathf.Clamp01((open - b) / .035f) * Mathf.PI); }
        /// <summary>A point of the finished field while the bearer is turned by "turn" and run out by "far", the blade bent by "bent" around the joint.</summary>
        static Vector2 Carried(Vector2 p, float turn, float far, float bent) => DiskShape.Turn(DiskShape.Joint + DiskShape.Axis * far, turn) + DiskShape.Turn(p - DiskShape.Joint, turn + bent);
        void Fold()
        {
            float pulled = Step(Pull, In, .04f), far = Mathf.Lerp(Near, Reach_, Step(Go, Gone, .05f)) * (1 - pulled), turn = Front * (1 - Step(Off, There, .025f)), bent = Bent * (1 - Step(Bend, Hit, .05f, true)); if (open >= 1) far = turn = bent = 0;
            void Set(Transform t, float b) { Vector3 at = Carried(Vector2.zero, turn, far, b); t.localPosition = at; t.localRotation = Quaternion.Euler(0, 0, turn + b); } Set(bladeA, bent); Set(bladeB, -bent); Set(bearer, 0); sleeve.localPosition = DiskShape.Turn(DiskShape.Axis * far / 2, turn); sleeve.localRotation = bearer.localRotation;
            float down = Fx.Ease(Mathf.Clamp01((open - In + .02f) / (Down_ - In + .02f))); high = DiskShape.Lift * (1 - down); lid.localPosition = keys.localPosition = Vector3.back * high; clasp.gameObject.SetActive(open > Pull); clasp.localScale = new Vector3(Mathf.Lerp(.72f, 1, pulled), Mathf.Lerp(.72f, 1, pulled), 1);
            float d = Down; foreach (var x in new[] { lp.gameObject, bar.gameObject, lost.gameObject }) x.SetActive(!idle && d >= 1); Seat(); Keys(); tip.localPosition = new Vector3(-DiskShape.Slide * Fx.Ease(tray), 0, 0); slots.gameObject.SetActive(!idle && open >= 1); zones[(Zone.Field, 0)].root.gameObject.SetActive(tray >= 1);
        }
        TextMeshPro Small(Zone z) { var t = Look.Text(keys, Vector3.zero, new Vector2(CardW, .012f), .009f, "", Look.Paper); t.fontStyle = FontStyles.Bold; t.outlineWidth = .2f; t.outlineColor = Color.black; return z == Zone.Deck ? t : Fix(t, Base(z, 0) + (z == Zone.Grave ? new Vector3(0, -CardH / 2 + .006f, -.004f) : new Vector3(-.022f, 0, -.006f))); }

        public void Relabel() { if (!mine) return; menu.label.text = Txt.Of("menu"); battle.label.text = Txt.Of("battle"); end.label.text = Txt.Of("end"); log.label.text = Txt.Of("log"); foe.label.text = Txt.Of("foe.key"); }
        /// <summary>Outside a duel only the menu key is there.</summary>
        public void Idle(bool on)
        {
            if (!root) return;      // the app is closing
            idle = on; Shut = false; Whole(!on); Beckon(false); wantTray = fieldThere = false; goal = -1; foreach (var z in zones.Values) z.root.gameObject.SetActive(!on); lost.text = ""; Screen(); Fold();
            pile.gameObject.SetActive(!on); foreach (var t in new[] { deckText, graveText, extraText }) t.gameObject.SetActive(!on);
            if (mine) { given.UnionWith(new[] { menu, foe, log, battle, end }); Give(battle, false); Give(end, false); Relabel(); }
            foreach (var c in small.Values) c.Dispose(); small.Clear(); if (mine) ShowDeck(resting, resting == null ? 0 : on ? resting.Seen : resting.main.Count);
        }

        /// <summary>The duel is won: the two keys at the edge now lead on or home.</summary>
        public void Ended() { if (!mine) return; foreach (var (k, s) in new[] { (battle, "again.key"), (end, "finish") }) { Give(k, true); k.label.text = Txt.Of(s); } }
        // ------------------------------------------------------------------ the loser's device falls to ash
        readonly List<(Renderer r, Material[] old, Material[] now)> ash = new List<(Renderer, Material[], Material[])>(); readonly List<(TextMeshPro t, float a)> faded = new List<(TextMeshPro, float)>(); bool gone;
        public System.Collections.IEnumerator Crumble(float time)
        {
            if (gone || !root) yield break; Mend(); gone = true; int edge = Shader.PropertyToID("_Edge"), diss = Shader.PropertyToID("_Dissolve"); foreach (var t in root.GetComponentsInChildren<TextMeshPro>()) faded.Add((t, t.alpha));
            foreach (var r in root.GetComponentsInChildren<Renderer>()) { if (r.GetComponent<TMP_Text>() || !r.enabled) continue; var old = r.sharedMaterials; if (old.Any(m => !m)) continue; var now = old.Select(m => new Material(m)).ToArray(); foreach (var m in now) if (m.HasProperty(edge)) m.SetColor(edge, new Color(2f, .5f, .2f)); r.sharedMaterials = now; ash.Add((r, old, now)); }
            foreach (var z in PokeButton.All.Where(b => b.root && b.root.IsChildOf(root))) z.dead = true; Sfx.Play("fire", root.position);
            for (float t = 0; t < 1 && gone; t += Time.deltaTime / time)
            {
                foreach (var a in ash) if (a.r) foreach (var m in a.now) if (m.HasProperty(diss)) m.SetFloat(diss, t); else a.r.enabled = t < .5f; foreach (var f in faded) if (f.t) f.t.alpha = f.a * Mathf.Clamp01(1 - t * 1.6f);
                if (UnityEngine.Random.value < .7f) Fx.Burst(keys.TransformPoint(new Vector3(UnityEngine.Random.Range(-.2f, .2f), UnityEngine.Random.Range(-.1f, .15f), -.01f)), new Color(2f, .5f, .2f), 2, .16f, .012f, .02f, 2.5f); yield return null;
            }
            if (gone) foreach (var a in ash) if (a.r) a.r.enabled = false;
        }
        /// <summary>slowly: it grows together out of the ash again instead of just being there.</summary>
        void Whole(bool slowly)
        {
            if (!gone) { if (!slowly) Mend(); return; } gone = false; foreach (var b in PokeButton.All.Where(b => b.root && b.root.IsChildOf(root))) b.dead = false; if (slowly && Runner.I) Runner.I.StartCoroutine(Heal()); else Mend();
        }
        System.Collections.IEnumerator Heal()
        {
            int diss = Shader.PropertyToID("_Dissolve"); foreach (var a in ash) if (a.r) a.r.enabled = true; for (float t = 1; t > 0 && ash.Count > 0 && !gone; t -= Time.deltaTime / .9f) { foreach (var a in ash) foreach (var m in a.now) if (m && m.HasProperty(diss)) m.SetFloat(diss, t); foreach (var f in faded) if (f.t) f.t.alpha = f.a * (1 - t); yield return null; } if (!gone) Mend();
        }
        void Mend()
        {
            foreach (var a in ash) { if (a.r) { a.r.sharedMaterials = a.old; a.r.enabled = true; } foreach (var m in a.now) UnityEngine.Object.Destroy(m); } ash.Clear(); foreach (var f in faded) if (f.t) f.t.alpha = f.a; faded.Clear();
        }
        int shuffling; List<CardObj> mixing; /// <summary>The duel has ended in the middle of it: nobody puts these cards back any more.</summary>
        public void Settle() { if (mixing != null) foreach (var c in mixing) c.Dispose(); mixing = null; shuffling = 0; }
        /// <summary>The cards come out of the deck to both sides, fall into each other and go back.</summary>
        public System.Collections.IEnumerator Shuffle()
        {
            if (shuffling > 0 || !root) yield break; shuffling++; const int n = 14; var l = new List<CardObj>(); for (int i = 0; i < n; i++) l.Add(new CardObj(keys, CardW, 0)); mixing = l;
            float h = .002f + pile.localScale.z; var at = Spot(Zone.Deck, 0); var way = Quaternion.Euler(0, 0, Turn(Zone.Deck, 0));
            for (int round = 0; round < 2; round++)
            {
                Sfx.Play("shuffle", Point(Zone.Deck));
                yield return Fx.Over(.62f, t =>
                {
                    for (int i = 0; i < n; i++)
                    {
                        if (!l[i].root) continue; float s = (i + round) % 2 == 0 ? 1 : -1; int k = i / 2; float o = Fx.Ease(Mathf.Clamp01(t * 3.4f - k * .07f)), b = Fx.Ease(Mathf.Clamp01((t - .42f) * 3.4f - i * .07f)), w = o * (1 - b);
                        l[i].root.localPosition = at + way * new Vector3(s * w * .037f, w * (k - 3) * .005f, -h - i * .0005f - w * (.026f + k * .0035f) - b * (1 - b) * .05f); l[i].root.localRotation = way * Quaternion.Euler(w * -14, s * w * 24, s * w * (6 + (k - 3) * -3.5f));
                    }
                });
            }
            if (mixing == l) Settle();
        }
        Deck resting;
        /// <summary>Before a duel only the chosen deck lies in the disk; touching it opens the shelf with all decks.</summary>
        public void ShowDeck(Deck d, int n)
        {
            if (d != null) resting = d; var k = (Zone.Deck, 0); zones[k].root.gameObject.SetActive(true); deckText.gameObject.SetActive(true); bool some = n > 0; float h = .0005f + n * .0003f; pile.gameObject.SetActive(some);
            if (some && !small.ContainsKey(k)) small[k] = new CardObj(keys, CardW, 0); if (!some && small.TryGetValue(k, out var old)) { old.Dispose(); small.Remove(k); }
            deckHigh = h; PlacePile(); deckText.text = some ? n.ToString() : mine ? Txt.Of("deck") : "";
        }

        float deckHigh = .01f;
        void PlacePile()
        {
            var at = Spot(Zone.Deck, 0); var q = Quaternion.Euler(0, 0, Turn(Zone.Deck, 0)); pile.localPosition = at - new Vector3(0, 0, deckHigh / 2); pile.localRotation = q; pile.localScale = new Vector3(CardW * .98f, CardH * .98f, deckHigh); zones[(Zone.Deck, 0)].root.localPosition = at - new Vector3(0, 0, deckHigh);
            if (small.TryGetValue((Zone.Deck, 0), out var top)) { top.root.localPosition = at - new Vector3(0, 0, deckHigh + .0005f); top.root.localRotation = q; } deckText.transform.localPosition = at + new Vector3(flip ? -.022f : .022f, -.015f, -deckHigh - .003f);
        }

        readonly Dictionary<(Zone, int), int> covered = new Dictionary<(Zone, int), int>(); readonly Dictionary<(Zone, int), float> peeks = new Dictionary<(Zone, int), float>();
        /// <summary>The own face-down card on the disk that is pointed at can be seen through its back, as on the field.</summary>
        public void Peeks()
        {
            bool on = AimedAt(out var z, out int n); foreach (var s in small) { peeks.TryGetValue(s.Key, out float v); bool has = covered.TryGetValue(s.Key, out int id); float to = has ? Mathf.MoveTowards(v, on && s.Key.Equals((z, n)) ? 1 : 0, Time.deltaTime * 5) : 0; if (to == 0 && v == 0) continue; peeks[s.Key] = to; s.Value.Peek(to, id); }
        }
        public void Show(Board b, int player, HashSet<int> marked = null)
        {
            void Put(Zone z, int i, int id, bool there, bool side, bool up, int uid)
            {
                var k = (z, i); if (there && !up && id != 0) covered[k] = id; else covered.Remove(k); small.TryGetValue(k, out var c);
                if (!there) { if (c != null) { c.Dispose(); small.Remove(k); } return; }
                if (c == null) { small[k] = c = new CardObj(z == Zone.Monster || z == Zone.Spell || z == Zone.Field ? slots : keys, CardW, up ? id : 0); c.root.localPosition = Spot(z, i); }
                c.Set(up ? id : 0); c.root.localRotation = Quaternion.Euler(0, 0, Turn(z, i) + (side ? up ? 90 : -90 : 0)); c.root.localScale = Vector3.one * CardW;
                c.Rim(marked != null && marked.Contains(uid) ? Look.Mint : (Color?)null);
            }
            Rec? At(Loc l, int seq) { foreach (var c in b.cards.Values) if (c.loc == l && c.ctrl == player && c.seq == seq) return c; return null; }
            for (int i = 0; i < 5; i++) { var m = At(Loc.Mon, i); Put(Zone.Monster, i, m?.id ?? 0, m.HasValue, m?.defPos ?? false, m?.faceUp ?? false, m?.uid ?? -1); var s = At(Loc.Sp, i); Put(Zone.Spell, i, s?.id ?? 0, s.HasValue, false, s?.faceUp ?? false, s?.uid ?? -1); }
            var f = At(Loc.Sp, 5); fieldThere = f.HasValue; Put(Zone.Field, 0, f?.id ?? 0, f.HasValue, false, f?.faceUp ?? false, f?.uid ?? -1);
            var g = b.In(Loc.Grave, player).OrderByDescending(c => c.seq).Select(c => (Rec?)c).FirstOrDefault(); int gn = b.Count(Loc.Grave, player), dn = b.Count(Loc.Deck, player), en = b.Count(Loc.Extra, player);
            bool glow = marked != null && b.In(Loc.Grave, player).Any(c => marked.Contains(c.uid)); Put(Zone.Grave, 0, g?.id ?? 0, g.HasValue, false, true, glow ? g.Value.uid : -1); if (glow) small[(Zone.Grave, 0)].Rim(Look.Mint);
            bool ex = marked != null && b.In(Loc.Extra, player).Any(c => marked.Contains(c.uid)); Put(Zone.Extra, 0, 0, en > 0, false, false, -1); if (en > 0) small[(Zone.Extra, 0)].Rim(ex ? Look.Mint : (Color?)null);
            Put(Zone.Deck, 0, 0, dn > 0, false, false, -1); float h = .0005f + dn * .0003f; pile.gameObject.SetActive(dn > 0); deckHigh = h; PlacePile();
            deckText.text = dn.ToString(); graveText.text = gn > 0 ? gn.ToString() : ""; extraText.text = en > 0 ? en.ToString() : "";
        }
        Sheet call;
        /// <summary>A small pillar of light stands on the deck: take a card.</summary>
        public void Beckon(bool on) { if (!on) { call?.Kill(); call = null; return; } if (call != null) return; call = new Sheet(Sheet.Pillar, Parts.Tube, keys, Spot(Zone.Deck, 0) + new Vector3(0, 0, -.022f), new Vector3(.036f, .16f, .036f), Stage.Hex("5fe3d6", 1.6f), Color.white, new Vector4(1.5f, 0, 0, 0), 1).Turn(Quaternion.Euler(-90, 0, 0)); }
        public void DeckGlow(bool on) { if (small.TryGetValue((Zone.Deck, 0), out var c)) c.Rim(on ? Color.Lerp(Look.Mint, Color.white, Mathf.PingPong(Time.time * 2, 1)) : (Color?)null); }
        /// <summary>Size of a card on the disk, and how thick the deck is right now.</summary>
        public static Vector2 CardSize => new Vector2(CardW, CardH); public float Thick => deckHigh; /// <summary>How much larger than built the device is worn.</summary>
        public float Scale => Mathf.Abs(keys.lossyScale.y);
        public Vector3 Point(Zone z, int i = 0) => keys.TransformPoint(Spot(z, i));
        public Vector3 Out => -hold.forward; /// <summary>How a card lies on this place, in the world.</summary>
        public Quaternion Rot(Zone z, int i = 0) => keys.rotation * Quaternion.Euler(0, 0, Turn(z, i));
        /// <summary>The place on the disk that the ray points at.</summary>
        public bool AimedAt(out Zone z, out int i) { z = Zone.None; i = 0; if (PokeButton.Aimed == null) return false; foreach (var k in zones) if (k.Value == PokeButton.Aimed) { (z, i) = k.Key; return true; } return false; }
        /// <summary>Which place a hand is over.</summary>
        public Zone ZoneAt(Vector3 world, out int index, float reach = .13f)
        {
            index = 0; var p = keys.InverseTransformPoint(world); if (p.z < -reach || p.z > .06f) return Zone.None;
            var best = Zone.None; float bd = .05f;
            foreach (var k in zones.Keys) { if (idle && k.Item1 != Zone.Deck) continue; var s = Spot(k.Item1, k.Item2); float d = Vector2.Distance(s, p); if (d < bd) { bd = d; best = k.Item1; index = k.Item2; } }
            return best;
        }

        // ------------------------------------------------------------------ laying a card down
        public const float Bottom = .015f, Edge = .175f;
        public Vector3 Local(Vector3 world) => keys.InverseTransformPoint(world); public Vector3 World(Vector3 local) => keys.TransformPoint(local);
        /// <summary>The air over the disk where a held card shows its place: up to a hand's breadth above it (NearBy).</summary>
        public static bool Above(Vector3 p, float slack = 0) => Mathf.Abs(p.x) < .24f + slack && p.y > Bottom - slack && p.y < Edge + slack && p.z > -NearBy - slack / 2 && p.z < .07f + slack; public const float NearBy = .085f;
        /// <summary>The place of this kind nearest to the hand; taken ones are skipped as long as another one is free.</summary>
        public int Nearest(Zone z, Vector3 p) { if (z != Zone.Monster && z != Zone.Spell) return 0; int best = 0; float d = 99; for (int i = 0; i < 5; i++) { float e = Mathf.Abs(Spot(z, i).x - p.x) + (small.ContainsKey((z, i)) ? 9 : 0); if (e < d) { d = e; best = i; } } return best; }
        public const float SealSize = .027f; public Vector3 SealAt(int i) => zones[(Zone.Monster, i)].root.localPosition + new Vector3(0, 0, -.004f);
        readonly Dictionary<int, Sheet> seals = new Dictionary<int, Sheet>();
        /// <summary>The same seal as on the field lies on the cards of the monsters chosen as tributes.</summary>
        public void Seals(ICollection<int> seats)
        {
            foreach (int i in seals.Keys.Where(k => !seats.Contains(k)).ToList()) { seals[i].Kill(); seals.Remove(i); }
            foreach (int i in seats) if (!seals.ContainsKey(i)) { var s = seals[i] = new Sheet(Sheet.Circle, Parts.Disc, slots, SealAt(i), Vector3.one * SealSize, FieldCard.SealTone, FieldCard.SealTone, new Vector4(6, .5f, 0, 0), 0).Turn(Quaternion.Euler(-90, 0, 0)).Order(12); Runner.I.StartCoroutine(Fx.Over(.35f, t => { if (s.Alive) s.Age = Fx.Ease(t); })); }
        }
        readonly Dictionary<(Zone, int), (Transform t, Material m)> lights = new Dictionary<(Zone, int), (Transform t, Material m)>();
        /// <summary>The places where the held card may go shine; null = all dark. Out of a free slot for spells and traps comes white light like through a slit into mist, about half as far as one sees a card stick out of it.</summary>
        public void Light(List<(Zone z, int i, Color c)> l)
        {
            foreach (var k in lights) if (k.Value.t && (l == null || !l.Any(x => (x.z, x.i) == k.Key))) k.Value.t.gameObject.SetActive(false); if (l == null) return; float beat = .85f + .45f * Mathf.PingPong(Clock.Now * 1.6f, 1);
            foreach (var (z, i, c) in l)
            {
                if (z == Zone.Spell)
                {
                    const float deep = .002f, high = .036f; if (!lights.TryGetValue((z, i), out var s)) { var m = Fx.Mat(8, c, 1); m.renderQueue = 3010; lights[(z, i)] = s = (Fx.Quad("Schlitzlicht", slots, m).transform, m); }
                    var turn = Quaternion.Euler(0, 0, Turn(z, i)); s.t.gameObject.SetActive(true); s.t.localPosition = Spot(z, i) + turn * new Vector3(0, high / 2 - deep, 0); s.t.localRotation = turn; s.t.localScale = new Vector3(CardW * 1.5f, high, 1); s.m.SetColor("_BaseColor", new Color(1.25f, 1.27f, 1.3f, 1)); continue;
                }
                // any other place: light rises all round it out of its edge, low and fading, as if there were lamps in the seam. Nothing lies over the card
                bool row = z == Zone.Monster || z == Zone.Field; if (!lights.TryGetValue((z, i), out var q))
                {
                    var m = Fx.Mat(9, c, 1); m.renderQueue = 3010; var g = new GameObject("Lichtrand").transform; g.SetParent(row ? slots : keys, false); g.gameObject.AddComponent<MeshFilter>(); g.gameObject.AddComponent<MeshRenderer>().sharedMaterial = m; lights[(z, i)] = q = (g, m);
                }
                bool side = z == Zone.Monster && small.TryGetValue((z, i), out var lies) && Mathf.Abs(Mathf.DeltaAngle(lies.root.localEulerAngles.z, Turn(z, i))) > 45;      // a card lying across is lit round its own edge
                float w = z == Zone.Monster ? side ? .0672f : .0484f : CardW * 1.06f, h = z == Zone.Monster ? side ? .0480f : .0690f : CardH * 1.04f; q.t.GetComponent<MeshFilter>().sharedMesh = Walls(w, h);
                var p = zones[(z, i)].root; q.t.gameObject.SetActive(true); q.t.localPosition = p.localPosition + new Vector3(0, 0, .0010f); q.t.localRotation = p.localRotation; var k = c * (1.25f + .25f * beat); k.a = 1; q.m.SetColor("_BaseColor", k);
            }
        }
        static readonly Dictionary<(float, float), Mesh> walls = new Dictionary<(float, float), Mesh>();
        /// <summary>Four low walls round a place, leaning out a little; the texture runs from their foot (0) to their upper edge (1).</summary>
        static Mesh Walls(float w, float h)
        {
            if (walls.TryGetValue((w, h), out var old) && old) return old; const float high = .0125f, lean = .0022f; var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var foot = new[] { new Vector2(-w, -h) / 2, new Vector2(w, -h) / 2, new Vector2(w, h) / 2, new Vector2(-w, h) / 2 };
            for (int k = 0; k < 4; k++)
            {
                Vector2 a = foot[k], b = foot[(k + 1) % 4]; Vector3 Up(Vector2 f) => new Vector3(f.x + Mathf.Sign(f.x) * lean, f.y + Mathf.Sign(f.y) * lean, -high); int n = v.Count;
                v.AddRange(new Vector3[] { a, b, Up(b), Up(a) }); uv.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }); tri.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            var m = new Mesh { name = "Lichtrand" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(Enumerable.Repeat(Color.white, v.Count).ToList()); m.SetTriangles(tri, 0); m.RecalculateBounds(); return walls[(w, h)] = m;
        }
        /// <summary>How a held card lies on this place, in the world, and how large. down: face-down; side: lying across.</summary>
        public Pose Rest(Zone z, int i, bool down, bool side, out float width)
        {
            float a = Turn(z, i); var p = Spot(z, i) + (z == Zone.Spell ? Quaternion.Euler(0, 0, a) * new Vector3(0, .012f, 0) : new Vector3(0, 0, -.012f)); width = CardW * 1.06f * Scale;
            return new Pose(keys.TransformPoint(p), keys.rotation * Quaternion.Euler(0, 0, a) * Quaternion.Euler(0, down ? 180 : 0, side ? 90 : 0));
        }

        // ------------------------------------------------------------------ on the arm
        ArmFit.Part worn = ArmFit.Standard; bool rigid;
        /// <summary>This is how the device sits on the arm of its wearer. byHand: a bare hand is seen, the disk keeps exactly this distance and turn to its wrist. With a controller, which can be held at any angle, the forearm is estimated.</summary>
        /// <param name="firm">Fixed to the tracked hand or controller. With a straight wrist forearm, hand and controller are one stiff piece, so the disk then turns about the right point by itself, wherever the headset measures the controller. Otherwise the forearm is guessed from the head: only for an opponent without a real arm.</param>
        public void Wear(ArmFit.Part w, bool firm = false) { worn = w; rigid = firm; var p = w.pos; var q = Quaternion.Euler(w.rot); if (flip) { p.x = -p.x; q = new Quaternion(q.x, -q.y, -q.z, q.w); } hold.localPosition = p; hold.localRotation = q; hold.localScale = Vector3.one * w.size; }
        /// <summary>The wearer has moved the disk with the other hand: this is where it sits now.</summary>
        public void Moved(Pose at, ArmFit f, bool ctl) { hold.SetPositionAndRotation(at.position, at.rotation); var p = hold.localPosition; var q = hold.localRotation; if (flip) { p.x = -p.x; q = new Quaternion(q.x, -q.y, -q.z, q.w); } var part = f.Of(ctl); part.pos = p; var e = q.eulerAngles; part.rot = new Vector3(ArmFit.Deg(e.x), ArmFit.Deg(e.y), ArmFit.Deg(e.z)); }
        /// <summary>Lies on the back of the forearm; the text top points away from the wearer.</summary>
        /// <param name="size">1 = worn by a person</param>
        public void Follow(Pose head, Pose wrist, float size = 1)
        {
            Move(Time.deltaTime); var want = rigid ? wrist.forward : Forearm.Direction(head, wrist, flip, size); if (rigid) dir = want; root.localScale = Vector3.one * size; dir = dir == Vector3.zero ? want : Vector3.Slerp(dir, want, 1f - Mathf.Exp(-Clock.Delta * 18f)).normalized;
            var up = Vector3.ProjectOnPlane(wrist.up, dir).normalized; if (up == Vector3.zero) up = Vector3.up;
            root.SetPositionAndRotation(wrist.position + (up * .055f - dir * .11f) * size, Quaternion.LookRotation(-up, Vector3.Cross(up, dir) * (flip ? 1 : -1)));
        }
        public void Dispose() { Idle(true); if (barM) UnityEngine.Object.Destroy(barM); if (root) UnityEngine.Object.Destroy(root.gameObject); }
    }

    /// <summary>
    /// Where the disk sits on the forearm: one setting for controllers and one for bare hands, neither touches the other. Set in the headset, kept on it.
    /// Once the user has fitted both so that they lie on top of each other, the difference goes into the headset (Headset.Disk) and one setting is enough again.
    /// </summary>
    [Serializable]
    public class ArmFit
    {
        [Serializable] public class Part { public Vector3 pos, rot; public float size = 1f; }
        /// <summary>The way the user has set it on the PICO 4 (Werkstatt~/duelldisk_pico.json).</summary>
        public static Part Standard => new Part { pos = new Vector3(-.02f, .09f, .01f), rot = new Vector3(30, 0, 0), size = Real };
        /// <summary>At this size a card on the disk is as large as a real one: 59 x 86 mm. This is what the page calls 100 %.</summary>
        public const float Real = .059f / .046f;
        public Part hand, controller;
        /// <summary>1: the values for bare hands are a fixed distance to the wrist. Those from before counted from an estimated forearm and were changed by accident, they are worth nothing any more.</summary>
        public int way; /// <summary>The standard these values were set against (Headset.Norm).</summary>
        public int norm;
        public Part Of(bool ctl) => ctl ? controller : hand;
        public static ArmFit Fresh() => new ArmFit { hand = Headset.Now.Disk(false), controller = Headset.Now.Disk(true), way = 2, norm = Headset.Now.Norm };
        public void Reset(bool ctl) { if (ctl) controller = Headset.Now.Disk(true); else hand = Headset.Now.Disk(false); }
        /// <summary>Goes up with every change.</summary>
        public static int Changes { get; private set; }
        public static float Deg(float a) => Mathf.DeltaAngle(0, a);
        /// <summary>Turns the disk about its own axis 0, 1 or 2. These three always stand upright on each other; adding to the angles of rot does not: with the first near 90 degrees the other two turn about the same axis.</summary>
        public static void Turn(Part p, int axis, float deg) { var a = Vector3.zero; a[axis] = 1; var e = (Quaternion.Euler(p.rot) * Quaternion.AngleAxis(deg, a)).eulerAngles; p.rot = new Vector3(Deg(e.x), Deg(e.y), Deg(e.z)); }
        /// <summary>The three turns as they are shown: first, second, third, each about the axis of the disk after the ones before. So the first may be anything without mixing up the other two.</summary>
        public static Vector3 Turns(Vector3 rot)
        {
            var m = Matrix4x4.Rotate(Quaternion.Euler(rot)); float y = Mathf.Asin(Mathf.Clamp(m.m02, -1, 1)); bool edge = Mathf.Abs(m.m02) > .99999f; float R(float a) => Mathf.Round(a * Mathf.Rad2Deg * 10) / 10 + 0f;
            return edge ? new Vector3(R(Mathf.Atan2(m.m21, m.m11)), R(y), 0) : new Vector3(R(Mathf.Atan2(-m.m12, m.m22)), R(y), R(Mathf.Atan2(-m.m01, m.m00)));
        }
        /// <summary>Along / across / height in millimetres, the three turns in degrees (Turns), the size.</summary>
        public static string Line(Part p) { var t = Turns(p.rot); float M(float v) => Mathf.Round(v * 1000) + 0f; return $"{M(p.pos.x):0} / {M(p.pos.y):0} / {M(-p.pos.z):0} mm   {t.x:0.#} / {t.y:0.#} / {t.z:0.#}°   {p.size * 100:0} %"; }
        /// <summary>The same as the player sees it: how far from the standard of this headset. The standard itself is 0 everywhere and 100 %. Kept and sent are always the whole values.</summary>
        public static Part Off(Part p, bool ctl) { var b = Headset.Now.Disk(ctl); var e = (Quaternion.Inverse(Quaternion.Euler(b.rot)) * Quaternion.Euler(p.rot)).eulerAngles; return new Part { pos = p.pos - b.pos, rot = new Vector3(Deg(e.x), Deg(e.y), Deg(e.z)), size = p.size / b.size }; }
        public static string Line(Part p, bool ctl) => Line(Off(p, ctl));
        static ArmFit now; static string FilePath => Path.Combine(Application.persistentDataPath, "disksitz.json"); static string OldPath => Path.Combine(Application.persistentDataPath, "disklage.json");
        [Serializable] class Old { public Part disk; }
        public static ArmFit Now
        {
            get
            {
                if (now != null) return now; now = Fresh();
                try
                {
                    // way 2: cards are as large as real ones; how the disk sits stays as a start
                    if (File.Exists(FilePath)) { now.way = 0; JsonUtility.FromJsonOverwrite(File.ReadAllText(FilePath), now); if (now.way < 1) now.Reset(false); if (now.way < 2) { now.way = 2; now.hand.size = Headset.Now.Disk(false).size; now.controller.size = Headset.Now.Disk(true).size; now.Save(); } if (now.norm < Headset.Now.Norm) { Debug.Log($"[Duell] Neuer Standard fuer die Disk, vorher Controller: {Line(now.controller)}   Hand: {Line(now.hand)}"); now = Fresh(); now.Save(); Settings.Now.foeLow = 99; Settings.Save(); } }
                    // up to version 1.0.16 there was one setting for both; it was made with controllers
                    else if (File.Exists(OldPath)) { var o = JsonUtility.FromJson<Old>(File.ReadAllText(OldPath)); if (o?.disk != null && o.disk.size > .1f) { if (Headset.Now.Norm == 0) now.controller = o.disk; now.Save(); } }
                }
                catch (Exception e) { Debug.LogWarning("[Duell] Armgeraet: " + e.Message); now = Fresh(); }
                return now;
            }
        }
        public void Save() { Changes++; Debug.Log($"[Duell] Disk, Controller: {Line(controller)}   Hand: {Line(hand)}"); try { File.WriteAllText(FilePath, JsonUtility.ToJson(this, true)); } catch (Exception e) { Debug.LogWarning("[Duell] Armgeraet: " + e.Message); } }
    }
}
