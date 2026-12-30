using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Duell
{
    /// <summary>How monsters fight: every type in its own way, in the colour of its attribute. The rules only say who hits whom.</summary>
    public static partial class Shows
    {
        /// <param name="hit">called once, at the moment of impact</param>
        public static IEnumerator Attack(DuelView view, FieldView field, FieldCard k, Vector3 target, bool direct, Action hit, float speed) => Attack(view, field, k, () => target, direct, hit, speed);
        /// <param name="target">asked again whenever it matters: the attacked player may be on the move</param>
        public static IEnumerator Attack(DuelView view, FieldView field, FieldCard k, Func<Vector3> target, bool direct, Action hit, float speed)
        {
            bool done = false; void Hit() { if (done) return; done = true; hit(); } var d = k.Def; string race = (d?.type ?? "").ToLowerInvariant(), attr = d?.attr ?? "";
            var s = Stage.Make(view, field, new Cast { uid = k.rec.uid, player = k.rec.ctrl, def = d }, new Show(), speed); IEnumerator way; s.loose = !direct && !(k.monster && !k.monster.Flat);
            Read();
            if (d != null && d.id == Colossus.Obelisk && ((field.giant?.Invoke(k) is Monster g0 && g0) || (k.monster && !k.monster.Flat))) way = Crusher(s, k, target, direct, Hit);
            else if (d != null && fights.TryGetValue(d.name, out var own)) way = Own(s, k, target, direct, Hit, own);
            else if (race.Contains("warrior") || race == "beast" || race.Contains("dinosaur")) way = Slash(s, k, target, Hit, race.Contains("warrior"));
            else if (Fists(race, Element(attr)) is Action<Stage, Vector3, Quaternion> blow) way = Close(s, k, target, Hit, blow);
            else { Func<Stage, Vector3, Vector3, Action, string, IEnumerator> shot = Far(race); way = Ranged(s, k, target, direct, Hit, attr, shot); }
            yield return DuelView.Safe(way); Hit(); if (k && k.monster) k.monster.Calm(); view.StartCoroutine(DuelView.Safe(s.Close()));
        }
        /// <summary>Obelisk: roars, raises his fist, draws lightning into it until it trembles, and strikes. The blow leaves the arm as a fist of light, flies over his player and bursts where it lands. Timed to his recorded blow (see Werkstatt~/obelisk): roar .16, gathering .30 to .50, strike .55.</summary>
        static IEnumerator Crusher(Stage s, FieldCard k, Func<Vector3> target, bool direct, Action hit)
        {
            Color blue = Hex("4a90ff", 1.7f), pale = Hex("d8ecff", 1.8f); var big = s.field.giant?.Invoke(k); var m = big ? big : k.monster; bool Up1() => m && m.Dissolve < .5f; if (!big) yield return DuelView.Safe(m.Face(target));
            float h = m.Height / s.U, time = m.Blow(s.speed) * s.speed; if (time <= 0) time = 3.8f; var bone = m.Joint("R_Hand"); Vector3 Fist() => Up1() ? s.L((bone ? bone.position : m.Chest) + (bone ? -bone.up * .055f * m.Height : Vector3.zero)) : s.Chest(k);
            IEnumerator Till(float part) { yield return null; yield return null; for (float t = 0; t < time * 1.2f && Up1() && m.Into < part; t += Time.deltaTime * s.speed) yield return null; }      // the light follows the arm, not a clock of its own
            s.Dim(.6f); yield return Till(.12f); if (Up1()) { s.Sound("roar", s.L(m.Muzzle)); s.Ring(s.L(m.transform.position) + Up * .03f, h * .4f, blue, 1); } yield return Till(.29f);
            // the power gathers
            var glow = s.Round(Sheet.Rays, Fist(), .01f, Up, blue, pale, new Vector4(11, 5, 0, 0), 1); var ball = s.Round(Sheet.Vortex, Fist(), .01f, Up, pale, blue, new Vector4(3, 6, .35f, 0), 1); bool held = true; float power = 0, next = 0;
            void Carry() { var at = Fist(); foreach (var x in new[] { glow, ball }) if (x.Alive) { x.t.localPosition = at; x.Turn(s.ToEye(at) * Quaternion.Euler(-90, 0, 0)); } if (glow.Alive) glow.t.localScale = Vector3.one * Mathf.Max(.001f, h * .15f * power * Rnd(.88f, 1.12f)); if (ball.Alive) ball.t.localScale = Vector3.one * Mathf.Max(.001f, h * .075f * power); }
            s.Always(_ => { if (held) Carry(); }); s.Sound("charge", Fist());
            yield return s.Over(time * .2f, t => { power = Stage.Ease(t); if (Up1()) m.Glow(blue, .17f * t); var at = Fist(); s.Sparks(at + UnityEngine.Random.onUnitSphere * h * .14f, blue, 3, h * .02f, h * .01f, h * .02f, 0); if ((next -= Time.deltaTime * s.speed) > 0) return; next = .1f; s.Bolt(at + UnityEngine.Random.onUnitSphere * h * Rnd(.14f, .26f), at, Rnd(0, 1) < .4f ? pale : blue, h * .016f, .24f); if (Rnd(0, 1) < .35f) s.Sound("thunder", at); });
            s.Sound("power", Fist()); yield return Till(.545f);
            // the blow leaves the arm
            held = false; var from = Fist(); var to = s.L(target()); var far = to - from; if (direct) to -= new Vector3(far.x, 0, far.z).normalized * .55f; var dir = (to - from).normalized; var lie = Quaternion.FromToRotation(-Up, dir); float size = Mathf.Clamp(h * .15f, .25f, 1.9f), small = Mathf.Min(size, direct ? .5f : .75f);
            var fist = s.Part("faust", from, size, lie, Hex("9cc8ff")); fist.Glow(blue, .22f).Edge(pale); s.Sound("whoosh", from); s.Sound("boom", from); s.Ring(from, h * .16f, pale, .45f, dir); s.Go(s.Open(ball, .15f, 0)); float rings = 0;
            yield return s.Over(.34f, t =>
            {
                float e = t * t * (1.6f - .6f * t); var at = Vector3.Lerp(from, to, e); if (fist.Alive) { fist.t.localPosition = at - dir * small * .45f * e; fist.t.localScale = Vector3.one * Mathf.Lerp(size, small, e); }
                if (glow.Alive) { glow.t.localPosition = at; glow.t.localScale = Vector3.one * Mathf.Lerp(size, small, e) * 1.1f; } s.Sparks(at, blue, 6, .6f, .05f, size * .3f, 0); s.Beam(from, at, Mathf.Lerp(size, small, e) * .35f, blue, .1f); if (e > rings) { rings += .22f; s.Ring(at, Mathf.Lerp(size, small, e) * 1.1f, blue, .4f, dir); }
            });
            // and lands
            hit(); var foot = V(to.x, .02f, to.z); s.Sound("boom", to); s.Sound("slam", to); s.Sound("thunder", to); s.Go(s.Fade(fist, .3f)); s.Go(s.Open(glow, .3f, 0)); s.Ring(to, .8f, pale, .35f, -dir); s.Ring(foot, 1.1f, blue, .5f); s.After(.09f, () => s.Ring(foot, 1.7f, pale, .6f)); s.After(.2f, () => s.Ring(foot, 2.3f, blue, .7f)); s.Sparks(to, blue, 70, 2f, .06f); s.Sparks(to, pale, 40, 1.3f, .04f);
            for (int i = 0; i < 7; i++) s.Bolt(to, foot + On(i * .9f, Rnd(.5f, 1.1f)), i % 2 == 0 ? pale : blue, .07f, .35f); var others = s.Everyone.Where(x => x != k).ToList(); s.Shake(others, .02f); s.After(.5f, () => s.Shake(others.Where(x => x), 0));
            if (!direct) { var crack = s.Flat(Sheet.Crack, foot, .95f, blue, Black, new Vector4(5, 0, 0, 0)); s.Go(s.Open(crack, .18f)); s.After(.95f, () => s.Go(s.Open(crack, .5f, 0))); var light = s.Pillar(foot, .42f, 2.4f, blue, 1.4f); s.Go(s.Open(light, .14f)); s.After(.3f, () => s.Go(s.Open(light, .5f, 0))); s.Dust(foot, .7f); s.Shards("stein1", to, 9, .08f, 1.5f); }
            yield return s.Over(.45f, t => { if (Up1()) m.Glow(blue, .17f * (1 - t)); }); if (Up1()) m.Glow(Color.black, 0); yield return s.Wait(.35f);
        }
        /// <summary>Who has claws, teeth or fists uses them: runs there and strikes. null = this type shoots from where it stands (dragons, casters, thunder, fire, water, plants).</summary>
        static Action<Stage, Vector3, Quaternion> Fists(string race, Color c)
        {
            switch (race) { case "reptile": case "fiend": case "zombie": case "winged beast": return Claw(c); case "insect": case "fish": return Jaws(c); case "rock": case "machine": return Thump(c); default: return null; }
        }
        static Func<Stage, Vector3, Vector3, Action, string, IEnumerator> Far(string race)
        {
            switch (race)
            {
                case "dragon": case "sea serpent": return Breath; case "spellcaster": case "fairy": return MagicBall; case "psychic": return Waves;
                case "plant": return Leaves; case "aqua": return Jet; case "thunder": return Bolts; case "pyro": return Meteor; default: return DarkBall;
            }
        }
        // ---- near: run there, cut, run back
        static IEnumerator Slash(Stage s, FieldCard k, Func<Vector3> target, Action hit, bool blade)
        {
            var c = Element(k.Def?.attr); void Cut()
            {
                var to = s.L(target()); var q = s.ToEye(to); s.Sound("slash", to); for (int i = 0; i < (blade ? 1 : 3); i++) { var a = s.Round(Sheet.Slash, to + q * V((i - (blade ? 0 : 1)) * .09f, 0, -.05f), blade ? .42f : .34f, q * Vector3.back, c, Light, null, 0); a.t.Rotate(0, blade ? 0 : -20, 0, Space.Self); s.Go(s.Open(a, .32f)); } s.Sparks(to, c, 30, 1f); hit();
            }
            yield return k.Strike(target, Cut); yield return s.Wait(.1f);
        }
        // ---- far: turns to the target, draws breath, shoots from where it stands
        static IEnumerator Ranged(Stage s, FieldCard k, Func<Vector3> target, bool direct, Action hit, string attr, Func<Stage, Vector3, Vector3, Action, string, IEnumerator> shot)
        {
            var c = Element(attr); var big = s.field.giant?.Invoke(k); var m = big ? big : k.monster; if (m) { if (!big) yield return DuelView.Safe(m.Face(target)); yield return DuelView.Safe(m.Draw(c)); } else { s.Go(k.Pulse(c, .5f)); yield return s.Wait(.4f); }
            var from = m ? s.L(m.Muzzle) : s.Chest(k); var to = s.L(target()); yield return shot(s, from, to, hit, attr); if (m) { s.Go(DuelView.Safe(m.Rest(c))); yield return s.Wait(.3f); }
        }
        /// <summary>A stream of fire, frost, light … out of the mouth.</summary>
        static IEnumerator Breath(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            var c = Element(attr); var dark = c * .35f; s.Dim(.3f); s.Sound("roar", from); s.Sound("fire", from); float len = (to - from).magnitude; var dir = (to - from).normalized; float run = 0, next = 0; bool struck = false;
            yield return s.Over(1f, t =>
            {
                run += Time.deltaTime * s.speed * 5f; if ((next -= Time.deltaTime) > 0) return; next = .028f; float reach = Mathf.Min(run, len);
                for (int i = 0; i < 3; i++) { float x = Rnd(0, reach); s.Puff(from + dir * x, Color.Lerp(c, dark, Rnd(0, .7f)), 1, .07f + .2f * x / len, .02f + .07f * x / len, .05f, .1f, .35f); } s.Sparks(from + dir * reach * Rnd(.2f, 1), c, 2, .3f, .035f, .04f, .1f);
                s.Beam(from, from + dir * reach, .05f + .05f * Mathf.Sin(t * 3.14f), c, .12f); if (reach >= len) { if (!struck) { struck = true; hit(); s.Sound("boom", to); s.Ring(to, .55f, c, .5f, dir); } s.Sparks(to, c, 5, 1.1f, .05f); }
            });
        }
        static IEnumerator MagicBall(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            var c = Element(attr); var dir = (to - from).normalized; s.Dim(.3f); s.Sound("magic", from); var a = from + dir * .16f; var r = s.Round(Sheet.Circle, a, .3f, -dir, c, c, new Vector4(6, 2.5f, 0, 0)); yield return s.Open(r, .3f);
            var b = s.Round(Sheet.Rays, a, .02f, -dir, c, Light, new Vector4(9, 4, 0, 0), 1); s.Sound("charge", a); yield return s.Over(.3f, t => { b.t.localScale = Vector3.one * Mathf.Lerp(.02f, .2f, t); s.Sparks(a + UnityEngine.Random.insideUnitSphere * .2f, c, 1, .1f, .03f); });
            s.Sound("power", a); s.Always(_ => { if (b.Alive && b.Age > .5f) s.Sparks(b.t.localPosition, c, 2, .12f, .04f); }); yield return s.Fly(b.t, to, .1f, .34f); hit(); s.Sound("boom", to); s.Ring(to, .6f, c, .5f, -dir); s.Sparks(to, c, 45, 1.2f); s.Go(s.Open(b, .2f, 0)); yield return s.Open(r, .25f, 0);
        }
        static IEnumerator Waves(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            var dir = (to - from).normalized; s.Sound("psychic", from); for (int i = 0; i < 6; i++) { float x = i / 5f; s.Ring(Vector3.Lerp(from, to, x), .12f + .28f * x, i % 2 == 0 ? Violet : Sky, .45f, -dir); s.Beam(from, Vector3.Lerp(from, to, x), .03f, Violet, .2f); yield return s.Wait(.06f); } hit(); s.Sound("glass", to); s.Ring(to, .7f, Violet, .5f, -dir); s.Sparks(to, Violet, 35, 1.1f); yield return s.Wait(.2f);
        }
        static IEnumerator Volley(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            var c = Element(attr); var dir = (to - from).normalized; var side = Vector3.Cross(Up, dir).normalized; if (attr == "LIGHT") { s.Sound("charge", from); s.Sparks(from, c, 25, .4f); yield return s.Wait(.2f); s.Sound("power", from); s.Beam(from, to, .14f, c, .6f); s.Beam(from, to, .05f, Light, .7f); yield return s.Wait(.1f); hit(); s.Sound("boom", to); s.Ring(to, .6f, c, .5f, -dir); s.Sparks(to, c, 50, 1.3f); yield return s.Wait(.3f); yield break; }
            for (int i = 0; i < 4; i++) { var a = from + side * (i % 2 == 0 ? -.13f : .13f); var r = s.Part("rakete", a, .17f, Quaternion.FromToRotation(Up, dir)); int n = i; s.Sound("fire", a); s.Always(_ => { if (r.Alive && r.Dissolve < .5f) s.Puff(r.t.localPosition - dir * .08f, Hex("d8d2c8"), 1, .07f, .01f, .02f, .05f, .5f); }); s.Go(s.Fly(r.t, to + UnityEngine.Random.insideUnitSphere * .08f, .16f, .4f)); s.After(.4f, () => { r.Dissolve = 1; s.Sound("boom", to); s.Sparks(to, Fire, 22, 1.1f, .05f); s.Puff(to, Hex("4a4038"), 2, .2f, .08f, .2f, .2f, .8f); if (n == 0) hit(); }); yield return s.Wait(.1f); } yield return s.Wait(.42f);
        }
        static IEnumerator Feathers(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            var c = attr == "DARK" ? Hex("4a3f66") : attr == "FIRE" ? Hex("ff8a3a") : Hex("dff4ea"); s.Sound("wind", from); for (int i = 0; i < 16; i++) { var a = from + UnityEngine.Random.insideUnitSphere * .22f; var p = s.Part("feder", a, .15f, Quaternion.FromToRotation(Up, to - from) * Quaternion.Euler(0, Rnd(0, 360), 0), c); var e = to + UnityEngine.Random.insideUnitSphere * .14f; s.Go(s.Fly(p.t, e, Rnd(-.08f, .12f), .3f)); int n = i; s.After(.3f, () => { p.Dissolve = 1; s.Sparks(e, Element(attr), 5, .7f); if (n == 2) { hit(); s.Sound("slash", to); } }); yield return s.Wait(.035f); } yield return s.Wait(.3f);
        }
        static IEnumerator Leaves(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            s.Sound("wind", from); var foot = V(to.x, 0, to.z); for (int i = 0; i < 18; i++) { var p = s.Part("blatt", from + UnityEngine.Random.insideUnitSphere * .2f, .11f, UnityEngine.Random.rotation, i % 5 == 0 ? Hex("ff9ac0") : (Color?)null); s.Go(s.Fly(p.t, to + UnityEngine.Random.insideUnitSphere * .16f, Rnd(.05f, .3f), .42f, UnityEngine.Random.insideUnitSphere * 900)); s.After(.42f, () => p.Dissolve = 1); yield return s.Wait(.02f); }
            for (int i = 0; i < 4; i++) { var r = s.Part("ranke", foot + On(i * 1.57f, .16f), .34f, i * 90); s.Go(s.Rise(r, .22f, 1)); } s.Sound("grow", foot); yield return s.Wait(.16f); hit(); s.Sparks(to, Leaf, 30, .9f); yield return s.Wait(.4f);
        }
        static IEnumerator Stings(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            for (int i = 0; i < 9; i++) { var p = s.Part("pfeil", from + UnityEngine.Random.insideUnitSphere * .1f, .2f, Quaternion.FromToRotation(Up, to - from), Hex("b8e05a")); s.Go(s.Fly(p.t, to + UnityEngine.Random.insideUnitSphere * .1f, 0, .2f)); int n = i; s.Sound("slash", from); s.After(.2f, () => { s.Go(s.Fade(p, .3f)); s.Sparks(to, Leaf, 6, .6f); if (n == 1) hit(); }); yield return s.Wait(.05f); } s.Puff(to, Hex("8acb3a"), 5, .2f, .1f, .1f, .2f, .9f); yield return s.Wait(.3f);
        }
        static IEnumerator Jet(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            var dir = (to - from).normalized; float len = (to - from).magnitude, run = 0; bool struck = false; s.Sound("wave", from); yield return s.Over(.8f, t => { run += Time.deltaTime * s.speed * 5; float x = Mathf.Min(run, len); s.Beam(from, from + dir * x, .09f, Ice, .1f); s.Beam(from, from + dir * x, .035f, Light, .1f); s.Puff(from + dir * Rnd(0, x), Hex("cfeeff"), 1, .09f, .03f, 0, .1f, .35f); if (x < len) return; s.Sparks(to, Ice, 5, 1f); if (!struck) { struck = true; hit(); s.Ring(to, .5f, Ice, .5f, -dir); } }); s.Puff(to, Hex("e8f8ff"), 6, .2f, .1f, .1f, .3f, .8f);
        }
        static IEnumerator Bolts(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            s.Dim(.45f); s.Sound("charge", from); for (int i = 0; i < 3; i++) s.Bolt(from + UnityEngine.Random.insideUnitSphere * .3f, from, Sky, .04f, .3f); yield return s.Wait(.28f); for (int i = 0; i < 3; i++) { s.Bolt(from, to, i == 1 ? Light : Sky, .12f, .3f); s.Sound("thunder", to); if (i == 0) hit(); s.Sparks(to, Sky, 20, 1.2f); yield return s.Wait(.12f); } yield return s.Wait(.2f);
        }
        static IEnumerator Meteor(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            s.Sound("fire", from); var a = from + Up * .2f; var f = s.Part("fels", a, .02f, 0, Hex("ff7a2a")); f.Glow(Fire, .5f); yield return s.Over(.35f, t => { f.t.localScale = Vector3.one * Mathf.Lerp(.02f, .24f, t); s.Sparks(a, Fire, 2, .3f, .05f); }); s.Always(_ => { if (f.Alive && f.Dissolve < .5f) { s.Sparks(f.t.localPosition, Fire, 3, .25f, .06f); s.Puff(f.t.localPosition, Fire * .6f, 1, .14f, .03f, .1f, .05f, .4f); } }); yield return s.Fly(f.t, to, .3f, .42f, V(400, 200, 0)); f.Dissolve = 1; hit(); s.Sound("boom", to); s.Ring(to, .7f, Fire, .5f, (from - to).normalized); s.Sparks(to, Fire, 50, 1.3f, .06f); s.Puff(to, Hex("3a302a"), 5, .25f, .1f, .3f, .3f, 1f); yield return s.Wait(.25f);
        }
        static IEnumerator Boulders(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            for (int i = 0; i < 4; i++) { var a = V(from.x, 0, from.z) + On(i * 1.57f, .3f); var p = s.Part(i % 2 == 0 ? "stein1" : "stein2", a, .2f, UnityEngine.Random.rotation); int n = i; s.Sound("rock", a); s.Go(Hurl(s, p, a, to, () => { if (n == 0) hit(); })); yield return s.Wait(.1f); } yield return s.Wait(.75f);
        }
        static IEnumerator Hurl(Stage s, Part p, Vector3 a, Vector3 to, Action hit) { s.Dust(a, .1f); yield return s.Over(.3f, t => p.t.localPosition = a + Up * .55f * Stage.Ease(t)); yield return s.Fly(p.t, to, .15f, .32f, V(500, 300, 0)); p.Dissolve = 1; hit(); s.Sound("boom", to); s.Shards("stein1", to, 5, .05f, .9f); s.Dust(V(to.x, 0, to.z), .2f); }
        static IEnumerator Haunt(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            s.Dim(.35f); s.Sound("ghost", from); for (int i = 0; i < 4; i++) { var p = s.Part("geist", from + UnityEngine.Random.insideUnitSphere * .12f, .2f, Look2(to - from), Hex("a8ffd0")); p.Glow(Ghost, .3f); int n = i; s.Always(_ => { if (p.Alive && p.Dissolve < .5f) s.Sparks(p.t.localPosition, Ghost, 1, .08f, .035f); }); s.Go(s.Fly(p.t, to + UnityEngine.Random.insideUnitSphere * .08f, Rnd(-.15f, .35f), .55f)); s.After(.55f, () => { s.Go(s.Fade(p, .2f)); s.Sparks(to, Ghost, 14, .8f); if (n == 0) { hit(); s.Sound("dark", to); } }); yield return s.Wait(.1f); } yield return s.Wait(.6f);
        }
        static IEnumerator DarkBall(Stage s, Vector3 from, Vector3 to, Action hit, string attr)
        {
            var c = Element(attr); s.Dim(.35f); s.Sound("dark", from); var b = s.Round(Sheet.Vortex, from, .02f, Vector3.back, c, Black, new Vector4(3, 5, .35f, 0), 1); b.Turn(s.ToEye(from) * Quaternion.Euler(-90, 0, 0)); yield return s.Over(.35f, t => { b.t.localScale = Vector3.one * Mathf.Lerp(.02f, .2f, t); s.Sparks(from + UnityEngine.Random.insideUnitSphere * .25f, c, 1, .1f, .03f); }); s.Always(_ => { if (b.Alive && b.Age > .5f) s.Puff(b.t.localPosition, c * .4f, 1, .12f, .03f, .02f, .05f, .5f); }); yield return s.Fly(b.t, to, .08f, .36f); hit(); s.Sound("boom", to); s.Ring(to, .6f, c, .5f, (from - to).normalized); s.Sparks(to, c, 40, 1.1f); s.Puff(to, c * .3f, 4, .22f, .1f, .1f, .25f, .8f); yield return s.Open(b, .25f, 0);
        }
    }
}
