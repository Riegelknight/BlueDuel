using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Two small points on the bare hand and nothing else: the index finger grips (the blue tip that is always there), the middle finger says no (red tip, it wakes up a little as the thumb comes near).
    /// The user wants no drawn hand over the real one. Only for the hand that plays, never with controllers.
    /// </summary>
    public class HandSigns
    {
        const float Dot = .0065f; Transform no, halo; Material haloMat; float seen, near, beat;
        /// <summary>How far the red tip has woken up.</summary>
        public float No => seen * near; public bool Shown => no && no.gameObject.activeSelf;
        public void Tick(Rig rig)
        {
            float dt = Clock.Delta; bool on = rig.Bare && rig.RightTracked; if (!on) { seen = 0; if (Shown) { no.gameObject.SetActive(false); halo.gameObject.SetActive(false); } return; }
            if (!no) { no = Look.Prim(PrimitiveType.Sphere, null, Vector3.zero, Vector3.one * Dot, Look.Red).transform; no.name = "Mittelfinger"; haloMat = Fx.Mat(0, Look.Red); halo = Fx.Quad("Mittelfinger Schein", null, haloMat).transform; }
            if (!Shown) { no.gameObject.SetActive(true); halo.gameObject.SetActive(true); } var eye = rig.Cam.transform; seen = Mathf.MoveTowards(seen, 1, dt * 5); if (rig.MiddleTapped) beat = 1; beat = Mathf.MoveTowards(beat, 0, dt * 2.8f);
            near = Mathf.Lerp(near, Mathf.InverseLerp(.06f, .022f, rig.MiddleGap), 1 - Mathf.Exp(-dt * 14)); no.position = rig.MiddleTip; no.localScale = Vector3.one * (Dot * seen * (1 + near * .5f + beat * .5f));
            halo.position = rig.MiddleTip; halo.rotation = Quaternion.LookRotation(rig.MiddleTip - eye.position, eye.up); halo.localScale = Vector3.one * (.022f + near * .014f + beat * .03f); var c = Look.Red * 1.25f; c.a = seen * (.16f + near * .5f + beat * .3f); haloMat.SetColor("_BaseColor", c);
        }
    }
}
