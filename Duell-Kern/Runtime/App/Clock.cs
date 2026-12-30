using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The time that no slow motion touches. In the game it is the clock on the wall. A test sets Step: then every picture counts as that much time,
    /// however fast the computer makes it, and a whole duel runs as fast as it can be reckoned.
    /// </summary>
    public static class Clock
    {
        public static float Step;
        public static float Now => Step > 0 ? Time.frameCount * Step : Time.unscaledTime;
        public static float Delta => Step > 0 ? Step : Time.unscaledDeltaTime;
        public class Rest : CustomYieldInstruction { readonly float till; public Rest(float s) { till = Now + s; } public override bool keepWaiting => Now < till; }
    }
}
