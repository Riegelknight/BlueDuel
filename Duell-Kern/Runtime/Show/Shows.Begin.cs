using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>The first moment of a duel, the call before the first card.</summary>
    public static partial class Shows
    {
        /// <summary>Where a player really stands right now, on the ground.</summary>
        static Vector3 Feet(Stage s, int p) { return s.L(s.field.Under(p)); }
        /// <summary>From both players light runs over the ground to the middle, the word falls down letter by letter, the last sign strikes.</summary>
        /// <summary>stands: called when the word has slammed into its place.</summary>
        public static IEnumerator Begin(Stage s, int me, string word, Action stands = null)
        {
            Color a = Hex("5fe3d6", 1.6f), b = Hex("ff6a4a", 1.6f); Color Of(int p) => p == me ? a : b; s.Dim(.55f); s.Sound("charge", Vector3.zero);
            yield return s.Over(.55f, t => { for (int p = 0; p < 2; p++) { var x = Feet(s, p) * (1 - t * t) + Up * .04f; s.Sparks(x, Of(p), 5, .18f, .05f, .03f, .5f); } });
            var big = s.Flat(Sheet.Circle, Vector3.zero, 1.1f, Gold, Gold, new Vector4(8, .6f, 0, 0)); s.Go(s.Open(big, .6f)); s.Sound("power", Vector3.zero); s.Ring(Up * .02f, 1.2f, Light, .6f); s.Sparks(Up * .1f, Light, 40, 1.2f); var dome = s.Dome(Vector3.zero, 1.5f, a, b); s.Go(s.Open(dome, .4f)); s.Go(s.Shut(dome, .5f, .5f));
            yield return Letters(s, word, V(0, (Cockpit.On ? 2.5f : 1.6f) / s.U, 0), .34f, Gold, .085f, true, 1.5f, stands); s.Go(s.Shut(big, .4f, .6f)); s.Dim(0); yield return s.Wait(.35f);
        }
        /// <summary>A word out of single letters that fall into their places, readable for the player at this headset. The last one strikes like a hammer.</summary>
        static IEnumerator Letters(Stage s, string word, Vector3 at, float h, Color c, float gap, bool slam, float stay = .55f, Action stands = null)
        {
            var g = s.Group("Wort", at); g.localRotation = s.ToEye(at); var l = new List<TextMeshPro>(); var x = new List<float>(); float sum = 0;
            foreach (char ch in word) { var t = Look.Text(g, Vector3.zero, new Vector2(h * 1.6f, h * 1.3f), h, ch.ToString(), c); t.enableAutoSizing = false; t.fontSize = h * 1000; t.fontStyle = FontStyles.Bold; t.outlineWidth = .16f; t.outlineColor = new Color32(60, 24, 0, 255); t.alpha = 0; Look.Wrap(t, false); float w = Mathf.Max(h * .3f, t.GetPreferredValues(ch.ToString()).x * .01f + h * .04f); x.Add(sum + w / 2); sum += w; l.Add(t); }
            float fit = Mathf.Min(1, 1.55f / Mathf.Max(.1f, sum)); g.localScale = Vector3.one * fit; int n = l.Count;
            for (int i = 0; i < n; i++)
            {
                bool last = slam && i == n - 1; if (last) yield return s.Wait(.16f); var t = l[i]; var to = V(x[i] - sum / 2, 0, 0); float high = last ? 1.5f : .5f; s.Go(s.Over(last ? .13f : .2f, k => { if (!t) return; t.alpha = Mathf.Clamp01(k * 2); t.transform.localPosition = to + Up * high * (1 - k * k); t.transform.localScale = Vector3.one * .01f * Mathf.Lerp(last ? 4 : 1.8f, 1, k * k); })); if (!last) { s.Sound("drum", at); yield return s.Wait(gap); continue; }
                yield return s.Wait(.13f); stands?.Invoke(); s.Sound("boom", at); s.Sound("thunder", at); s.Ring(at, 1.3f, Light, .6f, g.localRotation * Vector3.back); s.Ring(Up * .02f, 1.8f, c, .8f); s.Sparks(at, c, 80, 1.8f, .05f, .4f); for (int k = 0; k < 4; k++) s.Bolt(On(k * 1.57f + .6f, 1.5f, 2.1f), On(k * 1.57f + .6f, .9f), Light, .1f, .4f);
                s.Go(s.Over(.3f, k => { if (g) g.localPosition = at + UnityEngine.Random.insideUnitSphere * .035f * (1 - k); }));
            }
            yield return s.Wait(stay); s.Go(s.Over(.4f, k => { for (int i = 0; i < n; i++) if (l[i]) { l[i].alpha = 1 - k; l[i].transform.localPosition = V((x[i] - sum / 2) * (1 + k * .5f), k * .12f, -k * .25f); } if (k >= 1 && g) UnityEngine.Object.Destroy(g.gameObject); })); yield return s.Wait(.25f);
        }
        /// <summary>How many turns are left until a card wins the duel by itself: a bell, the number, sand that runs.</summary>
        public static IEnumerator Countdown(Stage s, int left)
        {
            var at = V(0, .85f, 0); s.Dim(.4f); s.Sound("bell", at); var r = s.Round(Sheet.Circle, at, .42f, s.ToEye(at) * Vector3.back, Violet, Gold, new Vector4(12, -.6f, 0, 0)); s.Go(s.Open(r, .35f)); var g = s.Part("sanduhr", at + s.ToEye(at) * V(-.55f, -.2f, 0), .4f, s.ToEye(at)); s.Go(s.Pop(g, .3f)); s.Go(s.Over(1.1f, t => { if (g.Alive) g.t.localRotation = s.ToEye(at) * Quaternion.Euler(0, 0, 180 * Stage.Ease(Mathf.Clamp01(t * 1.6f))); })); s.Say(at, left.ToString(), left <= 3 ? Blood : Gold, .34f, 1.3f); s.Sparks(at, Violet, 24, .6f); yield return s.Wait(1f); s.Go(s.Fade(g, .3f)); yield return s.Open(r, .3f, 0);
        }
    }
}
