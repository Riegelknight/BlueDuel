namespace Duell
{
    /// <summary>
    /// Decides when the tracking of the hands is worth starting anew: only when nothing at all has been seen for a while. Hands that simply hang down look the same, so it is tried a few times with growing breaks and then left alone,
    /// until something was seen again or a window of the system has come and gone.
    /// </summary>
    public class Rouser
    {
        public const float First = 4; const int Most = 4; float since = -1, wait = First; int tries;
        public bool Due(bool seen, float now)
        {
            if (seen) { Again(); return false; } if (since < 0) { since = now; return false; } if (tries >= Most || now - since < wait) return false; tries++; since = now; wait *= 2; return true;
        }
        public void Again() { since = -1; wait = First; tries = 0; }
    }
}
