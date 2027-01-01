using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Game over, seen by the one who lost: the room gets a little darker, and when everything of theirs is gone a cold fog creeps over the floor. It lies low, one looks down on it; it comes along wherever the player
    /// goes, a little behind, and stays until the next duel. Now and then something like a face drifts in it.
    /// </summary>
    public class Gloom : MonoBehaviour
    {
        const float Grows = 5, Radius = 5.5f, High = .45f, Night = .34f; static Gloom now; Rig rig; Sheet fog; Vector3 mid; float ground, age, come = -1, away = -1;
        /// <summary>A disc with many corners, a hand's breadth apart around the player and wider outside: the shader works the fog out at the corners.</summary>
        static Mesh Fine { get { if (fine) return fine; const int n = 120; var v = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>(); for (float r = .001f; ; r += Mathf.Max(.05f, r * .08f - .15f)) { bool last = r >= Radius; for (int i = 0; i < n; i++) { float w = i * 2 * Mathf.PI / n; v.Add(new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)) * Mathf.Min(1, r / Radius)); } if (last) break; int a = v.Count - n; for (int i = 0; i < n; i++) { int j = (i + 1) % n; t.AddRange(new[] { a + i, a + n + i, a + j, a + j, a + n + i, a + n + j }); } } fine = new Mesh { name = "Nebelscheibe", hideFlags = HideFlags.DontSave }; fine.SetVertices(v); fine.SetTriangles(t, 0); fine.RecalculateBounds(); fine.UploadMeshData(true); return fine; } } static Mesh fine;
        /// <summary>The dark begins at once, the fog waits for Rise.</summary>
        public static void Make(Rig rig, float ground)
        {
            if (now) Destroy(now.gameObject); now = new GameObject("Nebel").AddComponent<Gloom>(); Headset.Now.Coarse(true); now.rig = rig; now.ground = ground; now.mid = Fx.Eye.position;
            now.fog = new Sheet(Sheet.Gloom, Fine, now.transform, Vector3.zero, new Vector3(Radius, 1, Radius), Look.Hex("#66787F"), Look.Hex("#0D1316"), null, 0).Order(-400);      // before all other see-through things: words and keys stay clear
        }
        /// <summary>Now the fog comes.</summary>
        public static void Rise() { if (now && now.come < 0) now.come = 0; }
        /// <summary>The next duel begins: away with it.</summary>
        public static void Clear() { if (now && now.away < 0) now.away = 0; }
        void LateUpdate()
        {
            float dt = Time.deltaTime; age += dt; if (come >= 0) come += dt / Grows; if (away >= 0) away += dt / 1.5f; float left = 1 - Mathf.Clamp01(away); if (left <= 0) { Destroy(gameObject); return; }
            fog.Age = Mathf.SmoothStep(0, 1, come) * left; rig.Dim(Night * Mathf.Clamp01(age / 1.2f) * left);
            // it follows, but not at once: whoever walks away sees it coming after them
            mid = Vector3.Lerp(mid, Fx.Eye.position, 1 - Mathf.Exp(-dt * 1.1f)); fog.t.position = new Vector3(mid.x, ground + .012f, mid.z); fog.P = new Vector4(mid.x, mid.z, Radius, High);
        }
        void OnDestroy() { fog?.Kill(); if (now != this) return; now = null; Headset.Now.Coarse(false); }
    }
}
