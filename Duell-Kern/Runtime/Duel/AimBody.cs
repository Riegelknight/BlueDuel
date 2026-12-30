using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The opponent as something to aim at, where they really stand right now, however far away and however much higher or lower than the field. Nothing of it is ever to be seen: only the ring on the ground they stand on.
    /// Two parts. The body itself stands in the way of what is behind it, like a real one. The room around it only helps to hit them: it takes nothing away from a card, and it is as wide as an arm close by and at most two metres far away,
    /// so that from every distance the hand has to be about equally exact.
    /// </summary>
    public struct AimBody
    {
        const float Angle = .2f, Least = .35f, Most = 2;
        public Vector3 feet, head; public float size, far, radius; bool upright;
        /// <summary>size: 1 = as large as a person. upright: they stand; whoever bends down or leans over the field only has a chest and a head there, below it one looks through.</summary>
        public static AimBody Of(Vector3 eye, Vector3 head, Vector3 feet, float size, bool upright)
        {
            var way = feet - eye; way.y = 0; float far = way.magnitude; return new AimBody { feet = feet, head = head, size = size, upright = upright, far = far, radius = Mathf.Clamp(far * Angle, Least * size, Most * Mathf.Max(1, size)) };
        }
        /// <summary>Where the ray goes past them: how far ahead, how far beside, how high. false = they are not ahead at all.</summary>
        bool Past(Vector3 from, Vector3 dir, out float along, out float aside, out float y)
        {
            along = aside = y = 0; var to = feet - from; to.y = 0; float run = new Vector2(dir.x, dir.z).magnitude; if (run < .02f) return false; var flat = new Vector3(dir.x, 0, dir.z) / run;
            along = Vector3.Dot(to, flat); aside = Vector3.Cross(flat, to).magnitude; y = from.y + dir.y / run * along; return along > 0;
        }
        /// <summary>The ray meets the body itself; along: after how many metres on the ground.</summary>
        public bool Solid(Vector3 from, Vector3 dir, out float along) => Past(from, dir, out along, out float aside, out float y) && aside < .28f * size && y > (upright ? feet.y + .1f : head.y - .6f * size) && y < head.y + .2f * size;
        /// <summary>The ray goes through the room around them. share: 1 = all of it, less = closer to the body. Above the head there is nothing else, so it reaches far up, beyond the life points.</summary>
        public bool Near(Vector3 from, Vector3 dir, float share = 1)
        {
            if (!Past(from, dir, out _, out float aside, out float y)) return false; return aside < radius * share && y > feet.y - (.1f * size + far * .05f) * share && y < head.y + Mathf.Max(1, far * .35f) * share;
        }
    }
}
