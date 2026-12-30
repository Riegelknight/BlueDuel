using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The own hands before the monsters: what is virtual and lies behind them is cut out closely, as behind the other player (Veil, same shader). Bare hands finger by finger, with a controller the fist around it.
    /// The forearm is worked out from head, hand and the size of the player, so its rim gets softer towards the elbow. What is within reach stays whole: the hand cards, the disk and what is held.
    /// </summary>
    public class OwnHands
    {
        const int Each = 19; public const int Parts = Each * 2; const float Reach = .8f, Fore = .26f;
        readonly Transform root; readonly Mesh mesh; readonly Material mat; readonly float[] seen = new float[2]; readonly Vector4[] j = new Vector4[Rig.Bones]; float tall;
        readonly System.Func<int, Vector4[], bool> joints;
        /// <param name="joints">the joints of a bare hand (Rig.Joints)</param>
        public OwnHands(System.Func<int, Vector4[], bool> joints = null)
        {
            this.joints = joints; mat = new Material(Shader.Find("Duell/Veil")) { renderQueue = 3900 }; mat.SetFloat("_Soft", .010f); mat.SetFloat("_Behind", .15f); var v = new Vector3[Parts * 4]; var t = new int[Parts * 6];
            for (int i = 0; i < Parts; i++) { for (int k = 0; k < 4; k++) v[i * 4 + k] = new Vector3(k % 2 * 2 - 1, k / 2 * 2 - 1, Veil.Parts + i); int[] q = { 0, 2, 1, 1, 2, 3 }; for (int k = 0; k < 6; k++) t[i * 6 + k] = i * 4 + q[k]; }
            mesh = new Mesh { name = "Haende", vertices = v, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 6) }; root = new GameObject("Eigene Haende Umriss").transform; root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r = root.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; root.gameObject.SetActive(false);
        }
        /// <summary>For the test.</summary>
        public bool On(int side) => root.gameObject.activeSelf && seen[side] > .5f; public Vector3 Elbow(int side) => Veil.to[Veil.Parts + side * Each];
        /// <summary>How big the player is, 1 = eyes at 1.68 m. eyes: standing in the common room, 0 = nobody has seen that yet, then the highest so far counts.</summary>
        public float Size(float eyes, float now) { tall = Mathf.Max(tall, now); float e = eyes > 1.2f ? eyes : tall; return e > 1.2f ? Mathf.Clamp(e / 1.68f, .85f, 1.12f) : 1; }
        /// <param name="left">wrists of the real left and right hand, null = not seen; forward to the fingers, up between thumb and back of the hand (controller)</param><param name="disk">where the disk is: it always stays seen</param>
        public void Tick(Pose head, Pose? left, Pose? right, float s, Vector3? disk)
        {
            float dt = Clock.Delta; bool any = false; for (int h = 0; h < 2; h++)
            {
                var w = h == 0 ? left : right; seen[h] = Mathf.MoveTowards(seen[h], w.HasValue ? 1 : 0, dt * 8); any |= seen[h] > 0; int n = Veil.Parts + h * Each; for (int k = 0; k < Each; k++) Veil.there[n + k] = w == null ? Mathf.Min(Veil.there[n + k], seen[h]) : 0; if (w == null) continue;
                var wrist = w.Value; bool bones = joints != null && joints(h, j); Vector3 at = bones ? (Vector3)j[0] : wrist.position, dir = Forearm.Direction(head, new Pose(at, wrist.rotation), h == 1, s); float a = seen[h];
                void Set(int k, Vector3 p, float rp, Vector3 q, float rq) { Veil.from[n + k] = new Vector4(p.x, p.y, p.z, rp); Veil.to[n + k] = new Vector4(q.x, q.y, q.z, rq); Veil.there[n + k] = a; }
                Set(0, at, .026f * s, at - dir * (Fore * s), .036f * s); if (bones)
                {
                    // wrist, then of the thumb and of each finger: root, two joints, tip. As thick as the headset measures them
                    float g = Mathf.Clamp(Vector3.Distance(j[0], j[9]) / .095f, .8f, 1.2f); float Thick(int k, float usual) => j[k].w > .004f && j[k].w < .02f ? j[k].w : usual * g;
                    Set(1, j[0], .026f * g, j[5], .017f * g); Set(2, j[0], .026f * g, j[9], .018f * g); Set(3, j[0], .024f * g, j[17], .016f * g);
                    for (int f = 0; f < 5; f++) { int b = 1 + f * 4; float r = f == 0 ? .011f : f == 4 ? .0078f : .009f; for (int k = 0; k < 3; k++) Set(4 + f * 3 + k, j[b + k], Thick(b + k, r), j[b + k + 1], Thick(b + k + 1, r * .95f)); }
                    continue;
                }
                // the fist: four fingers one above the other along the handle, the thumb on top
                Vector3 fwd = wrist.forward, thumb = (wrist.up + (h == 0 ? 1 : -1) * wrist.right).normalized, mid = at + fwd * (.075f * s); Set(1, at, .026f * s, mid, .030f * s); Set(2, mid + thumb * (.020f * s), .029f * s, mid - thumb * (.027f * s), .027f * s); Set(3, mid + thumb * (.038f * s) - fwd * (.01f * s), .014f * s, mid + thumb * (.038f * s) + fwd * (.030f * s), .011f * s);
            }
            if (root.gameObject.activeSelf != any) root.gameObject.SetActive(any); if (!any) return; var eye = Fx.Eye ? Fx.Eye.position : head.position; root.position = eye + head.rotation * Vector3.forward * .4f;
            mat.SetFloat("_Reach", Mathf.Max(Reach, disk.HasValue ? Vector3.Distance(eye, disk.Value) + .3f : 0)); Veil.Push(mat);
        }
        public void Dispose() { if (root) Object.Destroy(root.gameObject); Object.Destroy(mesh); Object.Destroy(mat); }
    }
}
