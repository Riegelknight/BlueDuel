using System;
using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Looking through cards that lie in a pile. Two ways:
    /// Look: for the other player their hand above as a small fan (known cards open, the rest from behind), beside the name their deck and extra deck with the number of cards on them. Then for both players the graveyard, banished cards below, each as a small stack in the darkened room. The one that is pointed at spreads into an arc, the other one closes again.
    /// Show: the cards of a question as one arc.
    /// Five cards stand side by side in the arc. The next few on each side move closer and closer together and pass over into a real stack: one sees that it goes on there, not how many cards there are.
    /// A swipe carries them over one by one, so that one side grows thin and the other thick.
    /// To be read, a card is gripped and comes along in the hand.
    /// </summary>
    public class PileView
    {
        const float Radius = .52f, Step = 10, Width = .085f, Low = 0, High = .035f, Under = -.11f, Top = .165f, FoeHigh = .012f, FoeUnder = -.132f, Few = .62f, Near = .44f, Far = .68f, Dark = .5f;
        const int Side = 2, Seen = 10; const float Gap = 2, Half = 4.7f, Tight = .55f;      // cards side by side on each side of the middle, how far out they have pictures, more room around the middle, half a card in degrees, how quickly they move together
        class Slot { public CardObj card; public float born; }
        class Row { public Loc kind; public List<Rec> cards; public float y, scroll, spread, a, shut; public TextMeshPro word; public readonly List<Transform> sheets = new List<Transform>(); public readonly Dictionary<int, Slot> slots = new Dictionary<int, Slot>(); public int Middle => cards.Count == 0 ? -1 : Mathf.Clamp(Mathf.RoundToInt(scroll), 0, cards.Count - 1); }
        readonly Rig rig; readonly ArmDevice arm; readonly Action<int> tapped; readonly List<Row> rows = new List<Row>(); readonly List<PokeButton> keys = new List<PokeButton>(); Row now; string owner = "";
        Func<int, Color?> rim; object token; Transform root; CardObj hold; readonly List<CardObj> decks = new List<CardObj>(); readonly List<TextMeshPro> deckWords = new List<TextMeshPro>(); TextMeshPro title, line; Vector3 source; float speed, dim, wantDim, open, dwell; int last = -1; Row over;
        bool grip, pinched, byGrab, holdHome; float gripAngle, gripScroll, travel, gripTime, holdIn, gripFar; int holdAt = -1; Quaternion holdGrip; int? glide;      // the card that was tapped comes to the middle

        /// <summary>5D's: the whole view lies low before the body (Cockpit). The closed piles stand side by side below, the one that is opened spreads above them.</summary>
        bool low; const float LowPile = 40, LowAsk = 36, Strip = -.115f; float down;
        void Lowly() { if (!low) return; Cockpit.Still = grip || holdAt >= 0; var s = Cockpit.Seat(down); root.SetPositionAndRotation(s.position, s.rotation); }
        /// <summary>Both piles of one player, not the cards of a question.</summary>
        public bool Two { get; private set; }
        public Loc Kind => now?.kind ?? Loc.None; public int Player { get; private set; } public bool Open => root; public int Count => now?.cards.Count ?? 0; /// <summary>The card that is chosen: the one in the middle of the arc. A card that is taken out to be read is that one at once, and stays it when it goes back.</summary>
        public int Middle => now == null ? -1 : holdAt >= 0 && holdAt < now.cards.Count ? holdAt : now.Middle; public float Scroll => now?.scroll ?? 0; public int MiddleUid => Middle < 0 ? -1 : now.cards[Middle].uid; public CardObj Hold => hold; /// <summary>The card that is out of the pile in the hand right now, or -1.</summary>
        public int HoldUid => root && holdAt >= 0 && !holdHome && now != null && holdAt < now.cards.Count ? now.cards[holdAt].uid : -1;
        public Vector3 On(float angle, float r) => root.TransformPoint(Arc(angle, r) + Vector3.up * (now?.y ?? Low));
        /// <summary>It was taken with the fist or the grip key, not between thumb and finger.</summary>
        public bool HoldGrab => byGrab;
        /// <summary>How many cards lie in the stacks at both ends of the open arc.</summary>
        public (int left, int right) Stacks => now == null ? (0, 0) : (Mathf.Max(0, Middle - Side), Mathf.Max(0, Count - 1 - Middle - Side));
        /// <summary>Where a pile stands.</summary>
        public Vector3 At(Loc kind) { var r = rows.Find(x => x.kind == kind); return root.TransformPoint(low && Two && r != null && r != now ? Arc(r.a, Radius) + Vector3.up * r.shut : Arc(0, Radius) + Vector3.up * (r?.y ?? Low)); }

        /// <param name="tapped">the card in the middle was touched</param>
        public PileView(Rig rig, ArmDevice arm, Action<int> tapped) { this.rig = rig; this.arm = arm; this.tapped = tapped; }

        /// <param name="token">the question the cards are for: the same one again keeps the place, only outlines and keys change</param>
        /// <param name="from">where the cards come from: the pile on the arm, or the other player</param>
        public void Show(Loc kind, int player, List<Rec> list, string name, string note, Vector3 from, Func<int, Color?> rim, object token, params (string text, Color color, Action act)[] more)
        {
            bool same = root && !Two && token != null && Equals(token, this.token); float keep = same ? holdAt >= 0 ? holdAt : Scroll : 0, was = open; down = LowAsk; Begin(player, from, rim, same); this.token = token; Two = false; if (same) open = was;
            now = new Row { kind = kind, cards = list, y = Low, spread = 1, scroll = keep }; rows.Add(now); Words(name, note, .13f);
            float w = .105f; for (int i = 0; i < more.Length; i++) { var k = more[i]; float a = (i - (more.Length - 1) / 2f) * 13; var b = new PokeButton(root, Arc(a, Radius - .05f) + Vector3.up * (Low - .105f), new Vector2(w, .034f), k.text, k.color, k.act, .0125f); b.root.localRotation = Quaternion.Euler(24, a, 0); keys.Add(b); }
        }
        /// <summary>The graveyard above, the banished cards below, beside the name how many cards are left in the deck. Of the other player also the hand, over the graveyard, and the extra deck on the other side of the name.</summary>
        /// <param name="first">spread at once; None = both stay closed until one is pointed at</param>
        public void Look_(int player, List<Rec> grave, List<Rec> banished, List<Rec> held, int left, int extra, string name, string note, Vector3 from, Func<int, Color?> rim, Loc first, string close, Action done)
        {
            down = LowPile; Begin(player, from, rim, false); token = null; Two = true; owner = name; bool foe = held != null && !low, his = held != null; if (his) rows.Add(new Row { kind = Loc.Hand, cards = held, y = Top }); rows.Add(new Row { kind = Loc.Grave, cards = grave, y = foe ? FoeHigh : High }); rows.Add(new Row { kind = Loc.Banish, cards = banished, y = foe ? FoeUnder : Under }); if (low) for (int i = 0; i < rows.Count; i++) { rows[i].y = High; rows[i].shut = Strip; rows[i].a = (i - (rows.Count - 1) / 2f) * 15; } float over_ = foe ? .295f : .165f; Words(name, note, over_);
            foreach (var r in rows) { if (low) { r.word = Look.Text(root, Arc(r.a, Radius) + Vector3.up * (Strip - .076f), new Vector2(.13f, .02f), .0135f, Named(r) + "  <b>" + r.cards.Count + "</b>", r.cards.Count > 0 ? Look.Paper : Look.Dim); r.word.transform.localRotation = Quaternion.Euler(0, r.a, 0); continue; } float side = r.kind == Loc.Hand ? Fan(r, r.cards.Count - 1) + 9.5f : 9.5f; r.word = Look.Text(root, Arc(side, Radius) + Vector3.up * r.y, new Vector2(.09f, .05f), .0135f, Named(r) + "\n<size=150%><b>" + r.cards.Count + "</b></size>", r.cards.Count > 0 ? Look.Paper : Look.Dim, TextAlignmentOptions.Left); r.word.transform.localRotation = Quaternion.Euler(0, side, 0); }
            const float a = -25; float y = foe ? .275f : .19f;      // over the arc at both sides of the name: nothing hides behind the disk there
            if (!his || !low) Heap(a, y, left, Txt.Of("deck")); if (foe) Heap(-a, y, extra, Txt.Of("extra"));
            var k = new PokeButton(root, Arc(foe ? 0 : -a, Radius) + Vector3.up * (foe ? -.232f : .16f), new Vector2(.09f, .034f), close, Look.Slate, done, .0125f); k.root.localRotation = Quaternion.Euler(foe ? 24 : 0, foe ? 0 : -a, 0); keys.Add(k); if (first != Loc.None) Spread(first);
        }
        /// <summary>A pile from behind, as thick as it is, with the number of its cards on it and its name below. An empty one: only the number.</summary>
        void Heap(float a, float y, int n, string name)
        {
            var q = Quaternion.Euler(0, a, 0); var at = Arc(a, Radius) + Vector3.up * y; const float w = .052f; for (int i = n == 0 ? 0 : 1 + Mathf.Min(4, n / 8); i > 0; i--) { var c = new CardObj(root, w, 0); c.root.localPosition = at + q * new Vector3((i - 1) * .0016f, (i - 1) * .0012f, (i - 1) * .0016f); c.root.localRotation = q; decks.Add(c); }
            TextMeshPro Word_(Vector3 p, float size, string s, Color color) { var t = Look.Text(root, p, new Vector2(.12f, .04f), size, s, color); t.fontStyle = FontStyles.Bold; t.transform.localRotation = q; deckWords.Add(t); return t; }
            var number = Word_(at + q * new Vector3(0, 0, -.004f), .034f, n.ToString(), n == 0 ? Look.Dim : Look.Paper); number.outlineWidth = .28f; number.outlineColor = Color.black; Word_(Arc(a, Radius) + Vector3.up * (y - .05f), .0135f, name, Look.Paper);
        }
        static string Named(Row r) => Txt.Of(r.kind == Loc.Banish ? "banished" : r.kind == Loc.Hand ? "hand" : "grave");
        /// <summary>Where a card of a hand stands while it is not opened, in degrees: side by side, a large hand closer together.</summary>
        static float Fan(Row r, int i) => (i - (r.cards.Count - 1) / 2f) * Mathf.Min(6.2f, 34f / Mathf.Max(1, r.cards.Count - 1));
        void Begin(int player, Vector3 from, Func<int, Color?> rim, bool same)
        {
            bool stays = root; if (stays) Clear(); Player = player; this.rim = rim; source = from; speed = dwell = 0; glide = null; last = -1; grip = false; over = null; wantDim = Dark; low = Cockpit.On; if (!same) open = 0;
            if (!stays) { var eye = rig.Cam.transform; root = new GameObject("Stapel ansehen").transform; var f = Vector3.ProjectOnPlane(eye.forward, Vector3.up); root.SetPositionAndRotation(eye.position + Vector3.down * .04f, Quaternion.LookRotation(f.sqrMagnitude < .001f ? Vector3.forward : f)); }
            Lowly(); if (same) return; Sfx.Play("draw", from); Fx.Ring(from, .2f, Look.Gold * 1.4f, .6f);
        }
        void Words(string name, string note, float y) { title = Look.Text(root, new Vector3(0, y, Radius), new Vector2(.6f, .03f), .021f, name, Look.Gold); title.fontStyle = FontStyles.Bold; line = Look.Text(root, new Vector3(0, y - .025f, Radius), new Vector2(.6f, .02f), .0125f, note, Look.Paper); }
        /// <summary>This pile opens, the other one closes.</summary>
        public void Spread(Loc kind)
        {
            var r = rows.Find(x => x.kind == kind); if (r == null || r == now) return; now = r; speed = 0; glide = null; last = -1; grip = false; if (Two) title.text = owner + "  ·  " + Named(r) + " (" + r.cards.Count + ")"; if (r.cards.Count > 0) { Sfx.Play("draw", root.TransformPoint(Arc(0, Radius) + Vector3.up * r.y)); rig.Buzz(.3f, .03f); }
        }
        /// <summary>A card is taken out: its uid, where it is, whether by a fist. True: the duel has it in the hand from now on, this view is closed.</summary>
        public Func<int, Pose, bool> lifted;
        /// <summary>This card stands in the middle.</summary>
        public void Seek(int uid) { int i = now == null ? -1 : now.cards.FindIndex(c => c.uid == uid); if (i >= 0) now.scroll = last = i; }
        /// <summary>Another word on one of the keys.</summary>
        public void Say(int key, string s) { if (key < keys.Count && keys[key].label && keys[key].label.text != s) keys[key].label.text = s; }
        public void Close() { if (!root) return; Clear(); root.gameObject.SetActive(false); UnityEngine.Object.Destroy(root.gameObject); root = null; wantDim = 0; Cockpit.Still = false; }
        void Clear()
        {
            void Gone(TextMeshPro t) { if (t) UnityEngine.Object.Destroy(t.gameObject); }
            foreach (var r in rows) { foreach (var s in r.slots.Values) s.card.Dispose(); r.slots.Clear(); foreach (var s in r.sheets) if (s) UnityEngine.Object.Destroy(s.gameObject); r.sheets.Clear(); Gone(r.word); } rows.Clear(); now = null; foreach (var d in decks) d.Dispose(); decks.Clear(); hold?.Dispose(); hold = null; holdAt = -1; foreach (var k in keys) if (k.root) { k.root.gameObject.SetActive(false); UnityEngine.Object.Destroy(k.root.gameObject); } keys.Clear();
            Gone(title); Gone(line); foreach (var w in deckWords) Gone(w); deckWords.Clear();
        }
        public void Dispose() { Close(); if (dim > 0) rig.Dim(0); dim = 0; }
        /// <summary>One card further (1) or back (-1), for the thumbstick.</summary>
        public void Turn(int by) { if (!root) return; if (now == null) { Spread((rows.Find(r => r.cards.Count > 0 && r.kind != Loc.Hand) ?? rows.Find(r => r.cards.Count > 0))?.kind ?? Loc.Grave); return; } if (now.cards.Count == 0) return; speed = 0; glide = null; now.scroll = Mathf.Clamp(Middle + by, 0, now.cards.Count - 1); }

        static Vector3 Arc(float angle, float r) => new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * r, 0, Mathf.Cos(angle * Mathf.Deg2Rad) * r);
        /// <summary>How far around the player a card stands that is so many cards away from the middle: evenly at first, then the steps get smaller, after five more cards they lie as good as on top of each other. A thick pile reaches no further to the side than a thin one.</summary>
        static float Turned(float far) { float x = far - Side; return Mathf.Min(far, Side) * Step + Mathf.Min(far, 1) * Gap + (x <= 0 ? 0 : Step * (1 - Mathf.Exp(-Tight * x)) / Tight + Mathf.Min(x * .05f, 1)); }
        static float Turned(Row r, int i) { float d = i - r.scroll; return Turned(Mathf.Abs(d)) * Mathf.Sign(d); }
        /// <summary>Where a card of the open pile stands, in degrees to the right of the middle.</summary>
        public float Angle(int i) => now == null ? 0 : Turned(now, i);
        /// <summary>How far to this side the cards reach, and a hand's breadth more.</summary>
        static bool Beside(Row r, float angle) => angle < Mathf.Max(38, Turned(r, r.cards.Count - 1) + 9) && angle > Mathf.Min(-38, Turned(r, 0) - 9);
        /// <summary>The place of a card that is d cards away from the middle.</summary>
        static Pose Spot(Row r, float d)
        {
            float far = Mathf.Abs(d), s = Mathf.Sign(d), near = Mathf.Clamp01(1 - far), a = Turned(far), deep = Mathf.Max(0, far - Side); var rot = Quaternion.Euler(14, a * s, 0);
            return new Pose(Arc(a * s, Radius - near * .03f) + Vector3.up * (r.y + near * .012f + Mathf.Sin(Time.time * 1.2f + d + r.scroll) * .002f * Mathf.Clamp01(Side + 1 - far)) + rot * new Vector3(0, 0, deep <= 0 ? 0 : (a - Side * Step - Gap) * Mathf.Deg2Rad * Width * .5f + Mathf.Min(deep * .0009f, .03f)), rot);      // on a ring the outer one would come through the one before it: each lies as much further back
        }
        /// <summary>The same card while the pile is closed: one behind the other, out to the left, the words stand at the right.</summary>
        Pose Shut(Row r, float d) { if (low && Two) { float m = Mathf.Abs(d); var q = Quaternion.Euler(0, r.a, 0); return new Pose(Arc(r.a, Radius) + Vector3.up * r.shut + q * new Vector3(-m * Mathf.Min(.0016f, .02f / Mathf.Max(1, r.cards.Count)), 0, m * .0009f), q * Quaternion.Euler(8, 0, 0)); } if (r.kind == Loc.Hand) { float i = d + r.scroll, a = Fan(r, 0) + (r.cards.Count < 2 ? 0 : i * (Fan(r, 1) - Fan(r, 0))); return new Pose(Arc(a, Radius) + Vector3.up * r.y - Quaternion.Euler(0, a, 0) * Vector3.forward * i * .0006f, Quaternion.Euler(8, a, 0)); } float far = Mathf.Abs(d); return new Pose(Arc(0, Radius) + new Vector3(-far * Mathf.Min(.0016f, .05f / Mathf.Max(1, r.cards.Count)), r.y, far * .0009f), Quaternion.Euler(8, 0, 0)); }
        static Pose Mix(Pose a, Pose b, float t) => new Pose(Vector3.Lerp(a.position, b.position, t), Quaternion.Slerp(a.rotation, b.rotation, t));
        public void Tick()
        {
            float dt = Clock.Delta; if (dim != wantDim) { dim = Mathf.MoveTowards(dim, wantDim, dt * 1.6f); rig.Dim(dim); } if (!root) return; Lowly(); open += dt; if (Two) Pointed(dt); Hand(dt); if (!root) return; int mid = Middle;
            var start = root.InverseTransformPoint(source); int fresh = 1;      // pictures are drawn one by one, otherwise a thick pile would make the view stumble
            foreach (var r in rows)
            {
                r.spread = Mathf.MoveTowards(r.spread, r == now ? 1 : 0, dt * 3.4f); float wide = Fx.Ease(r.spread); if (r.word) r.word.alpha = 1 - wide;
                float small = low && Two ? Mathf.Lerp(.8f, 1, wide) : r.kind == Loc.Hand && Two ? Mathf.Lerp(Few, 1, wide) : 1; int wide_ = r == now || r.kind == Loc.Hand && Two ? Seen : Side + 2, first = Mathf.Clamp(Mathf.RoundToInt(r.scroll), 0, Mathf.Max(0, r.cards.Count - 1)); foreach (int i in r.slots.Keys.Where(i => Mathf.Abs(i - r.scroll) > wide_ + 2).ToList()) { r.slots[i].card.Dispose(); r.slots.Remove(i); }
                for (int k = 0; k <= wide_ * 2; k++)
                {
                    int i = first + (k % 2 == 0 ? -k / 2 : k / 2 + 1); if (i < 0 || i >= r.cards.Count || r.slots.ContainsKey(i)) continue; float far = Mathf.Abs(i - r.scroll); if (far > Side + 2 && !CardFace.Has(r.cards[i].id) && fresh-- <= 0) break;
                    r.slots[i] = new Slot { card = new CardObj(root, Width, r.cards[i].id) { Dissolve = 1 }, born = open < .1f || far > Side + 1 ? .06f * Mathf.Min(far, Side + 2) : open - 1 };
                }
                foreach (var p in r.slots)
                {
                    var c = p.Value.card; float d = p.Key - r.scroll, near = Mathf.Clamp01(1 - Mathf.Abs(d)), come = Fx.Ease(Mathf.Clamp01((open - p.Value.born) * 1.9f)); var goal = Mix(Shut(r, d), Spot(r, d), wide);
                    c.root.localPosition = Vector3.Lerp(start, goal.position, come) + Vector3.up * Mathf.Sin(come * Mathf.PI) * .12f; c.root.localRotation = Quaternion.Slerp(Quaternion.Euler(60, 0, 0), goal.rotation, come); c.root.localScale = Vector3.one * Width * small * Mathf.Lerp(.55f, 1 + near * .3f * wide, come);
                    c.Dissolve = come < .02f || r == now && p.Key == holdAt ? 1 : 0; if (c.Dissolve <= 0) c.Rim(rim(r.cards[p.Key].uid) ?? (r == now && p.Key == mid || r == over && r != now && (near > .5f || r.kind == Loc.Hand) ? Look.Gold : (Color?)null));
                }
                // what has no picture yet, or lies too far out for one: a bare card
                while (r.sheets.Count < r.cards.Count) r.sheets.Add(CardObj.Sheet(root, r.sheets.Count % 2 == 0));
                for (int i = 0; i < r.sheets.Count; i++)
                {
                    float d = i - r.scroll, come = Fx.Ease(Mathf.Clamp01((open - .06f * (Side + 2)) * 1.9f)); var s = r.sheets[i]; bool on = come > .02f && !r.slots.ContainsKey(i); if (s.gameObject.activeSelf != on) s.gameObject.SetActive(on); if (!on) continue;
                    var goal = Mix(Shut(r, d), Spot(r, d), wide); s.localPosition = Vector3.Lerp(start, goal.position, come) + Vector3.up * Mathf.Sin(come * Mathf.PI) * .12f; s.localRotation = Quaternion.Slerp(Quaternion.Euler(60, 0, 0), goal.rotation, come); s.localScale = Vector3.one * Width * small * Mathf.Lerp(.55f, 1, come);
                }
            }
            if (mid != last) { if (last >= 0) Sfx.Play("tap", On(0, Radius)); last = mid; }
            Held(dt);
        }
        /// <summary>A card that was gripped: it comes along in the hand to be read from close up, and goes back to its place when the hand opens.</summary>
        void Held(float dt)
        {
            if (holdAt < 0) return; if (now == null || holdAt >= now.cards.Count) { hold?.Dispose(); hold = null; holdAt = -1; return; } if (!holdHome && !(byGrab ? rig.RightGrab : rig.RightPinch)) { holdHome = true; Sfx.Play("draw", hold.root.position); }
            now.scroll = Mathf.Lerp(now.scroll, holdAt, 1 - Mathf.Exp(-dt * 14)); holdIn = Mathf.MoveTowards(holdIn, holdHome ? 0 : 1, dt / .22f); float e = Fx.Ease(holdIn), w = Mathf.Lerp(Width, .15f, e); var home = root.TransformPoint(Spot(now, holdAt - now.scroll).position); var turn = rig.Hand * holdGrip; var hand = rig.RightPinchPos + turn * Vector3.up * (w * CardObj.Ratio * .55f);
            hold.root.position = Vector3.Lerp(home, hand, e); hold.root.rotation = Quaternion.Slerp(root.rotation, turn, e);      // stuck to the hand, as every card
            hold.root.localScale = Vector3.one * w; hold.Rim(rim(now.cards[holdAt].uid) ?? (Two ? Look.Mint : Look.Gold)); if (holdHome && holdIn <= 0) { now.scroll = holdAt; hold.Dispose(); hold = null; holdAt = -1; }
        }
        void Take(int i, bool grab) { grip = false; speed = 0; glide = null; if (i < 0 || i >= Count || now.cards[i].id == 0) return; { var c = now.slots.TryGetValue(i, out var s) ? s.card.root : root; if (lifted != null && lifted(now.cards[i].uid, new Pose(c == root ? On(0, Radius) : c.position, c.rotation))) return; } holdAt = i; holdHome = false; holdIn = 0; byGrab = grab; holdGrip = Quaternion.Inverse(rig.Hand) * Quaternion.LookRotation(rig.RightPinchPos + rig.Cam.transform.up * (.15f * CardObj.Ratio * .55f) - rig.Cam.transform.position); hold = new CardObj(root, Width, now.cards[i].id, true); Sfx.Play("magic", hold.root.position); rig.Buzz(.4f, .04f); }

        /// <summary>Where the controller points on a ring around the player, seen from the ring; null with bare hands.</summary>
        public static Vector3? Reach(Rig rig, Transform root, float radius) => rig.Beam is Ray y ? Reach(y, root, radius) : null;
        static Vector3? Reach(Ray y, Transform root, float radius)
        {
            var o = root.InverseTransformPoint(y.origin); var d = root.InverseTransformDirection(y.direction); float a = d.x * d.x + d.z * d.z, b = o.x * d.x + o.z * d.z, c = o.x * o.x + o.z * o.z - radius * radius, q = b * b - a * c; if (a < 1e-4f || q < 0) return null; return o + d * ((-b + Mathf.Sqrt(q)) / a);
        }
        /// <summary>Which of the stacks is meant: touched it opens at once, pointed at after a blink.</summary>
        void Pointed(float dt)
        {
            over = null; if (grip || holdAt >= 0 || !rig.RightTracked || open < .5f) { dwell = 0; return; } var eye = rig.Cam.transform.position; var tip = root.InverseTransformPoint(rig.RightTip); float r = new Vector2(tip.x, tip.z).magnitude; bool touch = rig.Pokes && r > Near && r < Far && arm.ZoneAt(rig.RightTip, out _, .035f) == Zone.None;
            var p = touch ? tip : rig.Beam.HasValue ? Reach(rig, root, Radius) : Vector3.Distance(eye, rig.RightTip) > .3f ? Reach(new Ray(eye, rig.RightTip - eye), root, Radius) : null; if (!p.HasValue || PokeButton.Aimed != null) { dwell = 0; return; }      // the bare finger as seen from the eye
            if (low) { float at = Mathf.Atan2(p.Value.x, p.Value.z) * Mathf.Rad2Deg; foreach (var x in rows) if (x == now ? Mathf.Abs(p.Value.y - x.y) < .066f && Beside(x, at) : Mathf.Abs(p.Value.y - x.shut) < .062f && Mathf.Abs(at - x.a) < 7.4f) over = x; }
            else foreach (var x in rows) if (Mathf.Abs(p.Value.y - x.y) < .066f && (x == now ? Beside(x, Mathf.Atan2(p.Value.x, p.Value.z) * Mathf.Rad2Deg) : Mathf.Abs(Mathf.Atan2(p.Value.x, p.Value.z) * Mathf.Rad2Deg) < (x.kind == Loc.Hand ? Mathf.Max(13, Fan(x, x.cards.Count - 1) + 4) : 13))) over = x;
            if (over == null || over == now) { dwell = 0; return; } dwell += dt; if (touch || rig.RightPinchDown || dwell > .16f) { dwell = 0; Spread(over.kind); }
        }
        /// <summary>The card one sees at this angle: from the middle outwards the first one that reaches that far. Beside the cards: a number that does not exist.</summary>
        int Under_(float scroll, float angle)
        {
            int s = angle < 0 ? -1 : 1, i = Mathf.RoundToInt(scroll); for (; i >= 0 && i < now.cards.Count; i += s) { float d = (i - scroll) * s; if (angle * s < Turned(Mathf.Abs(d)) * Mathf.Sign(d) + Half + .3f) return i; } return i;
        }
        void Hand(float dt)
        {
            if (rig.Stick(0) != 0 && !grip && holdAt < 0) Turn(rig.Stick(0)); int n = Count; if (n == 0 || holdAt >= 0) return; float y = now.y, up = .08f; var p = root.InverseTransformPoint(rig.RightTip); var ray = Reach(rig, root, Radius); float r = new Vector2(p.x, p.z).magnitude, a = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg; bool onArm = arm.ZoneAt(rig.RightTip, out _, .035f) != Zone.None;
            bool touch = rig.Pokes && rig.RightTracked && !onArm && r > Near && r < Far && p.y > y - .075f && p.y < y + up && Beside(now, a), far = rig.RightTracked && rig.RightPinch && !onArm && PokeButton.Aimed == null; if (ray.HasValue && !(grip ? !pinched : touch)) { p = ray.Value; a = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg; if (!grip && Mathf.Abs(p.y - y) > (Two ? .08f : .15f)) far = false; }
            // a fist on a card, or the grip key while pointing at it, takes it out
            if (rig.RightGrabDown && open > .5f && now.spread > .7f && !onArm && (touch || ray.HasValue && Mathf.Abs(p.y - y) < .08f || !ray.HasValue && rig.RightTracked)) { Take(touch || ray.HasValue ? Under_(now.scroll, a) : Middle, true); return; }
            if (!grip)
            {
                if (open > .5f && now.spread > .7f && (touch || far && rig.RightPinchDown)) { glide = null; grip = true; pinched = !touch; gripAngle = a; gripScroll = now.scroll; travel = 0; gripTime = Clock.Now; gripFar = r; speed = 0; return; }
                // rolls on after a swipe and settles on a card
                if (glide is int to) { now.scroll = Mathf.Lerp(now.scroll, to, 1 - Mathf.Exp(-dt * 9)); if (Mathf.Abs(now.scroll - to) < .3f) glide = null; return; }
                now.scroll += speed * dt; speed *= Mathf.Exp(-dt * 3); float goal = Mathf.Clamp(Mathf.Round(now.scroll), 0, n - 1); if (Mathf.Abs(speed) < 1.4f || now.scroll < 0 || now.scroll > n - 1) { speed = Mathf.MoveTowards(speed, 0, dt * 18); now.scroll = Mathf.Lerp(now.scroll, goal, 1 - Mathf.Exp(-dt * 12)); } return;
            }
            int under = pinched && !ray.HasValue ? Middle : Under_(gripScroll, gripAngle);
            // held between thumb and finger and kept still, or drawn towards oneself: it comes along
            if (rig.RightPinch && travel <= 3 && (Clock.Now - gripTime > .3f || gripFar - r > .035f)) { Take(under, false); return; }
            if (pinched ? far : touch) { float move = a - gripAngle, was = now.scroll; travel = Mathf.Max(travel, Mathf.Abs(move)); if (travel > 3) { now.scroll = Mathf.Clamp(gripScroll - move / Step * (pinched && !ray.HasValue ? 1.8f : 1.2f), -.4f, n - .6f); speed = Mathf.Lerp(speed, (now.scroll - was) / Mathf.Max(dt, .001f), .35f); } return; }
            grip = false; float fast = Mathf.Clamp(6 + n * .3f, 8, 18); speed = Mathf.Clamp(speed, -fast, fast);      // a thick stack runs further
            if (travel > 3 || Clock.Now - gripTime > 1) return; speed = 0;
            if (under < 0 || under >= n) return; if (under != Middle) { glide = under; return; } tapped(now.cards[under].uid);
        }
    }
}
