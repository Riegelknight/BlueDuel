using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The headset only tracks the hand. The forearm comes from the head: estimated shoulder, a two-bone
    /// arm to the wrist. The hand decides on which side the elbow is, so bending the hand tilts the device only a little.
    /// </summary>
    public static class Forearm
    {
        const float Upper = 0.29f, Lower = 0.26f, MaxBend = 24f;

        /// <param name="size">1 = a person</param>
        public static Vector3 Direction(Pose head, Pose wrist, bool right = false, float size = 1)
        {
            head.position = wrist.position + (head.position - wrist.position) / size;
            var fwd = Vector3.ProjectOnPlane(head.rotation * Vector3.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-3f) return wrist.forward;
            var yaw = Quaternion.LookRotation(fwd); float side = right ? 1 : -1;
            var shoulder = head.position + yaw * new Vector3(side * 0.18f, -0.25f, -0.05f);
            var to = wrist.position - shoulder;
            float d = to.magnitude;
            if (d < 0.05f) return wrist.forward;
            to /= d; d = Mathf.Min(d, Upper + Lower - 0.001f);
            float a = (Upper * Upper - Lower * Lower + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, Upper * Upper - a * a));
            // the elbow can lie anywhere on a circle around the line shoulder-wrist: the hand says where, its weight pulls it down
            var down = Vector3.ProjectOnPlane(yaw * new Vector3(side * 0.5f, -1f, -0.2f), to).normalized;
            var behind = -Vector3.ProjectOnPlane(wrist.forward, to);
            var pole = (behind + down * 0.3f).normalized; if (pole == Vector3.zero) pole = down;
            var elbow = shoulder + to * a + pole * h;
            var dir = (wrist.position - elbow).normalized;
            // small bends of the wrist are believed fully, large ones less and less: a wrong shoulder guess can never turn the device away from the hand
            float bend = Vector3.Angle(wrist.forward, dir); return Vector3.RotateTowards(wrist.forward, dir, MaxBend * (float)System.Math.Tanh(bend / MaxBend) * Mathf.Deg2Rad, 0f);
        }
    }
}
