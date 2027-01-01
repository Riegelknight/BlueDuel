using System;
using UnityEngine;

namespace Duell
{
    /// <summary>What differs between the headsets. Each project brings its own version and sets Now before the scene starts.</summary>
    public class Headset
    {
        public static Headset Now = new Headset();
        /// <summary>"Quest" or "Pico", from the product name "Quest-Duell" / "Pico-Duell".</summary>
        public static string Kind => Application.productName.Split('-')[0];

        /// <summary>Called once when the camera exists: switches the view of the real room on.</summary>
        public virtual void Begin(GameObject rig, Camera cam) { }
        /// <summary>Back from standby or the system menu: the real room must be visible again.</summary>
        public virtual void Resume() { }
        /// <summary>The edge of the picture a little coarser: for scenes that fill everything and are dark anyway (Gloom).</summary>
        public virtual void Coarse(bool on) { }
        /// <summary>Nothing has been seen of the hands for a while: start their tracking once more.</summary>
        public virtual void Rouse() { }
        /// <summary>Bare hands work here too. Without them everything is done with the controllers.</summary>
        public virtual bool Hands => true;
        /// <summary>
        /// Every maker reports a held controller differently. This turns the report into the way the PICO 4 does it, so that the disk sits the same on every arm.
        /// The difference is taken from the lightsabers the user has fitted into the hand on both headsets (MrSaber, QuestSaber: GameConfig.SaberMount...).
        /// </summary>
        public virtual void Held(ref Vector3 place, ref Quaternion aim) { }
        /// <summary>Where the disk sits before anybody has set it, and after a reset.</summary>
        public virtual ArmFit.Part Disk(bool controller) => ArmFit.Standard;
        /// <summary>Which standard for the disk (Disk, Lifts) the app brings along. One higher = there is a new one: what a player has set against the old one is dropped once, everything stands at 0 / 100 % again.</summary>
        public virtual int Norm => 0;
        /// <summary>How much too high something virtual on the other player looks here, in metres per metre of distance, compared with the picture of the real room. Both headsets reckon the same way, so what is left is the picture.</summary>
        public virtual float Lifts => 0; /// <summary>The player may set that by hand here.</summary>
        public virtual bool LiftsRow => false;
        /// <summary>This headset measures the real room by itself (Ground). Senses: it may and can right now; Sense: asks the player for it once, before the first duel; Ray: the first real surface on the way.</summary>
        public virtual bool Senses => FakeRay != null; public virtual void Sense() { }
        public virtual bool Ray(Ray ray, float far, out Vector3 hit) { var h = FakeRay?.Invoke(ray); hit = h ?? Vector3.zero; return h.HasValue; }
        /// <summary>What the system itself says about the measures everything is drawn by, for the log (Game.Measures).</summary>
        public virtual string Facts => "";
        /// <summary>A pretended room for the tests.</summary>
        public static Func<Ray, Vector3?> FakeRay;
        /// <summary>Metres from the reported place of a controller to the front of the fist that holds it.</summary>
        public virtual float Front => .045f;
    }
}
