using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>How a duel ends. Under the loser the realm of shadows opens; the winner's monsters stay where they are and shine. Both headsets show the same world, each from its own side.</summary>
    public static partial class Shows
    {
        static readonly Color Doom = Hex("ff2a1a", 1.7f), HighGold = Hex("ffe9a8", 1.8f), DarkRed = Hex("4a0c10");
        const int ExodiaHead = 33396948;
        static readonly int[] Exodias = { ExodiaHead, 70903634, 7902349, 8124921, 44519536 };      // head, right arm, left arm, right leg, left leg

        // ------------------------------------------------------------------ before: what decided it
        /// <summary>No card is left: the sand has run out over the empty deck.</summary>
        public static IEnumerator Empty(Stage s, int loser, Vector3 deck)
        {
            var d = s.L(deck); var at = V(0, 1.15f / s.U, Stage.Side(loser) * .12f); s.Dim(.6f); s.Sound("bell", at); s.Sparks(d, Doom, 25, .4f); s.Say(d + Up * .12f, "0", Blood, .2f, 1.6f);
            var g = s.Part("sanduhr", at + Up * -.25f, .5f, s.ToEye(at)); s.Go(s.Pop(g, .35f)); g.Glow(Doom, .3f); var l = new List<CardObj>(); var a = new List<float>(); for (int i = 0; i < 12; i++) { l.Add(s.Mini(0, d, .1f)); a.Add(i * .52f); l[i].EdgeColor(Doom); }
            yield return s.Over(1.7f, t => { for (int i = 0; i < l.Count; i++) { float w = a[i] + t * 7, k = Mathf.Clamp01(t * 2.2f - i * .05f); l[i].root.localPosition = Vector3.Lerp(d, at + On(w, .5f - .25f * t, -.2f + i * .06f + t * .35f), Stage.Ease(k)); l[i].root.localRotation = Quaternion.Euler(w * 40, w * 57 + 90, 0); l[i].Dissolve = Mathf.Clamp01((t - .45f - i * .02f) / .3f); } if (g.Alive) g.t.localRotation = s.ToEye(at) * Quaternion.Euler(0, 0, Mathf.Sin(t * 30) * 5 * t); if (UnityEngine.Random.value < .4f) s.Sparks(at, Sand, 2, .1f, .03f, .06f, -.8f); });
            s.Sound("glass", at); s.Shards("scherbe", at, 14, .1f, 1.1f, Hex("ffb0a0")); s.Sparks(at, Sand, 60, .8f, .03f); g.Dissolve = 1; yield return s.Wait(.25f);
        }
        /// <summary>
        /// All five cards on one hand: they fly out in front of the player, grow, turn over for the opponent, close to one picture in the seal and burn up.
        /// Then he stands there, high as a house behind his player, and strikes once.
        /// </summary>
        public static IEnumerator Exodia(Stage s, Vector3 hand)
        {
            int p = s.cast.player; float side = s.Mine; var from = s.L(hand); var q0 = Quaternion.Euler(0, p == 0 ? 0 : 180, 0);      // read by their player; half a turn shows them to the opponent
            float z = side * .72f, w = .3f; var mid = V(0, .92f, z); var wide = new[] { V(0, .52f, 0), V(.62f, .16f, 0), V(-.62f, .16f, 0), V(.4f, -.42f, 0), V(-.4f, -.42f, 0) }; float h = w * CardObj.Ratio; var tight = new[] { V(0, h * .58f, 0), V(w * 1.02f, h * .3f, 0), V(-w * 1.02f, h * .3f, 0), V(w * .52f, -h * .62f, 0), V(-w * .52f, -h * .62f, 0) };
            s.Dim(.8f); s.Sound("blackhole", mid); var l = new List<CardObj>(); foreach (int id in Exodias) { var c = s.Mini(id, from, .08f, q0); c.EdgeColor(Gold); l.Add(c); }
            // out of the hand, one after another, growing
            for (int i = 0; i < 5; i++) { int n = i; s.Sound("draw", from); s.Go(s.Over(.7f, t => { float e = Stage.Ease(t); var c = l[n]; if (!c.root) return; c.root.localPosition = Vector3.Lerp(from, mid + q0 * wide[n], e) + Up * Mathf.Sin(t * Mathf.PI) * .15f; c.root.localScale = Vector3.one * Mathf.Lerp(.08f, w, e); s.Sparks(c.root.localPosition, Gold, 1, .1f, .03f, .05f); })); yield return s.Wait(.16f); }
            yield return s.Wait(.62f);
            // turned over: now the opponent reads them
            for (int i = 0; i < 5; i++) { int n = i; s.Go(s.Over(.36f, t => { if (l[n].root) l[n].root.localRotation = q0 * Quaternion.Euler(0, 180 * Stage.Ease(t), 0); })); s.After(.2f, () => { var at = mid + q0 * wide[n]; s.Sound("drum", at); s.Ring(at, .3f, Gold, .4f, Vector3.back); s.Sparks(at, Gold, 16, .5f); }); yield return s.Wait(.2f); }
            yield return s.Wait(.5f);
            // together, the seal behind them
            var seal = s.Round(Sheet.Circle, mid + V(0, 0, side * .06f), .95f, V(0, 0, -side), Gold, HighGold, new Vector4(5, .5f, 0, 0)); var seal2 = s.Round(Sheet.Circle, mid + V(0, 0, side * .08f), 1.25f, V(0, 0, -side), Fire, Gold, new Vector4(6, -.35f, 0, 0)); s.Go(s.Open(seal, .7f)); s.Go(s.Open(seal2, .9f)); s.Sound("holy", mid); s.Sound("charge", mid);
            yield return s.Over(.7f, t => { float e = Stage.Ease(t); for (int i = 0; i < 5; i++) if (l[i].root) { l[i].root.localPosition = mid + q0 * Vector3.Lerp(wide[i], tight[i], e); l[i].Glow(Gold, e * .35f); } });
            int[] star = { 0, 3, 2, 1, 4, 0 }; for (int i = 0; i < 5; i++) { s.Bolt(mid + q0 * tight[star[i]], mid + q0 * tight[star[i + 1]], Gold, .06f, .7f); s.Sound("power", mid); yield return s.Wait(.08f); }
            s.Go(s.Over(.5f, t => { foreach (var c in l) c.Glow(Light, .35f + t * .6f); })); yield return s.Wait(.45f);
            // they burn up; the seal goes behind the player and becomes large
            var back = V(0, 0, side * (1 + 1.75f / s.U)); s.Sound("boom", mid); s.Ring(mid, 1.4f, Gold, .6f, Vector3.back); for (int i = 0; i < 5; i++) s.Sparks(mid + q0 * tight[i], Gold, 24, .9f);
            Monster ex = null; var body = s.Figure(ExodiaHead, back, .01f, m => ex = m); body.localRotation = q0; float tall = 3.3f / s.U;
            yield return s.Over(.8f, t => { foreach (var c in l) c.Dissolve = t; float e = Stage.Ease(t); foreach (var r in new[] { seal, seal2 }) if (r.Alive) { r.t.localPosition = Vector3.Lerp(mid, back + V(0, tall * .55f, side * .3f), e); r.t.localScale = Vector3.one * Mathf.Lerp(1, tall * .62f, e) * (r == seal ? .95f : 1.2f); } });
            for (float t = 0; ex == null && t < 3; t += Time.deltaTime) yield return null;
            // he rises
            s.Sound("rock", back); s.Sound("roar", back); var pit = s.Flat(Sheet.Circle, back, 1.1f / s.U, Gold, Fire, new Vector4(5, .8f, 0, 0)); s.Go(s.Open(pit, .4f)); if (ex != null) { float k = tall / Mathf.Max(.05f, ex.Height); body.localScale = Vector3.one * k; ex.EdgeColor(Gold); ex.Dissolve = 0; ex.Floor(s.Ground); }
            var chains = new List<Part>(); for (int i = 0; i < 10; i++) { var c = s.Part("glied", back + On(i * .628f, .55f / s.U, tall * (.25f + .06f * i)), .2f, UnityEngine.Random.rotation); c.Glow(Gold, .25f); chains.Add(c); }
            yield return s.Over(1.5f, t => { float e = Stage.Ease(t); if (body) body.localPosition = back + Up * -tall * 1.05f * (1 - e) + UnityEngine.Random.insideUnitSphere * .01f * (1 - t); if (ex) ex.Glow(Gold, .5f * (1 - t)); if (UnityEngine.Random.value < .5f) { var r = On(Rnd(0, 6.28f), Rnd(.4f, 1f) / s.U, .03f); s.Puff(back + r, Hex("8a7a5a"), 1, .4f, .1f, .2f, .3f, 1.1f); s.Sparks(back + r, Gold, 3, .7f, .05f, .1f, 1.5f); } });
            if (ex) ex.Floor(-1000); foreach (var c in chains) { s.Shards("glied", c.home, 1, .2f, 1.4f, null, 1.2f); c.Dissolve = 1; } s.Sound("chain", back); s.Sound("glass", back); yield return s.Wait(.35f);
            // the last blow
            var chest = back + V(0, tall * .62f, -side * .75f / s.U); var to = s.Person(1 - p); var ball = s.Round(Sheet.Rays, chest, .02f, V(0, 0, -side), Gold, Light, new Vector4(12, 5, 0, 0), 1); s.Sound("charge", chest); s.Sound("blackhole", chest); if (ex) s.Go(DuelView.Safe(ex.Draw(Gold)));
            yield return s.Over(1f, t => { ball.t.localScale = Vector3.one * Mathf.Lerp(.02f, .75f, t * t); ball.t.localPosition = chest + UnityEngine.Random.insideUnitSphere * .02f * t; var r = UnityEngine.Random.onUnitSphere * .9f; s.Beam(chest + r, chest + r * .3f, .02f, Gold, .15f); s.Sparks(chest + r, Gold, 2, .1f, .05f, .05f); });
            s.Sound("power", chest); s.Sound("boom", to); s.Sound("thunder", to); for (int i = 0; i < 4; i++) { s.Beam(chest, to + UnityEngine.Random.insideUnitSphere * .06f, .5f - i * .1f, i < 2 ? Gold : Light, .9f); if (i % 2 == 0) s.Bolt(chest, to + UnityEngine.Random.insideUnitSphere * .3f, Light, .12f, .8f); } s.view.Blow(1 - p); s.Dim(.2f);
            yield return s.Over(.7f, t => { s.Sparks(to, UnityEngine.Random.value < .5f ? Gold : Light, 7, 1.7f, .06f, .2f); if (UnityEngine.Random.value < .12f) s.Ring(to, Rnd(.6f, 1.3f), Gold, .5f, Vector3.back); }); if (ex) s.Go(DuelView.Safe(ex.Rest(Gold))); s.Go(s.Open(ball, .3f, 0)); s.Go(s.Open(seal2, .8f, .0f)); s.Go(s.Open(pit, 1, 0)); yield return s.Wait(.3f);
        }

        // ------------------------------------------------------------------ the loser: the fear of falling
        /// <summary>
        /// When everything of the loser is gone: the real floor under the feet, wherever they stand at that moment, cracks, breaks away and there is nothing below any more (Abyss). Sound does half of it: the last
        /// silence before the break, stones that hit the bottom only seconds later, the lamps that go out one by one. It stays open until the next duel.
        /// </summary>
        public static IEnumerator Downfall(Stage s, int loser, bool me)
        {
            float m = 1 / s.U, far; var at = Feet(s, loser); if (!me && s.view.foeFeet != null) { at = s.L(s.view.foeFeet()); } var flat = new Vector3(at.x, 0, at.z); far = flat.magnitude;
            var y = Abyss.Make(s, at, far * s.U, far > .05f ? Quaternion.LookRotation(-flat) : Quaternion.identity, me); if (me) y.buzz = s.view.Rumble; var grey = Hex("5c5a57"); var low = at + Up * -1.5f * m;
            void At(float t, Action a) => s.After(t, () => { if (y) a(); }); void Hit(float v, float buzz) { if (me) s.view.Rumble(v, buzz); }
            void Dirt(int n, float size) { for (int i = 0; i < n; i++) s.Puff(y.On(Rnd(0, 6.28f), Rnd(.2f, 1), .04f), grey, 1, size * m, .1f * m, .25f * m, .3f * m, 1.5f); }
            At(Abyss.Crack, () => { s.Sound("snap", at); s.Sound("rock", at); Hit(.6f, .12f); Dirt(3, .18f); }); At(Abyss.Crack + .38f, () => { s.Sound("snap", at + On(1, .7f * m)); Hit(.8f, .15f); Dirt(4, .22f); });
            // piece after piece, from the edge towards the feet; what fell is never heard to land
            At(Abyss.Break, () => { s.Sound("collapse", at); Hit(.7f, .4f); Dirt(5, .4f); }); int n = 9; for (int i = 1; i <= n; i++) { float k = i / (float)n, w = i * 2.4f; At(Mathf.Lerp(Abyss.Break + .3f, Abyss.Island - .75f, k), () => { var e = y.On(w, 1 - k * .75f, .03f); s.Sound(k > .5f ? "snap" : "rock", e); Hit(.25f + k * .45f, .1f); s.Puff(e, grey, 3, .4f * m, .1f * m, .15f * m, .3f * m, 1.4f); }); }
            At(Abyss.Break + 1.4f, () => s.Sound("deep", low)); for (float t = Abyss.Break + .6f; t < Abyss.Quiet + 12; t += Mathf.LerpUnclamped(1.05f, .55f, t < Abyss.Quiet ? (t - Abyss.Break) / 7 : 1.4f - (t - Abyss.Quiet) * .12f)) At(t, () => { s.Sound("heart", at); Hit(.3f, .07f); });
            At(Abyss.Island - .5f, () => { s.Sound("snap", at); Hit(.7f, .1f); }); At(Abyss.Island, () => { s.Sound("snap", at); s.Sound("plunge", at); Hit(1, .5f); });
            // the hands are heard before they are seen
            float up = me ? Abyss.Reach : Abyss.Hands; At(up - .7f, () => s.Sound("moan", low)); At(up + .9f, () => s.Sound("moan", low + On(2, m))); At(up + 2.3f, () => s.Sound("moan", low + On(4, .6f * m))); if (!me) { At(Abyss.Island + .05f, () => s.Sound("lunge", at)); At(Abyss.Back + .6f, () => s.Sound("moan", low)); }
            else { At(Abyss.Seize + 1.2f, () => { s.Sound("lunge", at); Hit(.8f, .3f); }); for (int i = 0; i < 6; i++) { float w = i * 2.4f; At(Abyss.Seize + 3 + i * 6.5f, () => s.Sound("moan", low + On(w, m))); } }
            yield return s.Wait(Abyss.Quiet);
        }
        /// <summary>Only for the one who lost, while their things burn away: blood runs down around their view and is gone before the floor breaks.</summary>
        public static IEnumerator BloodRain(Stage s)
        {
            var w = s.Wall(Sheet.Blood, Hex("8a0612"), Hex("1c0104")); s.Always(_ => { if (!w.Alive) return; var e = Fx.Eye.position; float g = s.Ground, u = s.U; w.t.position = new Vector3(e.x, g, e.z); w.t.localScale = V(1.3f / u, (e.y - g + 1.5f) / u, 1.3f / u); });
            s.Sound("heart", s.L(Fx.Eye.position)); s.After(.9f, () => s.Sound("heart", s.L(Fx.Eye.position))); yield return s.Open(w, 1.5f, .8f); yield return s.Wait(.5f); yield return s.Open(w, 1f, 0);
        }
        /// <summary>What belonged to the loser turns to ash that is blown upwards.</summary>
        public static IEnumerator Ash(FieldCard k, float unit, float time = 1.7f)
        {
            k.Edges(Hex("ff4a2a", 2)); Sfx.Play("fire", k.transform.position); var p = k.transform.position; for (float t = 0; t < 1; t += Time.deltaTime / time) { k.transform.position = p + UnityEngine.Random.insideUnitSphere * .008f * unit; k.Gone = t; k.Light(Doom, Mathf.Sin(t * Mathf.PI) * .6f); if (UnityEngine.Random.value < .55f) Fx.Burst(k.Aim + UnityEngine.Random.insideUnitSphere * .25f * unit, Doom, 1, .25f * unit, .035f * unit, .05f, 2.5f); if (UnityEngine.Random.value < .2f) Stage.Smoke(k.Aim, DarkRed, 1, .22f * unit, .1f * unit, .3f * unit, .1f, 1.2f); yield return null; } k.Gone = 1;
        }

        static readonly Color[] Sky3 = { Hex("ffd27a", 1.8f), Hex("ff5a4a", 1.8f), Hex("5ab4ff", 1.8f), Hex("6dff9a", 1.7f), Hex("d07aff", 1.8f) };
        /// <summary>One rocket: a whistle and a trail, then a ball of light that hangs in the air and sinks.</summary>
        static IEnumerator Rocket(Stage s, Vector3 from, float high, int n, bool last)
        {
            var c = Sky3[n % Sky3.Length]; var to = from + V(Rnd(-.25f, .25f), high, Rnd(-.25f, .25f)); s.Sound("shrink", from); yield return s.Over(.6f, t => s.Sparks(Vector3.Lerp(from, to, 1 - (1 - t) * (1 - t)), Gold, 2, .1f, .03f, .02f, -1));
            s.Sound("poof", to); if (last || n % 3 == 0) s.Sound("boom", to); Fx.Firework(s.W(to), c, last ? Light : Sky3[(n + 2) % Sky3.Length], last ? 1.15f : Rnd(.75f, 1)); s.view.Rumble(.25f, .06f);
        }

        // ------------------------------------------------------------------ the winner: what stands on the field stays there and shines
        public static IEnumerator Triumph(Stage s, int winner, bool me, bool plain)
        {
            var at = Feet(s, winner); float m = 1 / s.U; s.Sound("holy", at); s.Sound("triumph", at); var l = s.Pillar(at, .75f * m, (me ? 1 : 3.2f) * m, HighGold, 1.1f); s.Go(s.Open(l, .6f, me ? .3f : .8f)); s.Ring(at, 2.2f * m, Gold, 1.1f); s.Always(_ => { if (l.Alive) l.t.localPosition = at = Feet(s, winner); });      // the light goes along
            // the own monsters: light under them, a glow that breathes, sparks that rise from them
            var mine = s.On(winner, true).Where(k => k).ToList(); for (int i = 0; i < mine.Count; i++)
            {
                var k = mine[i]; float ph = i * .9f; s.After(.25f + i * .18f, () => { if (!k) return; var f = s.Foot(k); s.Ring(f, .55f, Gold, .7f); s.Sparks(f, Gold, 40, .9f, .04f, .05f, 1.2f); s.Sound("power", f); s.Go(k.Pulse(Gold, 1.4f)); });
                float from = Time.time + 1.7f + i * .18f; s.Always(dt => { if (!k || Time.time < from) return; k.Light(Gold, .16f + .12f * Mathf.Sin((Time.time - from) * 1.8f - 1.57f)); if (UnityEngine.Random.value < dt * 5) s.Sparks(s.Foot(k) + On(Rnd(0, 6.28f), s.Wide(k) * .5f, .02f), Gold, 1, .12f, .03f, .02f, 1.1f); });
            }
            // a little gold in the air, more of it at first; from afar fireworks
            float start = Time.time; s.Always(dt => { float busy = Time.time - start < 7 ? 1 : .15f; if (UnityEngine.Random.value < dt * 26 * busy) s.Sparks(V(Rnd(-1.4f, 1.4f), Rnd(1.5f, 2.2f) * m, 0) + at * Rnd(-.3f, 1.1f), UnityEngine.Random.value < .7f ? Gold : Light, 2, .3f, .04f, .3f, -1.4f); });
            // fireworks as soon as the word stands there, seen by nobody but the winner: rockets go up over the field, the last ones all at once
            int n = plain ? 7 : 11; for (int i = 0; i < n; i++) { int j = i; bool last = i >= n - 4; s.After(1.1f + (last ? (n - 4) * .55f + .5f + (i - n + 4) * .1f : i * .55f), () => s.Go(Rocket(s, at * Rnd(-1f, .15f) + V(Rnd(-1.7f, 1.7f) * m, 0, 0), Rnd(1.7f, 2.6f) * m, j, last))); }
            yield return s.Wait(8.5f); yield return s.Open(l, 2f, 0);
        }
        /// <summary>The word at the end, for the one who wears this headset.</summary>
        public static IEnumerator Verdict(Stage s, string word, string score, bool won)
        {
            var eye = s.L(Fx.Eye.position); var mid = V(0, .95f, 0); var at = Vector3.Lerp(eye, V(mid.x, eye.y - .1f, mid.z), .8f); if ((s.W(at) - Fx.Eye.position).magnitude < 1f) { var f = Vector3.ProjectOnPlane(Fx.Eye.forward, Vector3.up).normalized; at = s.L(Fx.Eye.position + f * 1.4f + Vector3.down * .05f); }
            if (Cockpit.On) { var f = Vector3.ProjectOnPlane(Fx.Eye.forward, Vector3.up).normalized; at = s.L(Fx.Eye.position + f * 2.2f + Vector3.up * .85f); }      // 5D's: above what one looks at
            s.Go(Letters(s, word, at, won ? .3f : .22f, won ? Gold : Doom, won ? .08f : .13f, false, 2.4f)); yield return s.Wait(word.Length * (won ? .08f : .13f) + .3f); if (won) { s.Sound("power", at); s.Sparks(at, Gold, 60, 1.3f); s.Ring(at, 1.1f, Gold, .7f, s.ToEye(at) * Vector3.back); } s.Say(at + Up * -.24f, score, won ? Light : Hex("ff9a8a"), .075f, 2.6f);
        }
        /// <summary>A white flag for the one who gave up.</summary>
        public static IEnumerator Flag(Stage s, int loser) { var at = V(0, 0, Stage.Side(loser) * .8f); var p = s.Part("flagge", at, .95f, s.ToEye(at), Hex("ffffff", 1.1f)); s.Sound("bell", at); yield return s.Rise(p, .7f); s.Always(_ => { if (p.Alive) p.t.localRotation = s.ToEye(at) * Quaternion.Euler(0, Mathf.Sin(Time.time * 2) * 10, Mathf.Sin(Time.time * 2.6f) * 4); }); yield return s.Wait(.5f); s.After(3, () => s.Go(s.Fade(p, 1.5f))); }
    }
}
