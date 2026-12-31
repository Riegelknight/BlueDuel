using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using UnityEngine;

namespace Duell
{
    // Building blocks that many cards share.
    public static partial class Shows
    {
        static Part Tool(Stage s, string name, Vector3 at, float size, Color? tint = null) => s.Part(name, at, size, s.ToEye(at), tint);
        static Vector3 Aimed(Stage s) => s.Target ? s.Foot(s.Target) : s.view.Victim(s.cast) is FieldCard hit && hit ? s.Foot(hit) : s.view.Attacker && s.view.Attacker.rec.ctrl != s.cast.player ? s.Foot(s.view.Attacker) : s.view.Summoned && s.view.Summoned.rec.ctrl != s.cast.player ? s.Foot(s.view.Summoned) : s.Row(s.Foe, true);
        static IEnumerable<FieldCard> Struck(Stage s) { var l = s.Targets.ToList(); if (l.Count == 0 && s.view.Attacker) l.Add(s.view.Attacker); return l; }

        // ---- a quiet glow for what stays on the field
        static IEnumerator Glimmer(Stage s, bool fresh) { var c = CardFace.FrameColor(s.cast.def) * 1.4f; var r = s.Flat(Sheet.Circle, s.Home, .24f, c * .7f, c, new Vector4(s.cast.def.IsTrap ? 5 : 8, .25f, 0, 0)); yield return s.Open(r, .6f); s.Always(dt => { if (UnityEngine.Random.value < dt * 2) s.Sparks(s.Home + Up * .03f, c, 1, .1f, .025f, .15f, 2f); }); }
        /// <summary>Something small floats over the card as long as it lies there.</summary>
        /// <summary>How high a prop has to be put so that its lowest point just touches the card (measured from its real shape, turned as it is). Figures have their feet at 0.</summary>
        static float Sole(string part, float size, Quaternion turn, out float middle)
        {
            if (Puppet.Has(part)) { middle = size * .5f; return .01f; } var b = Parts.Get(Puppet.Plain(part)).bounds; var e = b.extents; float y = (turn * b.center).y, half = Mathf.Abs((turn * V(e.x, 0, 0)).y) + Mathf.Abs((turn * V(0, e.y, 0)).y) + Mathf.Abs((turn * V(0, 0, e.z)).y); middle = .01f + half * size; return .01f + (half - y) * size;
        }
        /// <summary>What would lie or stand on nothing in reality either: it hangs a hand's breadth over the card at most, everything else stands on it.</summary>
        static bool Hovers(string part) => part is "geist" or "stern" or "tropfen" or "auge";
        /// <summary>The sign of a card that stays: a small one of its thing stands on the card and goes along with it.</summary>
        static IEnumerator Emblem(Stage s, string part, float size, Color glow, Color? tint = null, float spin = 40)
        {
            size *= .62f; bool free = Hovers(part); float up = Sole(part, size, Quaternion.identity, out _) + (free ? .035f : 0), angle = 0, beat = Rnd(0, 6); var p = s.Part(part, s.Home + Up * up, size, 0, tint); p.Glow(glow, .35f).Edge(glow); s.Go(s.Pop(p, .5f));
            s.Always(dt => { if (!p.Alive) return; angle += spin * dt; p.t.localPosition = s.Home + Up * (up + (free ? Mathf.Sin(Time.time * 2 + beat) * .015f : 0)); p.t.localRotation = spin != 0 ? Quaternion.Euler(0, angle, 0) : s.ToEye(s.Home); }); yield return Glimmer(s, true);
        }
        /// <summary>
        /// An equipment lies in a shallow pit in the ground under its monster, its upper side just below the floor: the monster stands on it as high as ever, however many there are.
        /// </summary>
        static readonly List<Stage> worn = new List<Stage>(), grown = new List<Stage>();
        /// <summary>All of a list that hang on this monster, in a fixed order; where = the place of s among them.</summary>
        static int Beside(List<Stage> l, Stage s, FieldCard k, out int where) { l.RemoveAll(x => !x || x.closing); var o = l.Where(x => x.Linked == k).OrderBy(x => x.cast.uid).ToList(); where = Mathf.Max(0, o.IndexOf(s)); return o.Count; }
        static IEnumerator Worn(Stage s, string part, Color glow, float size = .22f, int n = 1, Color? tint = null, bool turns = true)
        {
            // one: the monster stands on it. Several: all smaller, side by side around its feet.
            var k = s.Linked; if (!k) yield break; worn.Add(s); var box = Parts.Get(part).bounds; bool lies = box.size.y < Mathf.Max(box.size.x, box.size.z) * .4f; float wide = Mathf.Max(box.size.x, lies ? box.size.z : box.size.y); var turn = lies ? Quaternion.identity : Quaternion.Euler(90, 0, 0); float thick = lies ? box.size.y : box.size.z;
            var at = s.Foot(k); var off = Vector3.zero; float r = .02f, want = .3f, next = 0, spin = 0; var ring = s.Flat(Sheet.Circle, at, r, glow, glow, new Vector4(3, .3f, 1, 0)); var pit = s.Part("mulde", at, 1); pit.Glow(glow, .1f).Edge(glow); var p = s.Part(part, at, 1, turn, tint); p.Glow(glow, .06f).Edge(glow);
            s.Always(dt =>
            {
                if (!ring.Alive || !p.Alive) return; if ((next -= dt) <= 0)
                {
                    next = .25f; k = s.Linked; if (!k) return; int c = Beside(worn, s, k, out int place); want = c < 2 ? Mathf.Clamp(s.Wide(k) * 1.2f, .27f, .38f) : c == 2 ? .17f : c < 5 ? .14f : .1f; off = c < 2 ? Vector3.zero : On((place + .5f) / c * 6.283f, .24f);
                }
                if (!k) return; float e = 1 - Mathf.Exp(-dt * 7); at = Vector3.Lerp(at, s.Foot(k) + off, e); at.y = 0; r = Mathf.Lerp(r, want, e); if (turns) spin += dt * 12;
                float open = r * .8f, deep = open * .26f, z = r * 1.52f / wide, flat = Mathf.Min(1, deep * .85f / Mathf.Max(.0001f, thick * z)); var q = Quaternion.Euler(0, lies ? spin : s.ToEye(at).eulerAngles.y, 0) * turn; var size3 = lies ? V(z, z * flat, z) : V(z, z, z * flat); var mid = s.W(at);
                ring.t.localPosition = at + Up * .008f; ring.t.localScale = Vector3.one * r; pit.t.localPosition = at; pit.t.localScale = V(open, deep, open); pit.Hole(mid, open * s.U); p.Hole(mid, open * s.U);
                p.t.localScale = size3; p.t.localRotation = q; p.t.localPosition = at - Up * (.003f + thick * z * flat * .5f) - q * Vector3.Scale(box.center, size3);
            });
            yield return s.Open(ring, .5f);
        }
        /// <summary>An equipment that grows out of the ground beside the feet of its monster (falls: comes from above and sticks in it) and leans outwards a little. The next one stands next to it.</summary>
        static IEnumerator Grown(Stage s, string part, Color glow, float size, bool fresh, bool falls = false)
        {
            var k = s.Linked; if (!k) yield break; grown.Add(s); float[] turns = { 62, 98, 26, -62, -98, -26 }; Vector3 Out() { Beside(grown, s, k, out int i); return On((turns[i % turns.Length] + (Stage.Side2(k) > 0 ? 180 : 0)) * Mathf.Deg2Rad, 1); } float Far() => Mathf.Clamp(s.Wide(k) * .85f, .2f, .3f);
            var o = Out(); float far = Far(), next = .25f, up = 0; var at = s.Foot(k) + o * far; at.y = 0; var p = s.Part(part, at + Up * size * (falls ? 2.3f : -1), size, Quaternion.identity); p.Glow(glow, .08f).Edge(glow).Floor(s.Ground); var crack = s.Flat(Sheet.Crack, at, size * .5f, glow, Black, new Vector4(at.x * 9, 0, 0, 0));
            s.Always(dt =>
            {
                if (!p.Alive || !crack.Alive) return; if ((next -= dt) <= 0) { next = .25f; k = s.Linked; if (!k) return; o = Out(); far = Far(); }
                if (!k) return; var to = s.Foot(k) + o * far; to.y = 0; at = Vector3.Lerp(at, to, 1 - Mathf.Exp(-dt * 7)); var lean = (Up + o * .24f).normalized; p.t.localRotation = Quaternion.FromToRotation(Up, lean) * Look2(o); p.t.localPosition = at + lean * size * (falls ? (1 - up) * 2.5f - .2f : up - 1.08f); crack.t.localPosition = at + Up * .006f;
            });
            if (falls) { yield return s.Over(.22f, t => up = t * t); if (!fresh) s.Sound("clunk", at); }
            if (!fresh) { if (!falls) s.Sound("rock", at); s.Puff(at + Up * .02f, Hex("6a5846"), 5, .12f, .05f, .08f, .2f, .8f); } s.Go(s.Open(crack, .3f)); if (!falls) yield return s.Over(.45f, t => up = Stage.Back(t)); if (!fresh) s.Sparks(at + Up * size, glow, 10, .3f, .025f);
        }
        /// <summary>Now and then a small flash jumps around the feet of the monster.</summary>
        static IEnumerator Crackle(Stage s, Color c, bool fresh)
        {
            float next = fresh ? 2 : .2f; s.Always(dt =>
            {
                if ((next -= dt) > 0) return; next = Rnd(2.6f, 5.5f); var k = s.Linked; if (!k || k.dying) return; var at = s.Foot(k); float r = s.Wide(k) * .8f, a = Rnd(0, 6.283f);
                for (int i = UnityEngine.Random.Range(1, 3); i > 0; i--, a += Rnd(1.5f, 3)) { var to = at + On(a + Rnd(.9f, 1.6f), r * Rnd(.7f, 1), Rnd(.05f, .16f)); s.Bolt(at + On(a, r, .02f), to, c, .035f, .3f); s.Sparks(to, c, 3, .2f, .02f); }
            });
            yield break;
        }
        /// <summary>A few embers rise at the feet of the monster.</summary>
        static IEnumerator Embers(Stage s, Color c) { s.Always(dt => { if (UnityEngine.Random.value > dt * 1.4f) return; var k = s.Linked; if (k && !k.dying) s.Sparks(s.Foot(k) + On(Rnd(0, 6.283f), Rnd(.05f, .25f), .02f), c, 1, .08f, .022f, .02f, 1.6f); }); yield break; }

