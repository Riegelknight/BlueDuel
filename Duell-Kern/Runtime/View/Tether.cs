using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The band of light between a card that somebody reads in the hand and the place on the field it comes from: under the monster on the ground, or at the card itself.
    /// Small lights run along it from the field into the hand, so that everybody sees at a glance that this is no hand card. Mint is this player, coral the other one.
    /// </summary>
    public class Tether
    {
        const int N = 20; readonly Transform root, foot; readonly LineRenderer line; readonly Material band, ring, dot; readonly Transform[] dots = new Transform[4]; readonly Color tone; readonly Vector3[] pts = new Vector3[N]; float reach, size;
        public Tether(Color c, string name = "Leseband")
        {
            tone = c * 1.4f; tone.a = 1; root = new GameObject(name).transform; band = Look.Mat(tone); var g = new GameObject("Band"); g.transform.SetParent(root, false); line = g.AddComponent<LineRenderer>(); line.sharedMaterial = band; line.useWorldSpace = true; line.positionCount = N; line.numCapVertices = 2; line.alignment = LineAlignment.View; line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.widthCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(.5f, .55f), new Keyframe(1, .3f)); ring = Fx.Mat(1, tone); foot = Fx.Quad("Fuss", root, ring).transform; foot.localRotation = Quaternion.Euler(90, 0, 0); dot = Fx.Mat(0, tone, 1); for (int i = 0; i < dots.Length; i++) dots[i] = Fx.Quad("Licht", root, dot).transform;
        }
        /// <summary>on: 0..1 how much of it is there. ground = the place on the field, width = how large the ring there is.</summary>
        public void Tick(Vector3 ground, Vector3 hand, float width, float on, Vector3 eye)
        {
            reach = Mathf.Clamp01(on); bool seen = reach > .01f; if (root.gameObject.activeSelf != seen) root.gameObject.SetActive(seen); if (!seen) return; ground += Vector3.up * .02f; float len = Vector3.Distance(ground, hand), t = Clock.Now;
            Vector3 At(float k) => Vector3.Lerp(ground, hand, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * len * .1f);
            for (int i = 0; i < N; i++) pts[i] = At(1 - (1 - i / (N - 1f)) * reach); line.SetPositions(pts); line.widthMultiplier = Mathf.Max(.011f, Vector3.Distance(eye, (ground + hand) / 2) * .0065f) * (1 + .15f * Mathf.Sin(t * 5));      // grows out of the hand down to the field
            size = Mathf.Lerp(.55f, 1, Mathf.Repeat(t * .7f, 1)); foot.position = ground; foot.localScale = Vector3.one * width * size * reach; var c = tone; c.a = (1.2f - size) * 1.5f * reach; ring.SetColor("_BaseColor", c); ring.SetFloat("_Size", .9f);
            for (int i = 0; i < dots.Length; i++) { float k = Mathf.Repeat(t * .55f + i / (float)dots.Length, 1); var p = At(k); bool there = k > 1 - reach; dots[i].position = p; dots[i].rotation = Quaternion.LookRotation(p - eye); dots[i].localScale = Vector3.one * (there ? Mathf.Max(.06f, Vector3.Distance(eye, p) * .035f) * Mathf.Sin(k * Mathf.PI) : 0); }
        }
        public void Dispose() { Object.Destroy(ring); Object.Destroy(dot); if (root) Object.Destroy(root.gameObject); }
        /// <summary>Waves around a card that appears in the hand, or goes away again.</summary>
        public static void Waves(Vector3 at, Vector3 eye, Color c, float w) { var n = (eye - at).normalized; if (!Runner.I) return; for (int i = 0; i < 3; i++) Runner.I.StartCoroutine(One(at, w * (1.4f + i * .8f), c * (1.3f - i * .25f), i * .09f, n)); }
        static System.Collections.IEnumerator One(Vector3 at, float size, Color c, float later, Vector3 n) { for (float t = 0; t < later; t += Clock.Delta) yield return null; Fx.Ring(at, size, c, .5f * Mathf.Max(1, Time.timeScale), n); }
    }

    /// <summary>Which card hangs on which monster (equipped, or brought back by it): a band between the two on the ground, as long as one of them is pointed at or read. Its lights run from the card to the monster.</summary>
    public class Bonds
    {
        class One { public Tether band; public float on; public Vector3 from, to; public float wide; public bool want; }
        readonly Dictionary<int, One> all = new Dictionary<int, One>(); readonly List<int> gone = new List<int>();
        public void Tick(FieldView field, FieldCard at, Vector3 eye)
        {
            foreach (var b in all.Values) b.want = false;
            if (at && !at.dying) foreach (var c in field.cards.Values)
            {
                if (!c || c.dying || c.rec.equip < 0) continue; var m = field.Of(c.rec.equip); if (!m || c != at && m != at) continue;
                if (!all.TryGetValue(c.rec.uid, out var b)) all[c.rec.uid] = b = new One { band = new Tether(Look.Hex("#FFC857"), "Kartenband") }; b.want = true; b.from = c.Ground; b.to = m.Ground + Vector3.up * .02f; b.wide = c.Span;
            }
            foreach (var p in all) { var b = p.Value; b.on = Mathf.MoveTowards(b.on, b.want ? 1 : 0, Clock.Delta / .2f); b.band.Tick(b.from, b.to, b.wide, Fx.Ease(b.on), eye); if (!b.want && b.on <= 0) gone.Add(p.Key); }
            foreach (int u in gone) { all[u].band.Dispose(); all.Remove(u); } gone.Clear();
        }
        public void Dispose() { foreach (var b in all.Values) b.band.Dispose(); all.Clear(); }
    }

    /// <summary>What the other player reads right now: the card in their hand, visible from both sides, and the band to its place.</summary>
    public class FoeReads
    {
        CardObj card; Tether band; float on; bool want; int uid = -1, id; Vector3 ground; float width = .3f;
        public int Uid => want ? uid : -1; public CardObj Card => card;
        public void Tell(int newUid) { want = newUid >= 0; if (want && newUid != uid) { uid = newUid; card?.Dispose(); card = null; on = 0; } }
        /// <summary>field: the card on the field, if it is still there. hand: the tip of the other player's free hand.</summary>
        public void Tick(FieldCard field, Pose hand, Vector3 eye, Vector3 foeEye)
        {
            if (field && !field.dying) { ground = field.Ground; width = field.Span; } else if (card == null) { on = 0; return; }
            on = Mathf.MoveTowards(on, want ? 1 : 0, Clock.Delta / .35f); if (on <= 0 && !want) { if (card != null) { card.Dispose(); card = null; band.Dispose(); band = null; uid = -1; } return; }
            int now = field && field.rec.faceUp ? field.rec.id : field ? 0 : id; if (card == null) { id = now; card = new CardObj(null, .1f, id) { Dissolve = 1 }; card.Both(); band ??= new Tether(Look.Coral); card.root.position = hand.position + Vector3.up * .08f; Tether.Waves(card.root.position, eye, Look.Coral, .1f); Sfx.Play("draw", hand.position); } else if (now != id && field) { id = now; card.Set(id); card.Both(); }
            float e = Fx.Ease(on), w = Mathf.Lerp(.05f, .13f, e); var to = hand.position + Vector3.up * (w * CardObj.Ratio * .5f + .005f); card.root.position = Vector3.Lerp(card.root.position, to, 1 - Mathf.Exp(-Clock.Delta * 20)); var d = card.root.position - foeEye; if (d.sqrMagnitude > 1e-4f) card.root.rotation = Quaternion.LookRotation(d);
            card.root.localScale = Vector3.one * w; card.Dissolve = 1 - e; if (on >= 1) card.Rim(Look.Coral); band.Tick(ground, card.root.position - Vector3.up * w * .7f, width, e, eye);
        }
        public void Dispose() { card?.Dispose(); card = null; band?.Dispose(); band = null; want = false; uid = -1; }
    }
}
