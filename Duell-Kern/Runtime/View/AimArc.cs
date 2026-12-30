using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// While the player chooses what a monster shall attack: an arc from the monster to the spot on the ground that is pointed at, with arrows running along it.
    /// Near a target it snaps onto it, and the ring at its end closes around the target.
    /// </summary>
    public class AimArc
    {
        const int Strip = 28, Most = 26; readonly Transform root, ring, foot; readonly Mesh mesh; readonly Material band, ringMat, footMat; readonly List<Vector3> v = new List<Vector3>(); readonly List<Color> c = new List<Color>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> tri = new List<int>();
        float on, run, wide = .3f, snap; Vector3 from, end, ground; Color tone; bool fresh = true;
        public AimArc(Transform parent)
        {
            root = new GameObject("Angriffsbogen").transform; root.SetParent(parent, false); mesh = new Mesh { name = "Angriffsbogen" }; mesh.MarkDynamic(); band = Fx.Mat(0, Color.white, .5f); var g = new GameObject("Pfeile"); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = band; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringMat = Fx.Mat(1, Color.white); ring = Fx.Quad("Ziel", root, ringMat).transform; ring.localRotation = Quaternion.Euler(90, 0, 0); footMat = Fx.Mat(1, Color.white); foot = Fx.Quad("Start", root, footMat).transform; foot.localRotation = Quaternion.Euler(90, 0, 0); root.gameObject.SetActive(false);
        }
        /// <summary>start: under the attacker. goal: where the arc ends. below: the spot on the ground for the ring, size: how large it is. snapped: it holds on to a target.</summary>
        public void Tick(bool want, Vector3 start, Vector3 goal, Vector3 below, float size, bool snapped, Color color)
        {
            float dt = Clock.Delta; on = Mathf.MoveTowards(on, want ? 1 : 0, dt * 6); if (root.gameObject.activeSelf != on > 0) root.gameObject.SetActive(on > 0); if (on <= 0) { fresh = true; return; }
            if (want)
            {
                if (fresh) { end = ground = start; tone = color; wide = size; fresh = false; }
                float k = 1 - Mathf.Exp(-dt * (snapped ? 20 : 30)); from = start; end = Vector3.Lerp(end, goal, k); ground = Vector3.Lerp(ground, below, k); wide = Mathf.Lerp(wide, size, k); tone = Color.Lerp(tone, color, 1 - Mathf.Exp(-dt * 14)); snap = Mathf.MoveTowards(snap, snapped ? 1 : 0, dt * 6);
            }
            Build(dt); float beat = .5f + .5f * Mathf.Sin(Clock.Now * 7); var a = tone * 1.3f; a.a = on; root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            ring.position = ground + Vector3.up * .025f; ring.localScale = Vector3.one * wide * (1 + (.12f * beat + .25f * (1 - on)) * snap); ringMat.SetColor("_BaseColor", a); ringMat.SetFloat("_Size", .92f); foot.position = from + Vector3.up * .02f; foot.localScale = Vector3.one * .4f; a.a = on * .6f; footMat.SetColor("_BaseColor", a); footMat.SetFloat("_Size", .92f);
        }
        void Build(float dt)
        {
            v.Clear(); c.Clear(); uv.Clear(); tri.Clear(); Vector3 a = from + Vector3.up * .05f, b = end + Vector3.up * .03f; float len = Vector3.Distance(a, b); if (len < .05f) { mesh.Clear(); return; } float high = Mathf.Clamp(len * .3f, .1f, 1.1f);
            Vector3 At(float t) => Vector3.Lerp(a, b, t) + Vector3.up * (4 * t * (1 - t) * high); Vector3 Way(float t) => (b - a + Vector3.up * (4 * (1 - 2 * t) * high)).normalized; var flat = Vector3.ProjectOnPlane(b - a, Vector3.up); var side = flat.sqrMagnitude > 1e-5f ? Vector3.Cross(Vector3.up, flat).normalized : Vector3.right;
            // both ends fade; the band underneath is only a hint of light
            float Seen(float t) => on * Mathf.Clamp01(Mathf.Min(t * 7, (1 - t) * 10 + .25f)); void P(Vector3 p, float alpha) { v.Add(p); uv.Add(new Vector2(.5f, .5f)); c.Add(new Color(tone.r, tone.g, tone.b, alpha)); } void Quad(int q) { tri.Add(q); tri.Add(q + 1); tri.Add(q + 2); tri.Add(q); tri.Add(q + 2); tri.Add(q + 3); }
            for (int i = 0; i <= Strip; i++) { float t = i / (float)Strip; var p = At(t); P(p - side * .035f, Seen(t) * .28f); P(p + side * .035f, Seen(t) * .28f); if (i == 0) continue; int n = v.Count; tri.Add(n - 4); tri.Add(n - 3); tri.Add(n - 1); tri.Add(n - 4); tri.Add(n - 1); tri.Add(n - 2); }
            int count = Mathf.Clamp(Mathf.RoundToInt((len + high) / .24f), 3, Most); run = Mathf.Repeat(run + dt * 1.5f / Mathf.Max(.3f, len + high) * count, 1); const float L = .13f, W = .085f, B = .07f;
            for (int i = 0; i < count; i++) { float t = (i + run) / count, s = Seen(t); var d = Way(t); var p = At(t); var tip = p + d * L * .5f; foreach (int x in new[] { -1, 1 }) { var wing = p - d * L * .5f + side * (W * x); int n = v.Count; P(tip, s); P(wing, s); P(wing - d * B, s); P(tip - d * B, s); Quad(n); } }
            mesh.Clear(); mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
        }
        public void Dispose() { Object.Destroy(mesh); Object.Destroy(band); Object.Destroy(ringMat); Object.Destroy(footMat); if (root) Object.Destroy(root.gameObject); }
    }
}