        // ---- draw, look for, heal, strengthen
        /// <summary>A well of light from which cards jump.</summary>
        static IEnumerator Fountain(Stage s, Color c) { s.spot = s.Home + Up * .55f; var p = s.Pillar(s.Home, .2f, .9f, c, 1.4f); s.Sound("magic", s.Home); s.Always(dt => { if (UnityEngine.Random.value < dt * 22) s.Sparks(s.Home + Up * .1f, c, 1, .3f, .03f, .12f, 3f); }); yield return s.Open(p, .4f); yield return s.Wait(.25f); }
        /// <summary>A fan of card backs turns, one of them lights up.</summary>
        /// <summary>Cards rise out of the real deck in the disk of the player, spread like a hand of cards, one of them shines, and they slip back in.</summary>
        static IEnumerator Search(Stage s, Color c)
        {
            int p = s.cast.player; var disk = s.view.Disk(p); s.spot = s.L(s.view.PilePoint(p, Zone.Deck)); if (disk == null) { s.Sound("shuffle", s.spot); s.Sparks(s.spot, c, 22, .4f); yield return s.Wait(.6f); yield break; }
            const int n = 7; float w = ArmDevice.CardSize.x * disk.Scale, h = ArmDevice.CardSize.y * disk.Scale, open = 0, out1 = 0, shine = 0; var l = new List<CardObj>(); for (int i = 0; i < n; i++) { var k = s.Mini(0, Vector3.zero, w / s.U); k.EdgeColor(c); l.Add(k); }
            void Lay()
            {
                Vector3 up = disk.Out, at = disk.Point(Zone.Deck) + up * (disk.Thick * disk.Scale), look = at - s.view.Eyes(p); look = look.sqrMagnitude < 1e-4f ? Vector3.forward : look.normalized; if (Mathf.Abs(Vector3.Dot(look, up)) > .9f) up = disk.Rot(Zone.Deck) * Vector3.up; var q = Quaternion.LookRotation(look, up); var flat = disk.Rot(Zone.Deck);
                for (int i = 0; i < n; i++) { var k = l[i]; if (!k.root) continue; float a = (i - n / 2) * 11 * open, r = h * 1.5f; bool hit = i == n / 2; k.root.position = at + q * (V(Mathf.Sin(a * Mathf.Deg2Rad) * r, Mathf.Cos(a * Mathf.Deg2Rad) * r - r + h * .62f * open + (hit ? out1 * h * .7f : 0), i * -.0006f)); k.root.rotation = Quaternion.Slerp(flat, q * Quaternion.Euler(0, 0, -a), open); if (hit) k.Glow(c, shine); }
            }
            s.Sound("shuffle", s.spot); yield return s.Over(.5f, t => { open = Stage.Ease(t); Lay(); }); yield return s.Over(.2f, t => Lay()); s.Sound("magic", s.spot); yield return s.Over(.3f, t => { out1 = Stage.Ease(t); shine = t; Lay(); }); var one = l[n / 2]; if (one.root) { s.spot = s.L(one.root.position); Fx.Burst(one.root.position, c, 18, .2f, .006f, .02f, .5f); }
            yield return s.Over(.3f, t => { open = 1 - Stage.Ease(t); one.Dissolve = t; Lay(); }); foreach (var k in l) k.Dissolve = 1;
        }
        static IEnumerator Healing(Stage s) { var p = s.Person(s.cast.player); p.y = 0; var l = s.Pillar(p * .92f, .3f, 1.4f, Leaf, 1.2f); s.Sound("heal", p); s.Go(s.Open(l, .4f)); for (int i = 0; i < 3; i++) { s.Ring(p * .92f + Up * (.1f + i * .3f), .35f, Leaf, .7f); s.Sparks(p * .92f + Up * .3f, Leaf, 12, .4f, .035f, .2f, 2f); yield return s.Wait(.16f); } }
        /// <summary>Flames of power climb up the monster.</summary>
        static IEnumerator Boost(Stage s, Color c)
        {
            foreach (var k in s.Targets.DefaultIfEmpty(s.Linked ? s.Linked : s.Card).Where(k => k)) { var at = s.Foot(k); s.Sound("power", at); var p = s.Pillar(at, s.Wide(k), s.Tall(k) * 1.5f, c, 1f); s.Go(s.Open(p, .3f)); for (int i = 0; i < 4; i++) s.After(i * .13f, () => s.Ring(at + Up * .03f, .45f, c, .5f)); s.Go(s.Over(.9f, t => k.Light(c, Mathf.Sin(t * 3.14f)))); s.Sparks(at + Up * .15f, c, 25, .6f, .035f, .15f, 2.5f); s.Go(s.Shut(p, .7f, .4f)); }
            yield return s.Wait(.8f);
        }
        static IEnumerator Rings(Stage s, Color c) { var l = s.Targets.ToList(); var at = l.Count > 0 ? l.Select(s.Foot).ToList() : new List<Vector3> { s.Home }; foreach (var p in at) { s.Sound("magic", p); var r = s.Flat(Sheet.Circle, p, .36f, c, c, new Vector4(7, 1, 0, 0)); s.Go(s.Open(r, .35f)); s.Sparks(p + Up * .2f, c, 18, .5f); } yield return s.Wait(.65f); }
        /// <summary>Its text only speaks of damage that is taken: it hurts the one who controls it, not the opponent.</summary>
        static bool HurtsOwn(CardDef d) { string t = (d?.desc ?? "").ToLowerInvariant(); return !t.Contains("inflict") && System.Text.RegularExpressions.Regex.IsMatch(t, @"(?<!when |if )\byou (must )?take (\d+|damage)|controller of this card takes|this card's controller takes|(^|[.;:,●\n] ?|\band |\bor |\bthen )take (\d+ (points of )?damage|damage equal)"); }
        /// <summary>A shot at the player who takes the damage.</summary>
        static IEnumerator Strike(Stage s, string attr) { var from = s.Card ? s.Chest(s.Card) : s.Home + Up * .5f; var to = s.Person(HurtsOwn(s.cast.def) ? s.cast.player : s.Foe); yield return Shoot(s, from, to, attr); s.Ring(to, .4f, Element(attr), .5f, Vector3.back); yield return s.Wait(.1f); }
        static IEnumerator Cover(Stage s, Color c, float r = .95f) { var d = s.Dome(V(0, 0, s.Mine * .75f), r, c, Light); d.t.localScale = V(1.25f, .95f, .7f) * r; s.Sound("shield", d.t.localPosition); yield return s.Open(d, .5f); d.P = new Vector4(0, .3f, -s.Mine, 1); yield return s.Over(.6f, t => d.P = new Vector4(Mathf.Sin(t * 5) * .5f, .3f, -s.Mine, 1 - t)); }
        /// <summary>Several small things fly to the cards in the opponent's hand.</summary>
        static IEnumerator AtHand(Stage s, string part, Color c, int n = 7) { var to = s.L(s.view.HandPoint(s.Foe)); for (int i = 0; i < n; i++) { var p = s.Part(part, s.Home + Up * .4f + UnityEngine.Random.insideUnitSphere * .1f, Rnd(.08f, .14f), UnityEngine.Random.rotation); p.Glow(c, .4f); s.Go(s.Fly(p.t, to + UnityEngine.Random.insideUnitSphere * .16f * s.Worn, Rnd(.1f, .35f), .7f, UnityEngine.Random.insideUnitSphere * 500)); s.After(.72f, () => s.Go(s.Fade(p, .25f))); yield return s.Wait(.05f); } s.Sound("dark", to); yield return s.Wait(.65f); s.Sparks(to, c, 25, .5f); }
        static IEnumerator Poof(Stage s, float size) { s.Sound("poof", s.Home); s.Puff(s.Home + Up * .2f, Color.white, 10, .3f * size + .1f, .15f, .15f, .5f, .9f); yield return s.Wait(.2f); }

