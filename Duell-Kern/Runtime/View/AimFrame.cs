using UnityEngine;

namespace Duell
{
    /// <summary>Shows what the hand points at right now: a bright frame around a card, a ring on the place of a monster, as large as the place. It says nothing about what the card can do.</summary>
    public class AimFrame
    {
        const float Wide = 1.2f, High = CardObj.Ratio + .2f; readonly Transform root, frame, ring; readonly Material frameMat, ringMat; FieldCard last; float on; bool through;
        public AimFrame(Transform parent)
        {
            root = new GameObject("Zielrahmen").transform; root.SetParent(parent, false); frameMat = Fx.Mat(5, Color.white); frameMat.SetFloat("_Size", Wide / High); frame = Fx.Quad("Rahmen", root, frameMat).transform; ringMat = Fx.Mat(1, Color.white); ringMat.SetFloat("_Size", .92f); ring = Fx.Quad("Ring", root, ringMat).transform; root.gameObject.SetActive(false);
        }
        bool person;
        /// <param name="behind">a monster stands before it: the mark shines through</param>
        /// <param name="clear">an own card: only the line around it, no veil over the picture that is looked at through the back</param>
        /// <param name="feet">the opponent is pointed at: the same ring lies on the ground under their feet, wide metres across</param>
        public void Tick(FieldCard c, Color color, Vector3 eye, bool behind = false, Vector3? feet = null, float wide = 1, bool clear = false)
        {
            if (feet is Vector3 at)
            {
                if (!person) { person = true; on = 0; root.gameObject.SetActive(true); frame.gameObject.SetActive(false); ring.gameObject.SetActive(true); } last = null; on = Mathf.MoveTowards(on, 1, Clock.Delta * 9);
                ring.SetPositionAndRotation(at + Vector3.up * .03f, Quaternion.Euler(90, 0, 0)); ring.localScale = Vector3.one * (wide * (1.25f - .25f * Fx.Ease(on))); color *= 1.1f; color.a = on; ringMat.SetColor("_BaseColor", color); return;
            }
            person = false;
            bool some = c && !c.dying; if (root.gameObject.activeSelf != some) root.gameObject.SetActive(some); if (!some) { last = null; return; } if (c != last) { last = c; on = 0; }
            if (behind != through) { through = behind; frameMat.SetFloat("_ZTest", behind ? 8 : 4); ringMat.SetFloat("_ZTest", behind ? 8 : 4); }
            on = Mathf.MoveTowards(on, 1, Clock.Delta * 9); bool figure = c.Figure; if (frame.gameObject.activeSelf == figure) frame.gameObject.SetActive(!figure); if (ring.gameObject.activeSelf != figure) ring.gameObject.SetActive(figure); float e = 1.25f - .25f * Fx.Ease(on); color *= 1.1f; color.a = on;
            if (figure) { ring.SetPositionAndRotation(c.Ground + Vector3.up * .03f, Quaternion.Euler(90, 0, 0)); ring.localScale = Vector3.one * (c.Span * e); ringMat.SetColor("_BaseColor", color); return; }
            var t = c.card.root; float w = Mathf.Abs(t.lossyScale.x); var n = t.forward; if (Vector3.Dot(n, eye - t.position) < 0) n = -n; frame.SetPositionAndRotation(t.position + n * .006f, t.rotation); frame.localScale = new Vector3(w * Wide * e, w * High * e, 1); frameMat.SetColor("_BaseColor", color); frameMat.SetFloat("_Cut", clear ? -1 : 2);
        }
        public void Dispose() { Object.Destroy(frameMat); Object.Destroy(ringMat); if (root) Object.Destroy(root.gameObject); }
    }
}
