using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Duell
{
    /// <summary>Plays the recorded movements of one model and mixes them by their weights. A bone that a movement does not know keeps the place it has at rest.</summary>
    public class Replay
    {
        public class Clip { public Recording rec; public float weight, speed = 1; public double time; public int[] track; }
        public readonly List<Clip> clips = new List<Clip>(); readonly Transform[] bones; readonly Vector3[] place, size; readonly Quaternion[] turn; readonly bool[] sized, placed;
        public Replay(Transform[] nodes, IEnumerable<Recording> moves)
        {
            var use = moves.ToList(); var moved = use.SelectMany(m => m.tracks).Select(t => t.node).Distinct().OrderBy(n => n).ToArray(); bones = moved.Select(n => nodes[n]).ToArray(); int c = bones.Length; place = new Vector3[c]; size = new Vector3[c]; turn = new Quaternion[c]; sized = new bool[c]; placed = new bool[c]; for (int i = 0; i < c; i++) { place[i] = bones[i].localPosition; turn[i] = bones[i].localRotation; size[i] = bones[i].localScale; }
            foreach (var m in use) { var k = new Clip { rec = m, track = Enumerable.Repeat(-1, c).ToArray() }; for (int t = 0; t < m.tracks.Length; t++) { int i = System.Array.BinarySearch(moved, m.tracks[t].node); k.track[i] = t; sized[i] |= m.tracks[t].size != null; placed[i] |= m.tracks[t].place != null; } clips.Add(k); }
        }
        /// <summary>The time goes on, then every bone is put where it belongs.</summary>
        public void Step(float dt) { for (int i = 0; i < clips.Count; i++) clips[i].time += dt * clips[i].speed; Pose(); }
        public void Pose()
        {
            float all = 0; foreach (var c in clips) all += Mathf.Max(0, c.weight); if (all <= 0) return; foreach (var c in clips) Where(c);
            for (int b = 0; b < bones.Length; b++)
            {
                var t = bones[b]; if (!t) continue; Vector3 p = default, s = default; float x = 0, y = 0, z = 0, w = 0;
                for (int k = 0; k < clips.Count; k++)
                {
                    var c = clips[k]; float part = c.weight / all; if (part <= 0) continue; var r = c.track[b] >= 0 ? c.rec.tracks[c.track[b]] : null; int i = at[k].a, j = at[k].b; float f = at[k].f;
                    if (placed[b]) p += (r?.place == null ? place[b] : r.place.Length == 3 ? new Vector3(r.place[0], r.place[1], r.place[2]) : Between(r.place, i * 3, j * 3, f)) * part; if (sized[b]) s += (r?.size == null ? size[b] : r.size.Length == 3 ? new Vector3(r.size[0], r.size[1], r.size[2]) : Between(r.size, i * 3, j * 3, f)) * part;
                    float X, Y, Z, W; if (r?.turn == null) { var q = turn[b]; X = q.x; Y = q.y; Z = q.z; W = q.w; } else if (r.turn.Length == 4) { X = r.turn[0]; Y = r.turn[1]; Z = r.turn[2]; W = r.turn[3]; }
                    else { var v = r.turn; int m = i * 4, n = j * 4; float g = v[m] * v[n] + v[m + 1] * v[n + 1] + v[m + 2] * v[n + 2] + v[m + 3] * v[n + 3] < 0 ? -f : f, e = 1 - f; X = v[m] * e + v[n] * g; Y = v[m + 1] * e + v[n + 1] * g; Z = v[m + 2] * e + v[n + 2] * g; W = v[m + 3] * e + v[n + 3] * g; }
                    if (x * X + y * Y + z * Z + w * W < 0) part = -part; x += X * part; y += Y * part; z += Z * part; w += W * part;
                }
                float l = Mathf.Sqrt(x * x + y * y + z * z + w * w); var q_ = l > 1e-6f ? new Quaternion(x / l, y / l, z / l, w / l) : turn[b]; if (placed[b]) t.SetLocalPositionAndRotation(p, q_); else t.localRotation = q_; if (sized[b]) t.localScale = s;
            }
        }
        struct Spot { public int a, b; public float f; } Spot[] at = new Spot[8];
        void Where(Clip c)
        {
            int k = clips.IndexOf(c); if (at.Length < clips.Count) System.Array.Resize(ref at, clips.Count); var r = c.rec; double t = r.loop ? c.time - System.Math.Floor(c.time / r.length) * r.length : System.Math.Max(0, System.Math.Min(r.length, c.time)); float s = (float)(t / r.length) * (r.steps - 1); int i = Mathf.Clamp((int)s, 0, r.steps - 1); at[k] = new Spot { a = i, b = Mathf.Min(r.steps - 1, i + 1), f = s - i };
        }
        static Vector3 Between(float[] v, int a, int b, float f) => new Vector3(v[a] + (v[b] - v[a]) * f, v[a + 1] + (v[b + 1] - v[a + 1]) * f, v[a + 2] + (v[b + 2] - v[a + 2]) * f);
    }
}