        // ---- say no
        /// <summary>The card one step deeper in the chain, or what was just summoned, is stopped.</summary>
        static Vector3 Denied(Stage s) { var b = s.view.Below(s.cast); var k = b != null ? s.field.Of(b.uid) : null; if (!k) k = s.view.Victim(s.cast); if (!k) k = s.view.Attacker && s.view.Attacker.rec.ctrl != s.cast.player ? s.view.Attacker : s.view.Summoned; if (k && k.rec.ctrl != s.cast.player || k && b != null) return s.Foot(k); return b != null ? s.L(b.from) : s.Row(s.Foe, true); }
        static IEnumerator Deny(Stage s, Color c) { var at = Denied(s); s.Sound("negate", at); var r = s.Flat(Sheet.Circle, at, .42f, c, c, new Vector4(4, -2, 0, 0)); yield return s.Open(r, .3f); s.Bolt(s.Home + Up * .5f, at + Up * .3f, c); s.Shards("scherbe", at + Up * .3f, 7, .07f, .8f, c); s.Ring(at + Up * .3f, .5f, c, .4f, Vector3.back); yield return s.Wait(.35f); }

        // ---- graveyard
        static IEnumerator Fog(Stage s, float dim = .4f) { s.Dim(dim); s.Sound("ghost", s.Home); for (int i = 0; i < 9; i++) { s.Puff(V(Rnd(-.7f, .7f), .06f, s.Mine * Rnd(.1f, .8f)), Hex("8fb8a2"), 2, .4f, .2f, .02f, .15f, 2f); yield return s.Wait(.05f); } }
        static readonly string[] Stones = { "grabstein1", "grabstein2", "grabstein3", "grabstein4" };
        /// <summary>Like Rise, for things in a group that walks along.</summary>
        static IEnumerator RiseIn(Stage s, Part p, Transform g, float time) { var h = p.home; p.Floor(s.Ground); var q = p.t.localRotation; int n = 0; yield return s.Over(time, t => { if (!p.Alive) return; p.t.localPosition = h - Up * 1.15f * p.size * (1 - Stage.Back(t)); p.t.localRotation = q * Quaternion.Euler(0, 0, Mathf.Sin(t * 38) * 3 * (1 - t)); if (++n % 6 == 0) s.Puff(s.L(g.TransformPoint(h)) + Up * .02f, Hex("6a5846"), 1, .14f, .06f, .05f, .12f, .8f); }); }
        /// <summary>A heap of earth breaks open under the monster, and what stays as long as the card that brought it back is one small gravestone: behind it at the edge of its place, where it is in nobody's way.</summary>
        static void Yard(Stage s, FieldCard k, bool quick, Color? glow = null)
        {
            if (!k || s.group) return; var c = glow ?? Ghost; var g = s.group = s.Follow(k); float away = -Stage.Side(s.view.me); var stone = s.Part(Stones[Mathf.Abs(k.rec.uid) % 4], V(.17f * away, 0, .15f * away), .15f, away > 0 ? 8 : 188, null, g); stone.Edge(c); s.Go(RiseIn(s, stone, g, quick ? .3f : .8f)); s.Sound("rock", s.L(g.position));
            if (!quick) { var hill = s.Part("grabhuegel", Up * -.01f, .34f, 0, null, g); s.Go(RiseIn(s, hill, g, .5f)); s.After(2.2f, () => s.Go(Sinks(s, hill))); for (int i = 0; i < 4; i++) { int n = i; s.After(n * .16f, () => { if (g) s.Dust(g.localPosition + On(n * 1.6f, .12f), .16f); }); } }
            s.Always(dt => { if (g && UnityEngine.Random.value < dt * .8f) s.Puff(g.localPosition + On(Rnd(0, 6.3f), Rnd(.08f, .2f), .01f), Hex("8fcdb0", .7f), 1, .12f, .03f, .01f, .04f, 2f); });
        }
        /// <summary>The earth settles again: nothing is left of the heap.</summary>
        static IEnumerator Sinks(Stage s, Part p) { if (!p.Alive) yield break; var at = p.t.localPosition; yield return s.Over(1.2f, t => { if (p.Alive) { p.t.localPosition = at + Up * -.3f * p.size * t; p.Dissolve = Mathf.Clamp01(t * 1.6f - .6f); } }); if (p.Alive) p.Dissolve = 1; }
        /// <summary>Now and then a little ghost peeps out behind a stone.</summary>
        static IEnumerator Spook(Stage s, Vector3 at) { var g = s.Part("geist", at, .2f, s.ToEye(at)); g.Dissolve = 1; g.Floor(s.Ground); s.Go(s.Over(.5f, t => g.Dissolve = 1 - t * .9f)); yield return s.Over(2.4f, t => { if (g.Alive) g.t.localPosition = at + Up * (-.1f + Mathf.Sin(t * 3.14f) * .22f) + g.t.localRotation * Vector3.right * Mathf.Sin(t * 9) * .02f; }); yield return s.Fade(g, .4f); }
        static IEnumerator FromGrave(Stage s, FieldCard k)
        {
            var at = s.Foot(k); s.spot = at; Yard(s, k, false); s.Sound("rock", at); var crack = s.Flat(Sheet.Crack, at, .45f, Ghost, Black, new Vector4(2.2f, 0, 0, 0)); s.Go(s.Open(crack, .5f)); for (int i = 0; i < 3; i++) { var h = s.Part("knochenhand", at + On(i * 2.1f + .4f, .17f), .3f, Rnd(0, 360)); s.After(.25f + i * .12f, () => s.Go(Wave(s, h))); }
            yield return s.Wait(.45f); k.rise = true; s.Sound("ghost", at); var l = s.Pillar(at, .28f, 1.2f, Ghost * .8f, 1.5f); s.Go(s.Open(l, .4f)); s.Go(k.Settle()); s.Shake(new[] { k }, .003f); yield return s.Wait(.6f); k.shake = 0; s.Go(s.Open(l, .8f, 0)); float t0 = Time.time; while (!k.Settled && Time.time - t0 < 4) yield return null; s.Go(s.Open(crack, .6f, 0));
        }
        static IEnumerator Wave(Stage s, Part h) { yield return s.Rise(h, .35f, .8f); var q = h.t.localRotation; yield return s.Over(.6f, t => { if (h.Alive) h.t.localRotation = q * Quaternion.Euler(0, 0, Mathf.Sin(t * 14) * 16); }); var p = h.t.localPosition; yield return s.Over(.35f, t => { if (h.Alive) h.t.localPosition = p + Up * -.35f * t * t; }); h.Dissolve = 1; }
        static IEnumerator FromCircle(Stage s, FieldCard k, Color c) { var at = s.Foot(k); s.Sound("magic", at); var r = s.Flat(Sheet.Circle, at, .42f, c, c, new Vector4(5, 1, 0, 0)); var l = s.Pillar(at, .3f, 1.3f, c, 1.4f); yield return s.All(s.Open(r, .35f), s.Open(l, .35f)); s.Go(k.Settle()); while (!k.Settled) yield return null; s.Go(s.Open(l, .4f, 0)); yield return s.Open(r, .3f, 0); }
        static IEnumerator FromRift(Stage s, FieldCard k) { var at = s.Foot(k); s.Sound("warp", at); var r = s.Stand(Sheet.Rift, at - Up * .02f, .9f, 1.05f, Violet, Hex("1a0b33"), new Vector4(.42f, 0, 0, 0)); r.t.localPosition += r.t.localRotation * Vector3.forward * .12f; yield return s.Open(r, .35f); s.Go(k.Settle()); s.Sparks(at + Up * .4f, Violet, 25, .8f); while (!k.Settled) yield return null; yield return s.Open(r, .35f, 0); }

