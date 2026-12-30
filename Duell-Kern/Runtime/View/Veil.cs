using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The headset lays everything virtual over the real picture, so a monster behind the other player would be drawn over them. This is their body as the headsets know it: head and the upper trunk always, an arm only while its hand or controller is seen.
    /// What lies behind it fades out there (Veil.shader), with a soft rim. What lies before it stays, and so do the motorbikes: somebody really sits in them. The duel disk and the cards in the hand are never covered by an arm, whose place is not known well enough, only by trunk and head: that is, when one looks at the back of them.
    /// Nothing depends on where anybody looks to or on the mode of the game, only on where both are. The sizes are those of a slim to sporty person, with some room. It ends at the waist: no headset knows where the legs and feet are, and a hole guessed around them spoils what happens on the floor, above all the abyss under the loser.
    /// </summary>
    public class Veil
    {
        public const int Parts = 12, All = Parts + OwnHands.Parts; const float Upper = .30f, Fore = .27f, Palm = .15f; static readonly int From = Shader.PropertyToID("_VeilFrom"), To = Shader.PropertyToID("_VeilTo"), There = Shader.PropertyToID("_VeilThere"), Room = Shader.PropertyToID("_Room");
        /* one list for this body and the own hands (OwnHands), which come after it */ internal static readonly Vector4[] from = new Vector4[All], to = new Vector4[All]; internal static readonly float[] there = new float[All]; readonly float[] arm = new float[2]; readonly Transform root, limbs; readonly Material mat; readonly List<Mesh> meshes = new List<Mesh>(); float yaw, seen; bool fresh = true;
        public Veil()
        {
            mat = new Material(Shader.Find("Duell/Veil")); mat.SetFloat("_Soft", .05f); mat.SetFloat("_Behind", .12f); root = Piece("Mitspieler Umriss", 0, 6); limbs = Piece("Arme", 6, Parts - 6);
        }
        // two pieces, because they take their turns at different times
        Transform Piece(string name, int first, int count)
        {
            var v = new Vector3[count * 4]; var t = new int[count * 6]; for (int i = 0; i < count; i++) { for (int k = 0; k < 4; k++) v[i * 4 + k] = new Vector3(k % 2 * 2 - 1, k / 2 * 2 - 1, first + i); int[] q = { 0, 2, 1, 1, 2, 3 }; for (int k = 0; k < 6; k++) t[i * 6 + k] = i * 4 + q[k]; }
            var mesh = new Mesh { name = "Koerper", vertices = v, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 2.6f) }; meshes.Add(mesh);
            var g = new GameObject(name).transform; g.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; g.gameObject.SetActive(false); return g;
        }
        /// <summary>The other player is there and covers what is behind them.</summary>
        public bool On => root.gameObject.activeSelf; /// <summary>For the test: the left or right arm is there.</summary>
        public bool Arm(int side) => On && there[6 + side * 3] > .5f; public Vector3 Elbow(int side) => to[6 + side * 3]; public Vector3 Hip => (to[3] + to[4]) / 2;
        internal static void Push(Material mat) { Shader.SetGlobalVectorArray(From, from); Shader.SetGlobalVectorArray(To, to); Shader.SetGlobalFloatArray(There, there); var cam = Fx.Eye ? Fx.Eye.GetComponent<Camera>() : null; var room = cam ? cam.backgroundColor : Color.clear; mat.SetColor(Room, room); mat.SetShaderPassEnabled("UniversalForward", room.a > .002f); }
        void Set(int i, Vector3 a, float ra, Vector3 b, float rb, float k) { from[i] = new Vector4(a.x, a.y, a.z, ra); to[i] = new Vector4(b.x, b.y, b.z, rb); there[i] = k * seen; }
        /// <param name="here">a real person who is seen in the common room</param><param name="size">1 = the eyes of somebody of 1.80 m</param><param name="hands">left and right: null = nobody sees it, then this arm is not there. Wrists, forward to the fingers, up out of the back of the hand</param>
        public void Tick(bool here, Pose head, Pose? left, Pose? right, float size)
        {
            float dt = Clock.Delta; seen = fresh && here ? 1 : Mathf.MoveTowards(seen, here ? 1 : 0, dt * 5); bool on = seen > 0; if (root.gameObject.activeSelf != on) { root.gameObject.SetActive(on); limbs.gameObject.SetActive(on); } if (!on) { fresh = true; arm[0] = arm[1] = 0; Sort(null); return; }
            // the trunk turns with the head, but not at once: whoever only looks aside keeps the shoulders where they are
            Vector3 f = head.rotation * Vector3.forward, u = head.rotation * Vector3.up, flat = f * (1 - Mathf.Abs(f.y)) - u * f.y; flat.y = 0; float look = flat.sqrMagnitude > .0001f ? Quaternion.LookRotation(flat).eulerAngles.y : yaw; if (fresh) yaw = look; fresh = false;
            float off = Mathf.DeltaAngle(yaw, look); yaw += off * (1 - Mathf.Exp(-dt * 2.5f)); off = Mathf.DeltaAngle(yaw, look); if (Mathf.Abs(off) > 55) yaw += off - 55 * Mathf.Sign(off); var body = Quaternion.Euler(0, yaw, 0); float s = size;
            Vector3 eyes = head.position, skull = eyes + head.rotation * new Vector3(0, .03f, -.09f) * s, neck = eyes + head.rotation * new Vector3(0, -.10f, -.11f) * s + Vector3.down * (.12f * s), hip = neck + body * new Vector3(0, -.30f, -.02f) * s;
            Set(0, skull + u * (.045f * s), .105f * s, skull - u * (.08f * s), .085f * s, 1); Set(1, eyes + head.rotation * new Vector3(-.045f, 0, .03f), .06f, eyes + head.rotation * new Vector3(.045f, 0, .03f), .06f, 1);      // the skull, and the headset before the eyes
            Set(2, skull, .065f * s, neck, .08f * s, 1); foreach (int k in new[] { 0, 1 }) { float d = k * 2 - 1; Set(3 + k, neck + body * new Vector3(d * .07f, -.08f, 0) * s, .105f * s, hip + body * new Vector3(d * .06f, 0, 0) * s, .105f * s, 1); } Set(5, neck + body * new Vector3(-.13f, -.06f, 0) * s, .08f * s, neck + body * new Vector3(.13f, -.06f, 0) * s, .08f * s, 1);
            for (int k = 0; k < 2; k++)
            {
                var hand = k == 0 ? left : right; int n = 6 + k * 3; float d = k * 2 - 1; arm[k] = Mathf.MoveTowards(arm[k], hand.HasValue ? 1 : 0, dt * 6); if (hand == null) { for (int j = n; j < n + 3; j++) there[j] = Mathf.Min(there[j], arm[k] * seen); continue; }
                // two bones from shoulder to wrist, as body rigs do it. With the hand in one place the elbow can still be anywhere on a circle: it hangs down, a little outwards and back, as arms do, and the way the hand points says where on it the forearm comes from
                Vector3 shoulder = neck + body * new Vector3(d * .165f, -.06f, 0) * s, wrist = hand.Value.position, fingers = hand.Value.rotation * Vector3.forward; float a = Upper * s, b = Fore * s; var way = wrist - shoulder; float far = Mathf.Max(way.magnitude, .001f), gap = Mathf.Clamp(far, Mathf.Abs(a - b) + .01f, a + b - .001f); way /= far; float x = (a * a - b * b + gap * gap) / (2 * gap), h = Mathf.Sqrt(Mathf.Max(0, a * a - x * x));
                var hang = Vector3.ProjectOnPlane((Vector3.down + body * new Vector3(d * .4f, 0, -.35f)).normalized - fingers * 1.1f, way); if (hang.sqrMagnitude < .01f) hang = Vector3.ProjectOnPlane(Vector3.down + body * new Vector3(d * .4f, 0, -.35f), way); var elbow = shoulder + way * (x * far / gap) + hang.normalized * h;
                Set(n, shoulder, .065f * s, elbow, .06f * s, arm[k]); Set(n + 1, elbow, .06f * s, wrist, .042f * s, arm[k]); Set(n + 2, wrist, .042f * s, wrist + fingers * (Palm * s), .055f * s, arm[k]);
            }
            Push(mat);
            // among the transparent things: first the limbs, a little behind the player, so that lights at the feet and the writing on the disk are not lost; then the trunk
            var mid = (neck + hip) / 2; var eye = Fx.Eye ? Fx.Eye.position : mid + Vector3.back; var line = (mid - eye).normalized; limbs.position = mid + line * .5f; root.position = mid + line * .1f; Sort(root.position - line * .05f, line);
        }
        // ------------------------------------------------------------------ what never goes: it is drawn a second time right after the body, where nothing else is before it
        static Vector3? middle; /// <summary>This place is farther away than the other player.</summary>
        public static bool Hides(Vector3 at) { if (middle == null || !Fx.Eye) return false; Vector3 e = Fx.Eye.position, a = at - e, b = middle.Value - e; a.y = b.y = 0; return a.sqrMagnitude > b.sqrMagnitude; }
        static readonly List<(Renderer r, System.Func<bool> on, float turn)> stay = new List<(Renderer, System.Func<bool>, float)>(); static bool sorted;
        /// <summary>This one is seen although the other player is before it.</summary><param name="again">the same material among the transparent things</param>
        public static void Keep(Renderer of, Material again, System.Func<bool> on) { var g = new GameObject("Bleibt"); g.transform.SetParent(of.transform, false); g.AddComponent<MeshFilter>().sharedMesh = of.GetComponent<MeshFilter>().sharedMesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = again; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.enabled = false; stay.Add((r, on, 0)); }
        /// <summary>The same for something transparent: it only takes its turn after the body.</summary><param name="turn">1, 2: one after the other</param>
        public static void Late(Renderer r, int turn) => stay.Add((r, null, turn * .04f));
        static void Sort(Vector3? at, Vector3 line = default)
        {
            middle = at; if (at == null && !sorted) return; sorted = at != null; for (int i = stay.Count - 1; i >= 0; i--)
            {
                var (r, on, turn) = stay[i]; if (!r) { stay.RemoveAt(i); continue; } if (on != null) { bool want = at != null && on(); if (r.enabled != want) r.enabled = want; if (!want) continue; } if (at == null) { r.ResetLocalBounds(); continue; }
                float big = Mathf.Max(.01f, r.transform.lossyScale.x); r.localBounds = new Bounds(r.transform.InverseTransformPoint(at.Value - line * turn), Vector3.one * (6 / big));
            }
        }
        public void Dispose() { Sort(null); foreach (var g in new[] { root, limbs }) if (g) Object.Destroy(g.gameObject); foreach (var m in meshes) Object.Destroy(m); Object.Destroy(mat); }
    }
}
