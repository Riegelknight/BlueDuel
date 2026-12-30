using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Duell
{
    /// <summary>Meta Quest 3: passthrough through Meta's OpenXR parts.</summary>
    public class QuestHeadset : Headset
    {
        ARCameraManager cam; ARCameraBackground back; GameObject rig; ARRaycastManager rays; readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Use() => Now = new QuestHeadset();

        public override void Begin(GameObject rig, Camera c)
        {
            this.rig = rig; cam = c.gameObject.AddComponent<ARCameraManager>(); back = c.gameObject.AddComponent<ARCameraBackground>();
            UnityEngine.XR.OpenXR.OpenXRSettings.SetAllowRecentering(true);
            new GameObject("AR Session").AddComponent<ARSession>();
        }
        bool broken; const string Scene = "com.oculus.permission.USE_SCENE"; static bool May => Application.platform == RuntimePlatform.Android && Permission.HasUserAuthorizedPermission(Scene); bool asked;
        /// <summary>The live rays into the real room (depth, no scan of the room needed). The part must not exist before the player has allowed it.</summary>
        public override bool Senses { get { if (FakeRay != null) return true; if (broken) return false; if (!rays) { if (!rig || !May) return false; rays = rig.AddComponent<ARRaycastManager>(); } return rays.subsystem != null && rays.subsystem.running; } }
        public override void Sense() { if (asked || May || Application.platform != RuntimePlatform.Android) return; asked = true; Permission.RequestUserPermission(Scene); }
        public override bool Ray(Ray ray, float far, out Vector3 hit)
        {
            if (FakeRay != null) return base.Ray(ray, far, out hit); hit = default;
            try { if (!rays.Raycast(ray, hits, TrackableType.Depth) || hits.Count == 0) return false; } catch (System.Exception e) { broken = true; Debug.LogWarning("[Duell] Raum messen: " + e.Message); return false; }      // then without: only the floor of the system
            hit = hits[0].pose.position; return (hit - ray.origin).magnitude <= far;
        }
        /// <summary>Saber in the hand: 47.7 degrees over the pointing direction here, 25 on the PICO; 3 cm behind the reported place there, right on it here.</summary>
        public override void Held(ref Vector3 place, ref Quaternion aim) { aim *= Quaternion.Euler(-22.7f, 0, 0); place += aim * Vector3.forward * .03f; }
        /// <summary>Fitted by the user on the Quest 3 on 2026-12-24 with version 1.0.29, first values: controllers -30 / -22 / 90 mm, -23 / -14 / 8 degrees; bare hands 0 / -60 / -40 mm, -80 / 0 / 0 degrees; both 138 % (since 2026-12-27 the size of real cards).</summary>
        public override int Norm => 1;
        public override ArmFit.Part Disk(bool controller) => controller ? new ArmFit.Part { pos = new Vector3(-.03f, -.022f, -.09f), rot = new Vector3(-23, -14, 8), size = ArmFit.Real } : new ArmFit.Part { pos = new Vector3(0, -.06f, .04f), rot = new Vector3(-80, 0, 0), size = ArmFit.Real };
        UnityEngine.XR.Hands.OpenXR.OpenXRHandSubsystemManager hands;
        /// <summary>Off and on again: this also puts the reading of the hands back into the game's loop, should it have got lost.</summary>
        public override void Rouse() { if (!rig) return; if (!hands) hands = rig.AddComponent<UnityEngine.XR.Hands.OpenXR.OpenXRHandSubsystemManager>(); hands.enabled = false; hands.enabled = true; }
        /// <summary>Passthrough can stay black after the system menu: switch it again.</summary>
        public override void Resume()
        {
            if (!cam) return; cam.enabled = false; cam.enabled = true; back.enabled = false; back.enabled = true;
        }
    }
}