        // ---- back to the hand / deck
        static IEnumerator ToHand(Stage s, FieldCard k) => Stage.Travel(k, s.view.HandPoint(k.rec.owner), .6f * s.U, .75f / s.speed);
        static IEnumerator ToDeck(Stage s, FieldCard k) => Stage.Travel(k, s.view.PilePoint(k.rec.owner, Zone.Deck), .6f * s.U, .75f / s.speed);

        // ---- control: strings from above
        /// <summary>Something floats over the monster and holds it on strings; then it walks to the other side like a puppet.</summary>
        static Show Strings(string part, Color c, Action<Stage, Part> more = null) => new Show { open = s => StringsOpen(s, part, c, more), close = s => s.Wait2(.7f) };
        static IEnumerator Wait2(this Stage s, float t) { yield return s.Wait(t); }
        static IEnumerator StringsOpen(Stage s, string part, Color c, Action<Stage, Part> more)
        {
            var k = s.Target; var at = s.Foot(k); float h = s.Tall(k) + .42f; s.Dim(.3f); var g = k ? s.Follow(k) : s.Group("x", at); var p = s.a = s.Part(part, Up * (h + .7f), part == "gehirn" ? .27f : .42f, 0, null, g); p.Glow(c, .5f).Edge(c); s.Sound("control", at); yield return s.Fly(p.t, Up * h, 0, .5f); more?.Invoke(s, p);
            for (int i = 0; i < 4; i++) { float a = i * 1.57f + .78f; int n = i; var top = On((n % 2) * 1.57f + (n / 2) * 3.14f, .38f); s.Thread(() => p.Alive ? s.L(p.t.TransformPoint(top)) : at, () => g.localPosition + On(a, s.Wide(k) * .7f, s.Tall(k) * (n % 2 == 0 ? .75f : .35f)), c, .022f); }
            s.Always(_ => { if (p.Alive) p.t.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 5) * 13, 0, Mathf.Cos(Time.time * 4.1f) * 13); }); if (k) s.Go(s.Over(1f, t => k.Light(c, Mathf.Sin(t * 3.14f)))); if (k) k.shake = .006f; yield return s.Wait(.85f); if (k) k.shake = 0;
        }
    }
}
