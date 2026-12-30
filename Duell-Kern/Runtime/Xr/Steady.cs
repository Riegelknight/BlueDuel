using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Keeps the wrist of a bare hand calm. The headset only sees the hand with its cameras: a hand at rest trembles a little, now and then it is lost for a moment (the other hand is in front of it) or jumps somewhere else for a few pictures.
    /// Trembling is smoothed away, a real movement is followed at once, a short gap or a single jump leaves the wrist where it was.
    /// </summary>
    public class Steady
    {
        public const float Gap = .6f, Odd = .15f; const float Leap = .10f, Swing = 50; Pose raw, now; float seenAt = -9, oddFrom = -1, last;
        /// <summary>One picture: what the headset says, if it sees the hand at all. Returns whether the hand counts as being there, and where.</summary>
        public bool Take(bool seen, Pose p, float clock, out Pose calm)
        {
            float dt = Mathf.Clamp(clock - last, 0, .1f); last = clock; bool known = clock - seenAt < Gap; if (!seen) { calm = now; return known; }
            if (!known) { seenAt = clock; oddFrom = -1; raw = now = calm = p; return true; }
            if (Vector3.Distance(p.position, raw.position) > Leap || Quaternion.Angle(p.rotation, raw.rotation) > Swing) { if (oddFrom < 0) oddFrom = clock; if (clock - oddFrom < Odd) { seenAt = clock; calm = now; return true; } }
            oddFrom = -1; seenAt = clock; raw = p; float off = Mathf.Max(Vector3.Distance(p.position, now.position) / .03f, Quaternion.Angle(p.rotation, now.rotation) / 12), k = 1 - Mathf.Exp(-dt * Mathf.Lerp(7, 60, off));
            now = calm = new Pose(Vector3.Lerp(now.position, p.position, k), Quaternion.Slerp(now.rotation, p.rotation, k)); return true;
        }
        public void Forget() => seenAt = -9;
    }
}
