using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Duell
{
    // Shows with small figures that act: the captain of the army, the thinker with his cards, the dancing Ojamas, the kneeling samurai, the green one with his red spirit, the city of the future.
    public static partial class Shows
    {
        static bool Modelled(int id) => Library.ModelIds.Contains(id);
        static IEnumerator Until(Func<bool> done, float most) { for (float t = 0; t < most && !done(); t += Time.deltaTime) yield return null; }

        // ================================================================== Reinforcement of the Army
        const int Hauptmann = 2460565; const float Soldier = .068f;
        /// <summary>The choice is made: the card in the disk begins to glow, and the captain gets ready. His own model if there is one among the user's files, otherwise the small figure made after the card.</summary>
        static IEnumerator Captain(Stage s)
        {
            var disk = s.view.Disk(s.cast.player); s.spot = s.L(s.view.PilePoint(s.cast.player, Zone.Deck)); if (disk == null) yield break; s.power = 20;
            if (Modelled(Hauptmann)) s.group = s.Figure(Hauptmann, Vector3.zero, 1, x => { s.little = x; x.Dissolve = 1; x.pose = k => { var d = V(0, -Mathf.Cos(s.power * Mathf.Deg2Rad), Mathf.Sin(s.power * Mathf.Deg2Rad)); k.Bend(1, d, d); k.Point(1, k.transform.TransformDirection(d)); }; });
            else { s.group = s.Group("Hauptmann", Vector3.zero); s.group.localScale = Vector3.one * Soldier / s.U; s.a = s.Part("hauptmann", Vector3.zero, 1, 0, null, s.group); s.b = s.Part("hauptmannarm", V(-.165f, .73f, 0), 1, 0, null, s.a.t); s.a.Dissolve = s.b.Dissolve = 1; }
            var at = SpellSeat(s, disk); s.Sound("charge", s.L(at)); Fx.Burst(at, Gold, 12, .12f, .005f, .02f, .6f); yield return s.Wait(.15f);
        }
        static Vector3 SpellSeat(Stage s, ArmDevice disk) { var k = s.Card; return k && k.rec.loc == Rules.Loc.Sp && k.rec.seq < 5 ? disk.Point(Zone.Spell, k.rec.seq) : disk.Point(Zone.Spell, 2); }
        /// <summary>As tall as a finger he climbs out of the spell card in the disk, lifts his sword, runs over to the real deck, leaps onto it and drives the blade in; the card springs out of the open end.</summary>
        static IEnumerator Storm(Stage s, int player)
        {
            var disk = s.view.Disk(player); var g = s.group; if (disk == null || !g) yield break; if (s.a == null) { yield return Until(() => s.little, 3); if (!s.little) yield break; g.localScale *= Soldier / Mathf.Max(.001f, s.little.Height * s.U); }
            float along = 0, up = -1.05f, tilt = 0; bool here = true, own = player == s.view.me; var m = s.little; Vector3 Top() => disk.Point(Zone.Deck) + disk.Out * (disk.Thick * disk.Scale); void Fade(float d) { if (s.a != null) { s.a.Dissolve = d; s.b.Dissolve = d; } else if (m) m.Dissolve = d; } void Floor(float y) { if (s.a != null) { s.a.Floor(y); s.b.Floor(y); } else if (m) m.Floor(y); }
            // he goes along with the arm, whatever it does
            IEnumerator Follow() { while (here && g) { Vector3 a = SpellSeat(s, disk), b = Top(), n = disk.Out, way = Vector3.ProjectOnPlane(b - a, n); if (way.sqrMagnitude > 1e-8f) { g.position = Vector3.LerpUnclamped(a, b, along) + n * (.002f + up * (up < 0 ? Soldier : 1)); g.rotation = Quaternion.LookRotation(m ? way : -way, n) * Quaternion.Euler(m ? tilt : -tilt, 0, 0); if (s.b != null && s.b.Alive) s.b.t.localRotation = Quaternion.Euler(s.power, 0, 0); } yield return null; } }
            var seat = SpellSeat(s, disk); s.Go(Follow()); yield return null; if (disk.Out.y > .6f) Floor(seat.y); s.Sound("horn", s.L(seat)); Fx.Burst(seat, Gold, 26, .2f, .006f, .025f, .8f); Fx.Ring(seat + disk.Out * .004f, .07f, Gold, .4f, disk.Out); Fade(0);
            yield return s.Over(.55f, t => { up = -1.05f * (1 - Stage.Ease(t)); s.power = Mathf.Lerp(20, 178, Stage.Ease(Mathf.Clamp01(t * 1.6f - .6f))); }); up = 0; Floor(-1000);
            s.Sound(Txt.German ? "cry.de" : "cry.en", s.L(seat)); Fx.Burst(seat + disk.Out * Soldier * 1.5f, Light, 10, .1f, .004f, .01f); yield return s.Over(.42f, t => tilt = Mathf.Sin(t * 12) * 3 * (1 - t));
            // three strides, high enough to clear the screen in between, then the leap
            for (int i = 0; i < 3; i++) { float a = i * .27f, b = a + .27f; s.Sound("tap", s.L(g.position)); yield return s.Over(.19f, t => { along = Mathf.Lerp(a, b, t); up = Mathf.Sin(t * Mathf.PI) * (i == 1 ? .03f : .02f) + .012f * Mathf.Sin(along * Mathf.PI); tilt = 12; s.power = 150 + 12 * Mathf.Sin(t * 6.28f); }); }
            s.Sound("wind", s.L(g.position)); yield return s.Over(.24f, t => { along = Mathf.Lerp(.81f, 1, t); up = Mathf.Lerp(.007f, .055f, Mathf.Sin(t * Mathf.PI / 2)); tilt = 12 * (1 - t) - 8 * t; s.power = Mathf.Lerp(155, 190, t); });
            yield return s.Over(.1f, t => { up = .055f * (1 - t * t); tilt = Mathf.Lerp(-8, 14, t); s.power = Mathf.Lerp(190, 8, t); }); up = 0; tilt = 14; s.power = 8;
            var hit = Top(); s.Sound("slash", s.L(hit)); s.Sound("hit", s.L(hit)); if (own) s.view.Rumble(.8f, .12f); Fx.Burst(hit, Gold, 45, .35f, .006f, .012f, .9f); Fx.Ring(hit + disk.Out * .003f, .09f, Gold, .35f, disk.Out); Fx.Beam(hit, hit + disk.Out * .16f, .008f, Gold, .35f);
            // the chosen card, still face down, out of the open end of the tray and up
            var size = ArmDevice.CardSize * disk.Scale; var card = s.Mini(0, Vector3.zero, size.x / s.U); card.EdgeColor(Gold); yield return s.Over(.34f, t =>
            {
                if (!card.root) return; Vector3 n = disk.Out, way = Vector3.ProjectOnPlane(disk.Point(Zone.Deck) - disk.Point(Zone.Grave), n).normalized; float e = Stage.Ease(Mathf.Clamp01(t * 1.7f)), h = Stage.Ease(Mathf.Clamp01(t * 2 - 1)); card.root.position = disk.Point(Zone.Deck) + n * (disk.Thick * disk.Scale * .5f + h * .07f) + way * size.y * (.95f * e + .2f * h); card.root.rotation = Quaternion.AngleAxis(-30 * h, disk.Rot(Zone.Deck) * Vector3.right) * disk.Rot(Zone.Deck); card.Glow(Gold, .5f * Mathf.Sin(t * 3.14f));
            });
            if (card.root) s.spot = s.L(card.root.position); card.Dissolve = 1; Fx.Burst(s.W(s.spot), Gold, 14, .2f, .005f, .02f, .4f); s.power = 8; s.waits = false; s.Go(Salute());
            // his work is done: the blade out of the deck, once up into the air, and he is light again
            IEnumerator Salute() { yield return s.Over(.3f, t => { s.power = Mathf.Lerp(8, 178, Stage.Ease(t)); tilt = 14 * (1 - t); }); yield return s.Wait(.35f); if (g) Fx.Burst(g.position + disk.Out * Soldier * .5f, Gold, 24, .14f, .005f, .02f, .8f); yield return s.Over(.35f, t => { Fade(t); up = .02f * t * t; }); here = false; }
        }
        /// <summary>The curtain waits for the last greeting.</summary>
        static IEnumerator Marched(Stage s) => Until(() => s.a != null ? !s.a.Alive || s.a.Dissolve > .98f : !s.little || s.little.Dissolve > .98f, 1.3f);

        // ================================================================== Reasoning
        /// <summary>The man with the turban on the duel disk: he stands between the deck and the graveyard and carries card by card over.</summary>
        class Dealer
        {
            public ArmDevice disk; public float along, up = -1.05f, arm = 10, turn, tilt; public CardObj card; public int n; public readonly List<CardObj> laid = new List<CardObj>(); public Func<(Vector3 p, Quaternion q)> hold;
            Vector3 Deck => disk.Point(Zone.Deck); Vector3 Grave => disk.Point(Zone.Grave);
            /// <summary>His place in the gap between the two piles.</summary>
            public Vector3 Post => Vector3.Lerp(Deck, Grave, .57f);
            /// <summary>0 = he looks at the deck, 90 = at his player, 180 = at the graveyard.</summary>
            public Vector3 Way(float deg) { float a = deg * Mathf.Deg2Rad; return Vector3.ProjectOnPlane(Deck - Grave, disk.Out).normalized * Mathf.Cos(a) - disk.Rot(Zone.Grave) * Vector3.up * Mathf.Sin(a); }
            public (Vector3, Quaternion) OnDeck => (Deck + disk.Out * (disk.Thick * disk.Scale + .001f), disk.Rot(Zone.Deck) * Quaternion.Euler(0, 180, 0));
            public (Vector3, Quaternion) InHand => (Post + Way(turn) * .05f + disk.Out * .04f, disk.Rot(Zone.Grave) * Quaternion.Euler(-38, 0, 0));
            public (Vector3, Quaternion) OnGrave(int i) => (Grave + disk.Out * (.0012f + i * .0004f), disk.Rot(Zone.Grave));
            public static (Vector3, Quaternion) Mix((Vector3 p, Quaternion q) a, (Vector3 p, Quaternion q) b, float t) => (Vector3.Lerp(a.p, b.p, t), Quaternion.Slerp(a.q, b.q, t));
        }
        static IEnumerator Thinker(Stage s)
        {
            var disk = s.view.Disk(s.cast.player); if (disk == null) yield break; var d = new Dealer { disk = disk }; s.own = d; var g = s.group = s.Group("Denker", Vector3.zero); g.localScale = Vector3.one * Soldier / s.U; var m = s.a = s.Part("denker", Vector3.zero, 1, 0, null, g); var arm = s.b = s.Part("denkerarm", V(-.15f, .72f, 0), 1, 0, null, m.t); var seat = SpellSeat(s, disk);
            // he and his cards go along with the arm, whatever it does
            s.Always(_ =>
            {
                if (!g || !m.Alive) return; Vector3 a = SpellSeat(s, disk), b = d.Post, n = disk.Out, way = Vector3.ProjectOnPlane(b - a, n), look = Vector3.Slerp(way.normalized, d.Way(d.turn), d.along * 4 - 3); g.position = Vector3.Lerp(a, b, d.along) + n * (.002f + d.up * (d.up < 0 ? Soldier : 1)); if (look.sqrMagnitude > 1e-6f) g.rotation = Quaternion.LookRotation(-look, n) * Quaternion.Euler(-d.tilt, 0, 0); arm.t.localRotation = Quaternion.Euler(d.arm, 0, 0);
                if (d.card != null && d.card.root && d.hold != null) { var (p, q) = d.hold(); d.card.root.SetPositionAndRotation(p, q); } for (int i = 0; i < d.laid.Count; i++) if (d.laid[i].root) { var (p, q) = d.OnGrave(i); d.laid[i].root.SetPositionAndRotation(p, q); }
            });
            if (disk.Out.y > .6f) { m.Floor(seat.y); arm.Floor(seat.y); } s.Sound("ghost", s.L(seat)); Fx.Burst(seat, Gold, 22, .18f, .006f, .025f, .7f); Fx.Ring(seat + disk.Out * .004f, .07f, Gold, .4f, disk.Out); yield return s.Over(.5f, t => d.up = -1.05f * (1 - Stage.Ease(t))); d.up = 0; m.Floor(-1000); arm.Floor(-1000);
            m.Play("walk", true, 1.6f); for (int i = 0; i < 3; i++) { float a = i / 3f, b = (i + 1) / 3f; s.Sound("tap", s.L(g.position)); yield return s.Over(.18f, t => { d.along = Mathf.Lerp(a, b, t); d.up = Mathf.Sin(t * Mathf.PI) * .016f; d.tilt = 8 * (1 - (i == 2 ? t : 0)); d.arm = 10 + 25 * Mathf.Sin(t * 6.28f); }); } d.along = 1; d.up = d.tilt = 0; d.arm = 25; m.Play("idle", true);
        }
        /// <summary>One card: off the deck, open in his hand for a moment, and onto the graveyard as soon as the next one is due. The more there are, the faster he gets.</summary>
        static IEnumerator Dealt(Stage s, int id)
        {
            if (!(s.own is Dealer d)) yield break; if (d.card != null) yield return Lay(s, d); float quick = Quick(d); d.n++; float from = d.turn; if (from > 1) yield return s.Over(.13f / quick, t => { d.turn = Mathf.Lerp(from, 0, Stage.Ease(t)); d.arm = Mathf.Lerp(25, 70, t); });
            var c = d.card = s.Mini(id, Vector3.zero, ArmDevice.CardSize.x * d.disk.Scale * .9f / s.U); c.EdgeColor(Gold); d.hold = () => d.OnDeck; s.Sound("draw", s.L(d.OnDeck.Item1)); float e = 0; d.hold = () => Dealer.Mix(d.OnDeck, d.InHand, e); yield return s.Over(.24f / quick, t => { e = Stage.Ease(t); d.turn = Aside * Stage.Ease(Mathf.Clamp01(t * 1.5f - .5f)); d.arm = 70 + 20 * t; d.tilt = 10 * Mathf.Sin(t * 3.14f); });
            d.tilt = 0; d.hold = () => d.InHand; s.spot = s.L(d.InHand.Item1); yield return s.Wait(.26f / quick);
        }
        /// <summary>He holds the card beside him over the deck, so it does not hide him.</summary>
        const float Aside = 28;
        static float Quick(Dealer d) => Mathf.Min(4, 1 + d.n * .12f);
        static IEnumerator Lay(Stage s, Dealer d)
        {
            var c = d.card; int i = d.laid.Count; float quick = Quick(d), e = 0, a = d.turn; d.hold = () => Dealer.Mix(d.InHand, d.OnGrave(i), e); yield return s.Over(.2f / quick, t => { e = t * t; d.turn = Mathf.Lerp(a, 180, Stage.Ease(t)); d.arm = 90 - 25 * t; d.tilt = 12 * Mathf.Sin(t * 3.14f); }); d.tilt = 0; d.card = null; d.laid.Add(c); var at = d.OnGrave(i).Item1; s.Sound("place", s.L(at)); Fx.Burst(at, Gold, 5, .08f, .004f, .012f, .3f);
        }
        /// <summary>This card is in his hand or already lies on the graveyard.</summary>
        public static bool Dealing(Stage s, int id) => s.own is Dealer d && (d.card != null && d.card.id == id || d.laid.Any(c => c.id == id));
        /// <summary>Now the rules put it there as well: from here on the graveyard of the disk shows it.</summary>
        public static IEnumerator Buried(Stage s, int id)
        {
            var d = (Dealer)s.own; if (!d.laid.Any(c => c.id == id)) yield return Lay(s, d); var k = d.laid.First(c => c.id == id); d.laid.Remove(k); s.After(.05f, () => k.Dissolve = 1);
        }
        /// <summary>The monster he holds flies out of his hand to its place on the field.</summary>
        static IEnumerator FromDealer(Stage s, FieldCard k)
        {
            if (s.own is Dealer d && d.card != null) { var c = d.card; d.card = null; var from = s.L(c.root.position); var turn = c.root.localRotation; float w = c.root.localScale.x; var to = s.Foot(k) + Up * .12f; s.Sound("whoosh", from); Fx.Burst(c.root.position, Gold, 16, .15f, .005f, .02f, .5f); s.Go(s.Over(.3f, t => { d.arm = 90 + 70 * Mathf.Sin(t * 1.57f); })); yield return s.Over(.42f, t => { if (!c.root) return; float e = Stage.Ease(t); c.root.localPosition = Vector3.Lerp(from, to, e) + Up * Mathf.Sin(t * 3.14f) * .3f; c.root.localRotation = Quaternion.Slerp(turn, s.ToEye(to), t); c.root.localScale = Vector3.one * Mathf.Lerp(w, .26f, e); }); c.Dissolve = 1; }
            s.Go(k.Settle()); while (!k.Settled) yield return null;
        }
        /// <summary>His work is done: a bow to his player, and he is light again.</summary>
        static IEnumerator Bow(Stage s) { if (!(s.own is Dealer d) || s.a == null || !s.a.Alive) yield break; if (d.card != null) yield return Lay(s, d); float a = d.turn; yield return s.Over(.2f, t => { d.turn = Mathf.Lerp(a, 90, t); d.arm = Mathf.Lerp(65, 20, t); }); yield return s.Over(.35f, t => d.tilt = 24 * Mathf.Sin(t * 3.14f)); d.tilt = 0; Fx.Burst(s.group.position + d.disk.Out * Soldier * .5f, Gold, 20, .12f, .005f, .02f, .7f); }

        // ================================================================== Solidarity
        /// <summary>Five Ojamas pop out of the card one after another, make a circle, take each other by the hand and dance in a ring for as long as the card lies there.</summary>
        class Dancer { public Transform t; public Monster m; public Part body, left, right; public Vector3 place; public float hop, shoulder, wide; public Color skin; public bool In => m || body != null; }
        static readonly (int id, string part, string skin, float wide, float high)[] troupe = { (79335209, null, "6a6a94", 0, 0), (37132349, "ojamarot", "d2403a", .12f, .35f), (42941100, null, "e6cf7a", 0, 0), (64627453, "ojamablau", "4f97d6", .085f, .33f), (12482652, null, "58b08a", 0, 0) };
        static IEnumerator Ojamas(Stage s, bool fresh)
        {
            const float tall = .22f; float r = .185f; var ring = s.group = s.Group("Reigen", s.Home); var l = new List<Dancer>(); s.Dim(.25f); float join = 0, dance = 0, spin = 0;
            // green and black have real arms of their own and stand a little closer together
            float[] angle = { 0, 74, 148, 222, 296 };
            for (int i = 0; i < 5; i++)
            {
                var (id, part, skin, wide, high) = troupe[i]; var g = new Dancer { skin = Hex(skin), wide = wide * tall, shoulder = high * tall, hop = i }; l.Add(g); g.place = On(angle[i] * Mathf.Deg2Rad, r); g.t = new GameObject("Taenzer").transform; g.t.SetParent(ring, false); g.t.localScale = Vector3.zero; g.t.localRotation = Quaternion.LookRotation(-g.place);
                if (part == null || Modelled(id)) { var d = g; Transform f = null; void Fit() { if (f && d.m) f.localScale = Vector3.one * tall / Mathf.Max(.1f, d.m.Height); } f = s.Figure(id, Vector3.zero, 1, x => { d.m = x; d.t.localScale = Vector3.zero; Fit(); }); Fit(); /* a model already in memory is there before Figure returns */ f.SetParent(g.t, false); f.localPosition = Vector3.zero; f.localRotation = Quaternion.identity; }
                else { g.body = s.Part(part, Vector3.zero, tall, 180, null, g.t); g.left = s.Part("ojarm", V(-g.wide, g.shoulder, 0), tall * .5f, 0, g.skin, g.t); g.right = s.Part("ojarm", V(g.wide, g.shoulder, 0), tall * .5f, 0, g.skin, g.t); }
            }
            // the hands: a point between two neighbours; who has short arms of clay reaches for the real hand of the other
            Vector3 Mid(int a, int b) => ring.TransformPoint((l[a].t.localPosition + l[b].t.localPosition) * .5f * .97f + Up * (tall * .52f + (l[a].hop + l[b].hop) * 0));
            Vector3 Hold(int a, int b) { var p = Mid(a, b); if (l[a].body != null && l[b].m && l[b].m.Limber) return Vector3.Lerp(p, l[b].m.HandAt(Side(b, a)), .999f); if (l[b].body != null && l[a].m && l[a].m.Limber) return l[a].m.HandAt(Side(a, b)); return p; }
            int Side(int a, int b) => l[a].t.InverseTransformPoint(l[b].t.position).x >= 0 ? 1 : -1;
            for (int i = 0; i < 5; i++) { int me = i, before = (i + 4) % 5, after = (i + 1) % 5; foreach (var q in new[] { me }) s.Go(Pose(q)); IEnumerator Pose(int k) { yield return Until(() => l[k].In, 6); if (l[k].m) l[k].m.pose = x => { x.Reach(Side(k, before), Mid(k, before), join); x.Reach(Side(k, after), Mid(k, after), join); }; } }
            void Arms(Dancer g, int k) { if (g.body == null || !g.body.Alive) return; int before = (k + 4) % 5, after = (k + 1) % 5; foreach (int n in new[] { before, after }) { int side = Side(k, n); var a = side < 0 ? g.left : g.right; var from = V(side * g.wide, g.shoulder, 0); var rest = from + V(side * .06f, -.07f, .02f); var to = Vector3.Lerp(rest, g.t.InverseTransformPoint(Hold(k, n)), join); var d = to - from; a.t.localPosition = from; a.t.localRotation = Quaternion.FromToRotation(Up, d); a.t.localScale = new Vector3(tall * .5f, Mathf.Max(.01f, d.magnitude), tall * .5f); } }
            s.Always(dt =>
            {
                if (!ring) return; spin += dt * 20 * dance; ring.localRotation = Quaternion.Euler(0, spin, 0); float beat = Time.time * 2.7f;
                for (int i = 0; i < 5; i++) { var g = l[i]; if (dance > 0) { g.t.localPosition = g.place + Up * Mathf.Abs(Mathf.Sin(beat + (i % 2) * 1.57f)) * .016f * dance; g.t.localRotation = Quaternion.LookRotation(-g.place) * Quaternion.Euler(0, 0, Mathf.Sin(beat + (i % 2) * 3.14f) * 4 * dance); } }
            });
            s.Go(Late()); IEnumerator Late() { while (!s.closing) { yield return new WaitForEndOfFrame(); for (int i = 0; i < 5; i++) Arms(l[i], i); } }
            IEnumerator Jump(Dancer g) { yield return Until(() => g.In, 1.2f); s.Sound("plop", s.Home); s.Sparks(s.Home + Up * .05f, g.skin * 1.5f, 8, .4f, .03f); yield return s.Over(.36f, t => { g.t.localScale = Vector3.one * Mathf.Max(.001f, Stage.Back(t)); g.t.localPosition = g.place * Stage.Ease(t) + Up * Mathf.Sin(t * 3.14f) * .2f; }); s.Sound("place", s.Home + g.place); }
            for (int i = 0; i < 5; i++) { s.Go(Jump(l[i])); yield return s.Wait(fresh ? .06f : .26f); } yield return s.Wait(.3f); s.Go(s.Over(.5f, t => join = Stage.Ease(t))); s.Sound("giggle", s.Home); s.Dim(0); yield return s.Wait(.2f); s.Go(s.Over(1.2f, t => dance = Stage.Ease(t))); s.Ring(s.Home, .4f, Gold, .5f);
        }

        // ================================================================== Six Samurai United
        /// <summary>One of the six, chosen by chance, kneels at a low table; over the table stands how many counters there are.</summary>
        static readonly (string helm, string skin)[] six = { ("helmhorn", "c4442c"), ("helmspitz", "e0b83a"), ("helmspitz", "3f78c8"), ("helmhaube", "c07a3a"), ("helmhaube", "6f8f3f"), ("helmhorn", "8a5ac8") };
        static IEnumerator TeaTime(Stage s, bool fresh)
        {
            const float size = .62f; var at = s.Home; var q = s.Facing(s.cast.player); var g = s.group = s.Group("Teestube", at); g.localRotation = q; if (!fresh) { s.Dim(.25f); s.Sound("bell", at); } var mat = s.Part("teetisch", Vector3.zero, size, 0, null, g); var seat = V(0, .035f, .14f) * size;
            // a model of one of the six from the player's own pack comes first, otherwise the built one in the colour of one of them
            var own = Library.All.Where(c => c.IsMonster && c.name.Contains("Six Samurai") && Modelled(c.id)).OrderBy(c => c.id).ToList(); int luck = Mathf.Abs(s.cast.uid * 31 + s.cast.def.id % 97); var who = s.Group("Samurai", Vector3.zero); who.SetParent(g, false); who.localPosition = seat;
            if (own.Count > 0) { Transform f = null; f = s.Figure(own[luck % own.Count].id, Vector3.zero, .5f, x => x.pose = k => { k.Kneel(); foreach (int side in new[] { 1, -1 }) k.Bend(side, V(.3f, -1, .45f), V(-.35f, -.55f, 1)); }); f.SetParent(who, false); f.localPosition = Vector3.zero; f.localRotation = Quaternion.Euler(0, 180, 0); }
            else { var (helm, skin) = six[luck % six.Length]; var c = Hex(skin, 1.1f); s.Part("samurai", Vector3.zero, size, 0, null, who); s.Part("samuraikl", Vector3.zero, size, 0, c, who); s.Part(helm, Vector3.zero, size, 0, c, who); }
            var holder = s.Group("Zahl", at + q * V(0, .86f, -.24f) * size); var text = Look.Text(holder, Vector3.zero, new Vector2(.4f, .3f), .2f, "0", Gold); var glow = s.Flat(Sheet.Circle, at + q * V(0, .203f, -.27f) * size, .1f, Gold, Gold, new Vector4(6, .5f, 0, 0)); s.Go(s.Open(glow, .6f)); int shown = -1; float pop = 1;
            s.Always(dt =>
            {
                var k = s.Card; if (!k || !holder) return; int n = k.rec.counters; if (n != shown) { if (n > shown && shown >= 0) { s.Sound("bell", holder.localPosition); s.Sparks(holder.localPosition, Gold, 24, .5f); s.Ring(holder.localPosition, .25f, Gold, .4f); } shown = n; text.text = n.ToString(); pop = 0; }
                pop = Mathf.MoveTowards(pop, 1, dt * 3); holder.localRotation = s.ToEye(holder.localPosition); holder.localScale = Vector3.one * Mathf.Max(.01f, Stage.Back(pop)) * (1 + .04f * Mathf.Sin(Time.time * 2)); if (who) who.localScale = new Vector3(1, 1 + .008f * Mathf.Sin(Time.time * 1.7f), 1);
            });
            s.Puff(at + Up * .05f, Hex("cfe8e0"), 6, .3f, .2f, .05f, .3f, 1f); yield return s.Over(.4f, t => g.localScale = Vector3.one * Mathf.Max(.01f, Stage.Back(t))); s.Dim(0);
        }

        // ================================================================== Ultimate Offering
        /// <summary>The green one stands on his card, quite relaxed.</summary>
        static IEnumerator Greenling(Stage s, bool fresh)
        {
            var at = s.Home; var g = s.a = s.Part("gruenling", at, .44f, s.Facing(s.cast.player)); g.Floor(s.Ground); if (!fresh) { s.Dim(.3f); s.Sound("burp", at); s.Puff(at + Up * .1f, Hex("8fc7a0"), 7, .3f, .2f, .08f, .3f, 1.1f); }
            var turn = g.t.localRotation; yield return s.Rise(g, .45f, 1.05f); s.Dim(0); s.Always(_ => { if (!g.Alive) return; float t = Time.time * 1.5f; g.t.localScale = new Vector3(1 + .012f * Mathf.Sin(t), 1 + .016f * Mathf.Sin(t + 1.2f), 1 + .02f * Mathf.Sin(t)) * g.size; g.t.localRotation = turn * Quaternion.Euler(0, Mathf.Sin(t * .35f) * 7, Mathf.Sin(t * .5f) * 1.5f); });
        }
        static readonly Color RedInk = Hex("ff3a2a", 1.3f);
        static Vector3 Head(Stage s) => s.Home + Up * .39f;
        /// <summary>The price is paid: the red spirit tears itself out of his head and shoulder and hovers over him, dripping.</summary>
        static IEnumerator RedOut(Stage s)
        {
            if (s.b != null && s.b.Alive) s.b.Dissolve = 1; var from = Head(s); var to = s.Home + V(-.17f, .5f, -s.Mine * .1f); var p = s.b = s.Part("rotgeist", from, .4f, s.Facing(s.cast.player)); p.Edge(RedInk).Glow(Fire, .03f); s.waits = true; s.Sound("ghost", from); s.Sparks(from, RedInk, 26, .6f, .05f); if (s.a != null && s.a.Alive) s.a.Glow(RedInk, .5f).Play("effect", false, 1.5f);
            for (int i = 0; i < 7; i++) s.Go(Drop1(s, from, Rnd(.05f, .1f)));
            yield return s.Over(.6f, t => { if (!p.Alive) return; float e = Stage.Ease(t); p.t.localPosition = Vector3.Lerp(from, to, e) + Up * Mathf.Sin(t * 3.14f) * .1f; p.t.localScale = new Vector3(e, .35f + e * .65f + Mathf.Sin(t * 3.14f) * .5f, e) * p.size * Mathf.Max(.05f, e); if (s.a != null && s.a.Alive) s.a.Glow(RedInk, .5f * (1 - t)); }); float next = 0;
            s.Always(dt => { if (!p.Alive || s.b != p || !s.waits) return; p.t.localPosition = to + Up * Mathf.Sin(Time.time * 2.6f) * .025f; if ((next -= dt) < 0) { next = Rnd(.25f, .6f); s.Go(Drop1(s, p.t.localPosition, .05f, true)); } });
        }
        static IEnumerator Drop1(Stage s, Vector3 at, float size, bool down = false) { var p = s.Part("tropfen", at, size); var v = down ? Vector3.zero : V(Rnd(-.6f, .6f), Rnd(.3f, 1f), Rnd(-.5f, .5f)); for (float t = 0; t < 1.4f && p.Alive; t += Time.deltaTime) { v += Vector3.down * 2.2f * Time.deltaTime; p.t.localPosition += v * Time.deltaTime; if (p.t.localPosition.y < .02f) { s.Ring(V(p.t.localPosition.x, .012f, p.t.localPosition.z), .07f, RedInk, .25f); break; } yield return null; } p.Kill(); }
        /// <summary>He dives to the chosen place, melts there into a red shape, and that shape becomes the monster.</summary>
        static IEnumerator RedBecomes(Stage s, FieldCard k)
        {
            var p = s.b; var at = s.Foot(k); if (p == null || !p.Alive) { yield return k.Settle(); yield break; } s.Sound("whoosh", p.t.localPosition); var from = p.t.localPosition; var a = p.t.localRotation; var way = at - from; way.y = 0; var b = way.sqrMagnitude < .001f ? a : Quaternion.LookRotation(-way.normalized); k.Edges(RedInk);
            yield return s.Over(.38f, t => { if (!p.Alive) return; float e = t * t * (3 - 2 * t); p.t.localPosition = Vector3.Lerp(from, at + Up * .05f, e) + Up * Mathf.Sin(t * 3.14f) * .25f; p.t.localRotation = Quaternion.Slerp(a, b, t * 3); if (UnityEngine.Random.value < .5f) s.Sparks(p.t.localPosition + Up * .2f, RedInk, 1, .15f, .05f); });
            s.Sound("plop", at); s.Ring(at + Up * .02f, .4f, RedInk, .45f); s.Sparks(at + Up * .2f, RedInk, 24, .7f, .05f); s.Go(k.Settle()); yield return s.Over(.55f, t => { if (!p.Alive) return; float w = Mathf.Sin(t * 22) * .12f * (1 - t); p.t.localScale = new Vector3(1 + w + t * .25f, 1 - w - t * .15f, 1 + w + t * .25f) * p.size; p.Glow(RedInk, t * .7f); p.Dissolve = Mathf.Clamp01(t * 1.7f - .6f); }); p.Kill(); yield return Until(() => k.Settled, 3); s.Dust(at, .28f, Hex("8a3028"));
        }
        /// <summary>No monster came: he creeps back into the green one.</summary>
        static IEnumerator RedBack(Stage s, int n, string what) { var p = s.b; if (p == null || !p.Alive) yield break; var from = p.t.localPosition; yield return s.Over(.6f, t => { if (!p.Alive) return; p.t.localPosition = Vector3.Lerp(from, Head(s), t); p.t.localScale = Vector3.one * p.size * Mathf.Max(.01f, 1 - t); }); p.Kill(); s.Sound("burp", Head(s)); }

        // ================================================================== Future Fusion
        /// <summary>A map of light opens on the ground; the city itself comes with the choices of the player.</summary>
        static IEnumerator Future(Stage s) { var at = s.Home; s.power = 0; s.Dim(.35f); s.Sound("gears", at); var r = s.Flat(Sheet.Circle, at, .5f, Sky, Gold, new Vector4(12, .35f, 0, 0)); s.Go(s.Open(r, .5f)); s.Ring(at + Up * .03f, .7f, Sky, .5f); yield return s.Wait(.3f); }
        static Vector3 Lot(Stage s, int i) { float[] x = { 0, -.19f, .19f, -.37f, .37f }; return s.Home + V(x[i % 5], 0, s.Mine * (.24f + (i / 5) * .17f - (i % 5 + 1) / 2 * .03f)); }
        static Vector3 Yard(Stage s, int i) => s.Home + V(i == 0 ? -.25f : .25f, 0, -s.Mine * .07f);
        static void Tower(Stage s, Vector3 at, float size, bool one, float time) { var p = s.Part(one ? "hochhaus1" : "hochhaus2", at, size, Rnd(-1, 1) > 0 ? 0 : 90); s.Sound("rock", at); s.Dust(at, .22f); s.Sparks(at + Up * .05f, Sky, 14, .8f); s.Go(Shot(s, p, time)); }
        static IEnumerator Shot(Stage s, Part p, float time) { var h = p.home; p.Floor(s.Ground); yield return s.Over(time, t => { if (p.Alive) p.t.localPosition = h + Up * p.size * 1.45f * (Stage.Back(t) - 1) * (t < 1 ? 1 : 0); }); s.Ring(V(h.x, .02f, h.z), .3f, Sky, .35f); }
        static void House(Stage s, int i) { var p = s.Part("haeuschen", Yard(s, i), .15f, s.Facing(s.cast.player)); if (i == 0) s.b = p; else s.c = p; s.Sound("plop", p.home); s.Go(s.Rise(p, .35f, .9f)); }
        /// <summary>pick: one more material, one more tower. tick: one more round, one more small house. grow: the time has come.</summary>
        static IEnumerator City(Stage s, int n, string what)
        {
            if (what == "pick") { int i = (int)s.power++; Tower(s, Lot(s, i), .3f - .025f * ((i + 1) / 2), i % 2 == 0, .32f); yield return s.Wait(.3f); }
            else if (what == "tick") { if (s.c == null) House(s, 1); yield return s.Wait(.4f); }
            else if (what == "grow")
            {
                s.Dim(.45f); s.Sound("power", s.Home); for (int i = 0; i < 2; i++) { var h = i == 0 ? s.b : s.c; var at = Yard(s, i); if (h != null && h.Alive) s.Go(s.Over(.25f, t => { if (!h.Alive) return; h.t.localScale = new Vector3(1 - t * .3f, 1 + t * 1.6f, 1 - t * .3f) * h.size; h.Dissolve = t; })); Tower(s, at, .5f, true, .4f); yield return s.Wait(.12f); }
                yield return s.Wait(.25f); var mid = s.Home; s.x = s.Pillar(mid, .13f, 1.5f, Light, .9f); s.y = s.Round(Sheet.Rays, mid + Up * .5f, .55f, s.ToEye(mid) * Vector3.back, Gold, Light, new Vector4(14, 1.2f, 0, 0)); s.Go(s.Open(s.x, .25f)); s.Go(s.Open(s.y, .3f)); for (int i = 0; i < 2; i++) for (int k = 0; k < 3; k++) s.Bolt(Yard(s, i) + Up * (.18f + k * .14f), mid + Up * (.25f + k * .1f), Sky, .06f, .5f); s.Sound("holy", mid); s.waits = true; yield return s.Wait(.35f);
            }
            else if (what == "back") Lights(s);
        }
        static void Lights(Stage s) { s.Dim(0); if (s.x != null) s.Go(s.Open(s.x, .5f, 0)); if (s.y != null) s.Go(s.Open(s.y, .5f, 0)); s.x = s.y = null; }
        /// <summary>Out of the light between the towers the fusion monster comes and goes to its place.</summary>
        static IEnumerator CityBirth(Stage s, FieldCard k) { s.Sparks(s.Home + Up * .4f, Light, 40, 1.1f); s.Ring(s.Home + Up * .4f, .8f, Light, .5f, Vector3.back); yield return Emerge(s, k, s.Home + Up * .15f, .4f); Lights(s); }
        static IEnumerator CityStays(Stage s, bool fresh)
        {
            s.Dim(0); if (s.x == null && s.group == null) { s.group = s.Group("Stadt", s.Home); } if (fresh) for (int i = 0; i < 3; i++) { Tower(s, Lot(s, i), .3f - .025f * ((i + 1) / 2), i % 2 == 0, .32f); s.power++; } if (s.b == null) House(s, 0); if (fresh && s.Card && s.Card.rec.counters > 0) House(s, 1);
            s.Always(dt => { if (UnityEngine.Random.value < dt * 2) s.Sparks(s.Home + V(Rnd(-.4f, .4f), Rnd(.05f, .5f), s.Mine * Rnd(0, .25f)), Sky, 1, .06f, .02f, .02f, .6f); }); yield break;
        }
    }
}
