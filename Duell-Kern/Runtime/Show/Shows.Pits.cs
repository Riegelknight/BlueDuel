using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Duell
{
    /// <summary>Two traps that hit the ground itself: the bottomless pit and the great blue explosion.</summary>
    public static partial class Shows
    {
        // ================================================================== Bottomless Trap Hole
        /// <summary>A crack runs around the monster until it is a circle; it stands on the slab that will go down with it.</summary>
        static IEnumerator Swallow(Stage s, FieldCard k)
        {
            var at = s.spot = s.Foot(k); at.y = 0; float r = Mathf.Clamp(s.Wide(k) * 1.25f, .42f, .6f); s.Dim(.45f); s.Sound("rock", at); if (k) k.shake = .006f; var c = Chasm.Make(s, at, r, Mathf.Clamp(s.Tall(k) * .8f, .95f, 1.3f)); s.own = c; bool round = false;
            yield return s.Over(1.05f, t => { if (!c) return; c.Crumble(t); if (!round && t > Chasm.Closed) { round = true; s.Sound("snap", at); s.Puff(at + Up * .02f, Hex("5a4a8a"), 5, .2f, r * .8f, .2f, .25f, 1.2f); } }); if (k) k.shake = 0;
        }
        /// <summary>Several can be hit at once: every other one gets a pit of its own.</summary>
        static IEnumerator Swallowed(Stage s, FieldCard k)
        {
            var c = s ? s.own as Chasm : null; if (!s) { k.Gone = 1; yield break; } var d = c ? s.Foot(k) - c.transform.localPosition : Up; d.y = 0; if (!c || d.magnitude > .2f) { var first = c; yield return Swallow(s, k); var mine = s.own as Chasm; if (first) { s.own = first; s.Go(Late()); IEnumerator Late() { yield return s.Wait(1.5f); if (mine) yield return mine.Shut(s); } } c = mine; }
            if (c) yield return c.Take(s, k); else yield return s.Fall(k);
        }
        static IEnumerator Shut_(Stage s) { yield return s.Wait(.35f); if (s.own is Chasm c && c) yield return c.Shut(s); }

        // ================================================================== Torrential Tribute
        static readonly Color Torch = Hex("7fe6ff", 1.5f), Sea = Hex("0a4fa8");
        /// <summary>Where the monster has just come down (else out of the trap itself) the ground bursts: a blue flame shoots up and outwards in many jets, and a wall of fire runs over the whole field.</summary>
        static IEnumerator Torrent(Stage s)
        {
            var k = s.view.Summoned; var at = k && k.IsMonster ? s.Foot(k) : s.Home; at.y = 0; s.spot = at; s.Dim(.45f); s.Sound("charge", at); s.Shake(s.Everyone.Where(x => x.IsMonster), .008f);
            var crack = s.Flat(Sheet.Crack, at, .75f, Torch, Black, new Vector4(3, 0, 0, 0)); s.Go(s.Open(crack, .4f)); var glow = s.Flat(Sheet.Rays, at, .5f, Torch, Sea, new Vector4(12, 1, 0, 0)); s.Go(s.Open(glow, .4f)); yield return s.Wait(.42f);
            s.Sound("boom", at); s.Sound("fire", at); s.Sound("wave", at); s.Go(s.Shut(glow, .1f, .3f)); s.Go(s.Shut(crack, .8f, .5f));
            // the ball of flame in the middle, the jets out of it, the wall that runs outwards. P.x eats holes into them until nothing is left
            Sheet Fire(int form, Mesh mesh, Color c, Color c2, int order) { var f = s.Add(new Sheet(form, mesh, s.transform, at, Vector3.one * .01f, c, c2, new Vector4(0, Rnd(0, 9), 0, 0), 1)); f.Order(order); return f; }
            var ball = Fire(Sheet.Fireball, Parts.Ball, Torch, Sea, 3); var jets = Fire(Sheet.Jets, Parts.Burst, Torch, Sea, 4); var wall = Fire(Sheet.Front, Parts.Tube, Torch, Sea, 2); jets.t.localRotation = Quaternion.Euler(0, Rnd(0, 360), 0); jets.Age = 0;
            void Eat(Sheet f, float v) { if (f.Alive) f.m.SetVector("_P", new Vector4(v, f.m.GetVector("_P").y, 0, 0)); }
            s.Go(s.Over(.95f, t => { if (!ball.Alive) return; ball.t.localScale = V(1, .85f, 1) * Mathf.Lerp(.06f, .62f, 1 - Mathf.Pow(1 - t, 3)); Eat(ball, Mathf.Clamp01((t - .2f) / .8f)); if (t >= 1) ball.Age = 0; }));
            s.Go(s.Over(1.25f, t => { if (!jets.Alive) return; float o = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / .45f), 3); jets.t.localScale = V(1.15f, 1.35f, 1.15f) * (.35f + .65f * o + .12f * t); jets.Age = Mathf.Clamp01(t / .3f); Eat(jets, Mathf.Clamp01((t - .3f) / .7f)); if (t >= 1) jets.Age = 0; }));
            s.Go(s.Over(FrontTime, t => { if (!wall.Alive) return; float r = Mathf.Lerp(.1f, FrontFar, t); wall.t.localScale = V(r, .42f * Mathf.Sin(Mathf.Min(1, t * 3) * 1.57f) * (1 - t * .45f), r); Eat(wall, Mathf.Clamp01((t - .55f) / .45f)); if (t >= 1) wall.Age = 0; }));
            s.Shards("stein1", at + Up * .05f, 14, .08f, 1.6f); s.Sparks(at + Up * .2f, Torch, 70, 2.2f, .045f, .1f, .5f); s.Sparks(at + Up * .1f, Color.white, 30, 1.6f, .03f); s.Puff(at + Up * .15f, Hex("3f8fd0"), 6, .4f, .25f, .5f, .6f, 1.2f); s.Ring(at + Up * .03f, 1.9f, Torch, .6f); yield return s.Wait(.08f);
        }
        const float FrontTime = .85f, FrontFar = 2.6f;
        /// <summary>The wall of fire reaches it, throws it up and away and burns it.</summary>
        static IEnumerator Torn(Stage s, FieldCard k)
        {
            if (!s) { k.Gone = 1; yield break; } var foot = s.Foot(k); var o = foot - s.spot; o.y = 0; float far = o.magnitude; yield return s.Wait(Mathf.Clamp01((far - .1f) / (FrontFar - .1f)) * FrontTime); if (!k) yield break; if (far < .05f) o = On(Rnd(0, 6.28f), .25f); else o = o.normalized * Rnd(.55f, .8f);
            float u = s ? s.U : 1; var p = k.transform.position; var q = k.transform.rotation; var dir = (s ? s.transform.TransformDirection(o) : o) * u; var axis = Vector3.Cross(Vector3.up, dir).normalized; k.Edges(Torch * 1.3f); if (s) { s.Sound("poof", foot); s.Sparks(foot + Up * .1f, Torch, 16, 1, .035f); }
            for (float t = 0; t < 1; t += Time.deltaTime * (s ? s.speed : 1) / .95f) { if (!k) yield break; k.transform.position = p + dir * t + Vector3.up * u * (1.55f * t - 1.15f * t * t); k.transform.rotation = Quaternion.AngleAxis(t * 150, axis) * q; k.Light(Torch, Mathf.Clamp01(t * 4) * .7f); k.Gone = Mathf.Clamp01((t - .25f) / .7f); yield return null; }
            k.Gone = 1;
        }
    }
}
