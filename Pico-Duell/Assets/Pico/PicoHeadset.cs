using System;
using Unity.XR.PXR;
using UnityEngine;

namespace Duell
{
    /// <summary>PICO 4: the view of the real room comes from PICO's own SDK, the same way as in PicoFPV.</summary>
    public class PicoHeadset : Headset
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Use() => Now = new PicoHeadset();

        public override void Begin(GameObject rig, Camera cam) { rig.AddComponent<Keeper>(); See(); }
        public override void Resume() => See();
        public override void Coarse(bool on)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { bool done = PXR_FoveationRendering.SetFoveationLevel(on ? FoveationLevel.High : FoveationLevel.None, false); Debug.Log($"[Duell] Rand groeber: {on}, {done}"); } catch (Exception e) { Debug.LogWarning("[Duell] Rand groeber: " + e.Message); }
#endif
        }
        public override bool Hands => false;
        /// <summary>The ring of the controller reaches a little further than the knuckles.</summary>
        public override float Front => .06f;
        /// <summary>What the user has set on the PICO 4 by 2026-12-30, in duels: nothing at all. The .01 before (2026-12-25) still put the other disk 8 cm too low at 8 m, the .1 before that came from a time when the disk was sent differently.</summary>
        public override float Lifts => 0; public override bool LiftsRow => true;
        /// <summary>1: the own disk as the user has it there (that is ArmFit.Standard), the other player's as above.</summary>
        public override int Norm => 1;

        /// <summary>2026-12-31: in one evening's session everything virtual looked too large, after the PICO had been switched off and on it was right. Neither number was in the log then.</summary>
        public override string Facts
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try { using var clock = new AndroidJavaClass("android.os.SystemClock"); return $", System: Linsenabstand {PXR_Plugin.System.UPxr_GetConfigFloat(ConfigType.PhysicalIPD):0.0000}, Bodenhoehe {PXR_Plugin.System.UPxr_GetConfigFloat(ConfigType.TrackingOriginHeight):0.00}, Brille an seit {clock.CallStatic<long>("elapsedRealtime") / 60000} min"; }
                catch (Exception e) { return ", System: " + e.Message; }
#else
                return "";
#endif
            }
        }
        /// <summary>The guardian hides the real room on PICO, so it is off while the game runs. PICO forgets the view in standby and only restores the flag of PXR_Manager.</summary>
        static void See()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (PXR_Boundary.GetEnabled()) PXR_Plugin.Boundary.UPxr_SetGuardianSystemDisable(true);
                PXR_Manager.EnableVideoSeeThrough = true; PXR_MixedReality.EnableVideoSeeThrough(true);
            }
            catch (Exception e) { Debug.LogWarning("[Duell] Blick in den Raum: " + e.Message); }
#endif
        }
        /// <summary>
        /// In the dark the PICO loses its place in the room, and its system takes the picture of the real room away until it has found it again (measured on 2026-12-27: com.pico.mrservice, within 10 ms). An app cannot prevent that:
        /// Pxr_SetTrackingMode only writes a line and keeps the number for itself, SensorLostCustomMode and SensorLostCMST change nothing, and switching the view on again does not help.
        /// The class is here because the headset may not be ready in the first moments, and a pause does not always change the focus.
        /// </summary>
        class Keeper : MonoBehaviour
        {
            bool placed = true, gone; float next, again, flies; Vector3 was;
            void Start() { Invoke(nameof(Again), 1); Invoke(nameof(Again), 4); PXR_Manager.VstDisplayStatusChanged += Shown; PXR_Plugin.Boundary.SeethroughStateChangedAction += State; }
            void OnDestroy() { PXR_Manager.VstDisplayStatusChanged -= Shown; PXR_Plugin.Boundary.SeethroughStateChangedAction -= State; }
            void Again() => See();
            void OnApplicationPause(bool paused) { if (!paused) Again(); }
            void Shown(PxrVstStatus s) { Rig.Told?.Invoke("Blick in den Raum: " + s); gone = s == PxrVstStatus.Disabled || s == PxrVstStatus.Disabling; }
            void State(int s) => Rig.Told?.Invoke("Durchsicht des Systems: " + s);
            void Update()
            {
                float now = Time.unscaledTime; if (now < next) return; next = now + .2f;
                var head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head); bool here = !head.isValid || !head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trackingState, out var t) || (t & UnityEngine.XR.InputTrackingState.Position) != 0;
                if (here != placed) { placed = here; Rig.Told?.Invoke(here ? "Platz im Raum wieder da" : "Platz im Raum verloren"); if (here) See(); }
                // lost without a word: the place runs away, faster than anybody runs (99 m within ten seconds on 2026-12-26)
                if (head.isValid && head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out var at)) { float far = (at - was).magnitude; was = at; if (far > 1.6f) { if (now > flies) Rig.Told?.Invoke($"Position springt: {far:0.0} m in 0,2 s"); flies = now + 10; } }
                if ((!placed || gone || now < flies) && now > again) { again = now + .5f; See(); }
            }
        }
    }
}
