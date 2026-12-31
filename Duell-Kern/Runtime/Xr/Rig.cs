using System;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace Duell
{
    /// <summary>Buttons of the controllers: A, B and Stick (pressed in) in the hand that plays, X and Y in the hand with the disk; Menu.</summary>
    public enum Btn { A, B, X, Y, Menu, Stick }

    /// <summary>Passthrough camera, both hands (or controllers) and fingertips. Tracking space = world space. Everything works with controllers alone; bare hands are an extra.
    /// "Left" always means the hand with the duel disk and "Right" the hand that plays the cards: for left-handers they are swapped here, nothing else has to know.</summary>
    public class Rig : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public bool LeftTracked { get; private set; }
        public bool RightTracked { get; private set; }
        /// <summary>Wrist: +z to the fingers, +y out of the back of the hand.</summary>
        public Pose LeftWrist { get; private set; } = Pose.identity;
        public Pose RightWrist { get; private set; } = Pose.identity;
        public Vector3 LeftTip { get; private set; }
        public Vector3 RightTip { get; private set; }
        public bool LeftPinchDown { get; private set; }
        /// <summary>This player wants to step in, or pretends to: A or X is held, or the empty bare hand is held with the palm up. A palm that has just answered something does not count until it was turned down.</summary>
        public bool Calling { get; private set; } float callFor;
        /// <summary>The key for no (bare hands: thumb on middle finger) is kept down: every question whether the player wants to react is turned down by itself.</summary>
        public bool Refusing { get; private set; }
        /// <summary>One real fist. closed: a trigger or the grip is pulled, or the bare hand is a fist. at: the controller itself or the knuckles; reach: how far the front of the fist is before that.</summary>
        public struct FistState { public bool seen, closed; public Vector3 at; public float reach; }
        /// <summary>0 = left, 1 = right, no matter which arm wears the disk.</summary>
        public readonly FistState[] Fists = new FistState[2];
        /// <summary>How far the system's floor lies below the real one (metres, added up). PICO and Quest can be more than half a metre apart; everything that is read is moved by this, so that y = 0 is the floor the player stands on.</summary>
        public static float Floor { get; private set; }
        /// <summary>The real floor was found at this height: from now on it is 0. Everything virtual stays, the player moves.</summary>
        public void Level(float at) { Floor += at; Put(); }
        /// <summary>5D's (Ride): the whole virtual world goes along with the player, so everything that is read is moved by this as well. Otherwise it changes nothing.</summary>
        public static Pose Carried { get; private set; } = Pose.identity; public void Carry(Pose p) { Carried = p; Put(); }
        void Put() => transform.SetPositionAndRotation(Carried.position + Carried.rotation * (Vector3.down * Floor), Carried.rotation);
        /// <summary>Somebody is on the move: nothing may darken their view.</summary>
        public static bool Bright;
        public void Unlevel() => Level(-Floor);
        static Vector3 Real(Vector3 p) { p.y -= Floor; return Carried.position + Carried.rotation * p; }
        static bool Joint(XRHand h, XRHandJointID j, out Pose p) { bool ok = h.GetJoint(j).TryGetPose(out p); p.position = Real(p.position); p.rotation = Carried.rotation * p.rotation; return ok; }
        public const int Bones = 21; static readonly XRHandJointID[] bones = { XRHandJointID.Wrist, XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip };
        /// <summary>The joints of a bare hand, 0 = left, 1 = right: wrist, then four of each finger from the thumb on. w: how thick it is there, measured by the headset, 0 = not told. False: no bare hand is seen there.</summary>
        public bool Joints(int side, Vector4[] at) { if (!bare || hands == null) return false; var h = side == 0 ? hands.leftHand : hands.rightHand; if (!h.isTracked) return false; for (int i = 0; i < Bones; i++) { if (!Joint(h, bones[i], out var p)) return false; at[i] = p.position; at[i].w = h.GetJoint(bones[i]).TryGetRadius(out var r) ? r : 0; } return true; }
        void ReadFists()
        {
            for (int s = 0; s < 2; s++)
            {
                var c = ctl[s]; var f = new FistState(); if (bare) { HandFist(s == 0 ? hands.leftHand : hands.rightHand, ref f); Fists[s] = f; continue; }
                if (c.tracked.ReadValue<float>() > .5f && Placed(s)) { f.seen = true; f.at = Real(c.pos.ReadValue<Vector3>()); f.reach = Headset.Now.Front; f.closed = Mathf.Max(c.trigger.ReadValue<float>(), c.grip.ReadValue<float>()) > (Fists[s].closed ? .35f : .55f); }
                Fists[s] = f;
            }
        }
        /// <summary>The headset says where this thing really is: 0 = left controller, 1 = right one, 2 = the headset itself. Without that it only knows how it is turned and makes up a place, and nothing can be lined up with it.
        /// Who has never told it does not know the question and counts as placed.</summary>
        public bool Placed(int i)
        {
            var d = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(i == 0 ? XRNode.LeftHand : i == 1 ? XRNode.RightHand : XRNode.Head); if (!d.isValid || !d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trackingState, out var t)) return true;
            bool on = (t & InputTrackingState.Position) != 0; ever[i] |= on; if (ever[i] && on != placed[i]) { placed[i] = on; if (i == 2) Told?.Invoke(on ? "Ort der Brille wieder da" : "Ort der Brille unbekannt"); } return on || !ever[i];
        }
        /// <summary>The place of the head is a real one. Just woken up or without sight the system says zero for a moment: that is no leap of the room.</summary>
        public bool Seated => Placed(2) && Cam.transform.localPosition.sqrMagnitude > 1e-6f;
        readonly bool[] ever = new bool[3], placed = { true, true, true };
        static bool HandFist(XRHand h, ref FistState f)
        {
            bool At(XRHandJointID j, out Vector3 p) { bool ok = Joint(h, j, out var q); p = q.position; return ok; }
            if (!h.isTracked || !At(XRHandJointID.Wrist, out var w) || !At(XRHandJointID.IndexProximal, out var i) || !At(XRHandJointID.MiddleProximal, out var m) || !At(XRHandJointID.RingProximal, out var r) || !At(XRHandJointID.MiddleTip, out var mt) || !At(XRHandJointID.RingTip, out var rt) || !At(XRHandJointID.IndexTip, out var it)) return false;
            f.seen = true; f.at = (i + m + r) / 3; f.reach = .02f; f.closed = Vector3.Distance(mt, w) < Vector3.Distance(m, w) * 1.12f && Vector3.Distance(rt, w) < Vector3.Distance(r, w) * 1.12f && Vector3.Distance(it, w) < Vector3.Distance(i, w) * 1.2f; return true;      // who points has the other fingers closed as well
        }
        /// <summary>The palm of the playing hand was just turned up (with a controller: rolled outwards).</summary>
        public bool PalmTurned { get; private set; } bool palmUsed; /// <summary>The turn has answered something: holding the palm up any longer means nothing more.</summary>
        public void UsePalm() => palmUsed = true;
        /// <summary>1: the back of the playing hand looks up, -1: the palm does.</summary>
        public float Palm
#if UNITY_EDITOR
            => FakeInward ? 1 : back.y; /// <summary>The pretended hand was turned inwards, whatever the turn does to its back.</summary>
        public static bool FakeInward;
#else
            => back.y;
#endif
        /// <summary>Of the bare playing hand: tip of the middle finger and how far the thumb is away from it.</summary>
        public Vector3 MiddleTip { get; private set; } public float MiddleGap { get; private set; } = 1;
#if UNITY_EDITOR
        public bool Pokes => Bare || Beam == null; public bool Bare => bare || FakeBare; public static bool FakeBare; public static float FakeGap = .1f;
#else
        /// <summary>A fingertip can press things by touching them. A controller cannot: it bumps into the disk all the time, so it has to point and pull the trigger.</summary>
        public bool Pokes => bare; public bool Bare => bare;
#endif
        Vector3 along; float rollRest, rollTop;
        /// <summary>The disk is on the right arm.</summary>
        public static bool Swapped => Settings.Now.leftHanded;
        /// <summary>Right hand holds something between thumb and index finger; Down and Up are true for one frame.</summary>
        public bool RightPinch { get; private set; }
        public bool RightPinchDown { get; private set; }
        public bool RightPinchUp { get; private set; }
        public Vector3 RightPinchPos { get; private set; }
        /// <summary>The playing hand grips something: the grip button of the controller, or the bare hand closes to a fist.</summary>
        public bool RightGrab { get; private set; }
        public bool RightGrabDown { get; private set; }
        /// <summary>Straight out of the right controller; null with bare hands.</summary>
        public Ray? Beam { get; private set; }
        /// <summary>The right (0) or left (1) thumbstick was pushed to the left (-1) or right (1) in this frame; it repeats while it is held.</summary>
        public int Stick(int hand) => step[hand];
        /// <summary>The same for down (1) and up (-1).</summary>
        public int Lift(int hand) => rise[hand]; readonly int[] rise = new int[2]; readonly float[] riseAgain = new float[2];
        public bool Down(Btn b) => held[(int)b] == 1;
        /// <summary>Pressed and let go again quickly. A key that also means something when it is held counts only then: holding it never sets anything off by mistake.</summary>
        public bool Tapped(Btn b) => tap[(int)b];
        /// <summary>When the last tap began: a window that came up later was not meant by it.</summary>
        public float TapBegan { get; private set; }
        /// <summary>Bare hands: thumb on middle finger, only for a moment. This is their B.</summary>
        public bool MiddleTapped { get; private set; } float midAt; bool midLeft;
        /// <summary>Back, out of what is open right now: B or Y the moment it goes down; bare hands thumb on middle finger for a moment (only resting there while the index finger swipes does not count).</summary>
        public bool BackDown => Down(Btn.B) || Down(Btn.Y) || MiddleTapped;
        bool Long(Btn b) => !used[(int)b] && Held(b) > Tap; const float Tap = .35f; readonly bool[] tap = new bool[6], used = new bool[6];
        /// <summary>What is pressed right now has already done something, in a menu for example: letting go or holding on means nothing more.</summary>
        public void UseKeys() { for (int i = 0; i < held.Length; i++) { used[i] |= held[i] > 0; tap[i] = false; } }
        /// <summary>Seconds a button has been held, 0 when it is not pressed.</summary>
        public float Held(Btn b) => held[(int)b] > 0 ? Mathf.Max(.001f, Clock.Now - since[(int)b]) : 0;
        /// <summary>The pull of the trigger has been used (a key was pressed with it): nothing else reacts to it.</summary>
        public void UsePinch() => RightPinchDown = false;
        /// <summary>The system moved the tracking origin: a room alignment from before is void.</summary>
        public event Action OriginMoved;

        XRHandSubsystem hands;
        readonly List<XRHandSubsystem> handList = new List<XRHandSubsystem>();
        readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();
        readonly HashSet<XRInputSubsystem> hooked = new HashSet<XRInputSubsystem>();
        class Ctl { public InputAction pos, rot, aim, trigger, grip, tracked, stick; }
        readonly Ctl[] ctl = new Ctl[2]; readonly InputAction[] btn = new InputAction[7]; readonly int[] held = new int[6], step = new int[2]; readonly float[] since = new float[6], again = new float[2];
        /// <summary>The game is played with the controllers right now (otherwise with bare hands). Never both: see Choose.</summary>
        public bool DiskByController => !bare;
        readonly Steady calm = new Steady(); bool bare, openL, openR, openG; float handsFor; readonly Vector3[] ctlAt = new Vector3[2]; readonly Quaternion[] ctlTurn = { Quaternion.identity, Quaternion.identity }; readonly float[] ctlMoved = new float[2]; readonly bool[] ctlOn = new bool[2];
        /// <summary>
        /// Controllers in the hands: only they count, bare hands are not even read. Put away: only the hands count, for both sides at once.
        /// A controller that lies on the table does not move and does not count, even if the headset still reports it. A headset without usable hand tracking (PICO) always stays with the controllers.
        /// </summary>
        void Choose(float now)
        {
            bool live = false, was = bare; for (int i = 0; i < 2; i++)
            {
                var c = ctl[i]; bool on = c.tracked.ReadValue<float>() > .5f; if (on)
                {
                    var p = c.pos.ReadValue<Vector3>(); var q = c.rot.ReadValue<Quaternion>(); bool used = c.trigger.ReadValue<float>() > .3f || c.grip.ReadValue<float>() > .3f || c.stick.ReadValue<Vector2>().magnitude > .4f;
                    if (was && !ctlOn[i]) { ctlAt[i] = p; ctlTurn[i] = q; } else if (was) { ctlAt[i] = Vector3.MoveTowards(ctlAt[i], p, .02f * Clock.Delta); ctlTurn[i] = Quaternion.RotateTowards(ctlTurn[i], q, 10 * Clock.Delta); }      // put away it trembles, drifts and comes and goes: only a trigger or really picking it up counts
                    if (!was && !ctlOn[i] || used || Vector3.Distance(p, ctlAt[i]) > (was ? .05f : .006f) || Quaternion.Angle(q, ctlTurn[i]) > (was ? 25 : 2.5f)) { ctlAt[i] = p; ctlTurn[i] = q; ctlMoved[i] = now; } live |= now - ctlMoved[i] < 2;
                }
                ctlOn[i] = on;
            }
            if (Headset.Now.Hands) Rouse(live || hands != null && (hands.leftHand.isTracked || hands.rightHand.isTracked));
            if (!Headset.Now.Hands || hands == null) { bare = false; handsFor = 0; } else if (live) { bare = false; handsFor = 0; } else if (hands.leftHand.isTracked || hands.rightHand.isTracked) { handsFor += Clock.Delta; if (handsFor > .4f) bare = true; } else handsFor = 0;
            if (bare == was) return;
            // fingers that are still closed from putting down or picking up do nothing until they have opened once, and the hand does not count as turned
            calm.Forget(); openL = openR = openG = false; palmUp = true; palmFor = callFor = 0; midL = midR = false; Debug.Log("[Duell] Steuerung: " + (bare ? "Haende" : "Controller")); Told?.Invoke("Steuerung: " + (bare ? "Haende" : "Controller"));
        }
        bool pinched, leftCtl, rightCtl, midL, midR, palmUp; Vector3 back; float palmFor; static readonly int[] plain = { 0, 1, 2, 3, 4, 5 }, swapped = { 2, 3, 0, 1, 4, 6 };
        float startTime, lastRight, lastLeft;

        public static Rig Create()
        {
            var go = new GameObject("Rig"); go.SetActive(false);
            var r = go.AddComponent<Rig>(); Floor = 0; Carried = Pose.identity; Bright = false; r.Build(); go.SetActive(true);
            return r;
        }

        void Build()
        {
            var off = new GameObject("Offset"); off.transform.SetParent(transform, false);
            var c = new GameObject("Main Camera") { tag = "MainCamera" };
            c.transform.SetParent(off.transform, false);
            Cam = c.AddComponent<Camera>();
            Cam.nearClipPlane = 0.02f; Cam.farClipPlane = 200f; Cam.allowHDR = false;
            Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = Color.clear;   // alpha 0 = passthrough
            c.AddComponent<AudioListener>();
            var d = c.AddComponent<TrackedPoseDriver>();
            d.positionInput = new InputActionProperty(Act("Vector3", "<XRHMD>/centerEyePosition"));
            d.rotationInput = new InputActionProperty(Act("Quaternion", "<XRHMD>/centerEyeRotation"));
            var o = gameObject.AddComponent<XROrigin>();
            o.Origin = gameObject; o.CameraFloorOffsetObject = off; o.Camera = Cam;
            o.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor; o.CameraYOffset = 0f;
            Headset.Now.Begin(gameObject, Cam);
            string l = "<XRController>{LeftHand}/", r = "<XRController>{RightHand}/";
            for (int i = 0; i < 2; i++) { var p = i == 0 ? l : r; ctl[i] = new Ctl { pos = Act("Vector3", p + "devicePosition"), rot = Act("Quaternion", p + "deviceRotation"), aim = Act("Quaternion", p + "pointerRotation"), trigger = Act("Axis", p + "trigger"), grip = Act("Axis", p + "grip"), tracked = Act("Button", p + "isTracked"), stick = Act("Vector2", p + "thumbstick") }; }
            btn[0] = Act("Button", r + "primaryButton"); btn[1] = Act("Button", r + "secondaryButton"); btn[2] = Act("Button", l + "primaryButton"); btn[3] = Act("Button", l + "secondaryButton"); btn[4] = Act("Button", l + "menu"); btn[5] = Act("Button", r + "thumbstickClicked"); btn[6] = Act("Button", l + "thumbstickClicked");
        }

        /// <summary>Where somebody stands: the headset sits in front of the face, and who looks down moves it even further forward.</summary>
        public static Vector3 Feet(Pose head) { var p = head.position; p.y = 0; return p; }
        public Vector3 Stand => Feet(new Pose(Cam.transform.position, Cam.transform.rotation));

        /// <summary>Darkens the real room behind everything: 0 = clear view, 1 = black.</summary>
        public void Dim(float v) { if (!Cam) return; v = Library.Ride ? 0 : Mathf.Clamp(v, 0, Bright ? .1f : Darkest);      // 5D's: whoever rides always sees the real way as bright as it is
             Cam.backgroundColor = new Color(Shade.r * v, Shade.g * v, Shade.b * v, v); }
        /// <summary>The real surroundings stay visible at any time, whatever an effect asks for: people move around outdoors.</summary>
        public const float Darkest = .45f;
        /// <summary>What the room is covered with: black as a rule, red or bright at the end of a duel.</summary>
        public Color Shade = Color.black;

        static InputAction Act(string type, string path)
        {
            var a = new InputAction(path, InputActionType.Value, path, expectedControlType: type);
            a.Enable(); return a;
        }

        /// <summary>For the log: with what the game is played, and when nothing was to be seen of it.</summary>
        public static Action<string> Told; readonly Rouser rouser = new Rouser();
        /// <summary>At the very first start on the Quest, after the window for the file access, bare hands were not seen until the app was started anew. Nobody tells the game about it, so their tracking is started once more when neither a hand nor a controller in use has been seen for some seconds.</summary>
        void Rouse(bool seen)
        {
            if (!rouser.Due(seen, Time.unscaledTime)) return; Told?.Invoke($"Keine Hand zu sehen, Handerkennung {(hands == null ? "fehlt" : hands.running ? "laeuft" : "steht")}: neu gestartet"); Headset.Now.Rouse();
        }

        void OnApplicationFocus(bool f)
        {
            rouser.Again(); if (f && Cam) Headset.Now.Resume();
        }

        public void Tick()
        {
            if (Headset.Now.Hands && (hands == null || !hands.running))
            {
                SubsystemManager.GetSubsystems(handList);
                hands = handList.Find(h => h.running);
            }
            SubsystemManager.GetSubsystems(inputs);
            foreach (var s in inputs) if (hooked.Add(s)) s.trackingOriginUpdated += _ => { if (Clock.Now - startTime > 5f) OriginMoved?.Invoke(); };
            if (startTime == 0f) startTime = Clock.Now;

            bool pinch = false, pinchR = false, ml = false, mr = false; int disk = Swapped ? 1 : 0; Ctl cl = ctl[disk], cr = ctl[1 - disk];
            LeftTracked = RightTracked = false; Beam = null; float now = Clock.Now;
            Choose(now); if (bare) { leftCtl = rightCtl = false; ReadHand(Swapped ? hands.rightHand : hands.leftHand, true, ref pinch, ref ml); LeftTracked = calm.Take(LeftTracked, LeftWrist, now, out var rest); LeftWrist = rest; ReadHand(Swapped ? hands.leftHand : hands.rightHand, false, ref pinchR, ref mr); }
            if (bare) { } else if (cl.tracked.ReadValue<float>() > 0.5f) { LeftWrist = Wrist(cl, !Swapped, out var tip, out _); LeftTip = tip; LeftTracked = leftCtl = true; lastLeft = now; }
            else if (leftCtl && now - lastLeft < .5f) LeftTracked = true;       // a controller that is out of sight for a moment stays where it was
            if (!bare && cr.tracked.ReadValue<float>() > 0.5f) { RightWrist = Wrist(cr, Swapped, out var tip, out var aim); back = aim * (Swapped ? Vector3.left : Vector3.right); along = aim * Vector3.forward; RightTip = RightPinchPos = tip; Beam = new Ray(tip, aim * Vector3.forward); RightTracked = rightCtl = true; }
            if (leftCtl) pinch = cl.trigger.ReadValue<float>() > (pinched ? .4f : .6f); if (rightCtl) pinchR = cr.trigger.ReadValue<float>() > (RightPinch ? 0.4f : 0.6f);
#if UNITY_EDITOR
            if (Fake == null)
#endif
            for (int i = 0; i < held.Length; i++) Button(i, !bare && btn[(Swapped ? swapped : plain)[i]].ReadValue<float>() > .5f); Push(0, bare ? Vector2.zero : cr.stick.ReadValue<Vector2>()); Push(1, bare ? Vector2.zero : cl.stick.ReadValue<Vector2>());
            ReadFists(); var fist = Fists[Swapped ? 0 : 1]; bool grab = RightTracked && (rightCtl ? cr.grip.ReadValue<float>() > (RightGrab ? .35f : .6f) : fist.seen && fist.closed); if (!openL) { openL = !pinch; pinch = false; } if (!openR) { openR = !pinchR; pinchR = false; } if (!openG) { openG = !grab; grab = false; }
#if UNITY_EDITOR
            if (FakeFists != null) { Fists[0] = FakeFists[0]; Fists[1] = FakeFists[1]; }
            Fake?.Invoke(this); if (Fake != null) { pinchR = fakePinch; pinch = fakeLeft; along = FakeTurn * Vector3.forward; back = FakeTurn * (FakeRoll is float fr ? new Vector3(Mathf.Cos(fr * Mathf.Deg2Rad), -Mathf.Sin(fr * Mathf.Deg2Rad), 0) : FakePalm ? Vector3.down : Vector3.up); mr = FakeMiddle; grab = FakeGrab; for (int i = 0; i < held.Length; i++) Button(i, FakeButton == (Btn)i); Push(0, new Vector2(FakeStick, 0)); }
#endif
            if (!RightTracked) pinchR = RightPinch && Clock.Now - lastRight < 0.4f;      // a short loss of tracking does not drop the card
            else lastRight = Clock.Now;
            if (!RightTracked) grab = RightGrab && Clock.Now - lastRight < .4f; RightGrabDown = grab && !RightGrab; RightGrab = grab;
            RightPinchDown = pinchR && !RightPinch; RightPinchUp = !pinchR && RightPinch; RightPinch = pinchR;
            LeftPinchDown = pinch && !pinched; pinched = pinch; float mid = Clock.Now - midAt; MiddleTapped = (midL || midR) && !ml && !mr && (midLeft ? LeftTracked : RightTracked) && mid > .04f && mid <= Tap; if (MiddleTapped) TapBegan = midAt; if (!midL && !midR && (ml || mr)) { midAt = Clock.Now; midLeft = ml; } midL = ml; midR = mr; Refusing = !bare && (Long(Btn.B) || Long(Btn.Y)) || (ml || mr) && Clock.Now - midAt > Tap; bool second = !bare && (Long(Btn.A) || Long(Btn.X)) && !Refusing, open = !rightCtl && RightTracked && back.y < (Calling ? -.5f : -.7f) && !RightPinch && !RightGrab && !ml && !mr && !palmUsed; callFor = open || second ? callFor + Clock.Delta : 0; Calling = callFor > (second ? 0 : Tap);
            // how far the hand has turned since it was calm counts, not only how it is held: that works from every position. It has to come back a good way before the next turn counts
            PalmTurned = false; if (!RightTracked) return; float roll = Mathf.Asin(Mathf.Clamp(-Palm, -1, 1)) * Mathf.Rad2Deg, step = Clock.Delta;      // -90: back of the hand up, 90: palm up
            if (palmUp) { rollTop = Mathf.Max(rollTop, roll); if (rollTop - roll > 40 || roll < 10) { palmUp = palmUsed = false; palmFor = 0; rollRest = roll; } return; }
            rollRest = Mathf.Min(roll, Mathf.MoveTowards(rollRest, Mathf.Min(roll, 20), step * 15)); palmFor = roll > 50 || roll - rollRest > 55 && roll > (bare ? 37 : 25) ? palmFor + step : 0;
            if (palmFor > .05f) { palmUp = PalmTurned = true; rollTop = roll; }
        }
        /// <summary>How the playing hand is held: with a controller exactly the controller itself, nothing smoothed, nothing corrected. What lies in the hand is fixed to this.</summary>
        public Quaternion Hand => along.sqrMagnitude < .5f ? Quaternion.identity : Quaternion.LookRotation(along, back);

#if UNITY_EDITOR
        /// <summary>Only for the play test in the editor: pretended hands.</summary>
        public static Action<Rig> Fake; bool fakePinch;
        public static Btn? FakeButton; public static float FakeStick; public static float? FakeRoll; public static bool FakePalm, FakeMiddle, FakeGrab, fakeLeft; public static Vector3? FakeLeftTip; public static FistState[] FakeFists; public static Quaternion FakeTurn = Quaternion.identity;
        /// <summary>A pretended right controller that points this way.</summary>
        public void PretendBeam(Vector3 at) => Beam = new Ray(RightTip, at - RightTip);
        public void Pretend(Pose leftWrist, Vector3 rightTip, bool pinch) { LeftTracked = RightTracked = true; LeftWrist = leftWrist; LeftTip = FakeLeftTip ?? LeftTip; RightTip = RightPinchPos = rightTip; RightWrist = new Pose(rightTip, FakeTurn); fakePinch = pinch; if (FakeBare) { MiddleTip = rightTip + FakeTurn * new Vector3(.022f, 0, .006f); MiddleGap = FakeMiddle ? .015f : FakeGap; } }
#endif

        void Button(int i, bool on) { tap[i] = !on && held[i] > 0 && !used[i] && Clock.Now - since[i] <= Tap; if (tap[i]) TapBegan = since[i]; if (on && held[i] == 0) { since[i] = Clock.Now; used[i] = false; } held[i] = on ? held[i] + 1 : 0; }
        void Push(int i, Vector2 v)
        {
            rise[i] = 0; if (Mathf.Abs(v.y) < .55f || Mathf.Abs(v.x) > Mathf.Abs(v.y)) { if (v.magnitude < .35f) riseAgain[i] = 0; } else if (Clock.Now >= riseAgain[i]) { rise[i] = v.y > 0 ? -1 : 1; riseAgain[i] = Clock.Now + (riseAgain[i] == 0 ? .4f : .16f); }
            step[i] = 0; if (Mathf.Abs(v.x) < .55f || Mathf.Abs(v.y) > Mathf.Abs(v.x)) { if (v.magnitude < .35f) again[i] = 0; return; } if (Clock.Now < again[i]) return;
            step[i] = v.x > 0 ? 1 : -1; again[i] = Clock.Now + (again[i] == 0 ? .45f : .2f);
        }
        /// <summary>Where the wrist is in a hand that holds a controller. Its pointing direction runs along the forearm; the disk lies half way between thumb and back of the hand, so it can be read without twisting the arm.</summary>
        static Pose Wrist(Ctl c, bool left, out Vector3 tip, out Quaternion aim)
        {
            var p = Real(c.pos.ReadValue<Vector3>()); aim = c.aim.ReadValue<Quaternion>(); if (Quaternion.Dot(aim, aim) < .5f) aim = c.rot.ReadValue<Quaternion>(); if (Quaternion.Dot(aim, aim) < .5f) aim = Quaternion.identity; aim = Carried.rotation * aim;
            Vector3 f = aim * Vector3.forward, back = aim * (left ? Vector3.left : Vector3.right); tip = p + f * .08f; var q = aim; Headset.Now.Held(ref p, ref q); f = q * Vector3.forward; back = q * (left ? Vector3.left : Vector3.right); return new Pose(p - f * .06f, Quaternion.LookRotation(f, back + q * Vector3.up));
        }
        /// <summary>A short tremble of the right controller.</summary>
        public void Buzz(float strength, float time = .02f) { if (rightCtl) UnityEngine.XR.InputDevices.GetDeviceAtXRNode(Swapped ? XRNode.LeftHand : XRNode.RightHand).SendHapticImpulse(0, strength, time); }

        public void BuzzBoth(float strength, float time) { foreach (var n in new[] { XRNode.LeftHand, XRNode.RightHand }) { var d = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(n); if (d.isValid) d.SendHapticImpulse(0, strength, time); } }

        void ReadHand(XRHand h, bool left, ref bool pinch, ref bool middle)
        {
            if (!h.isTracked || !Joint(h, XRHandJointID.Wrist, out var w) || !Joint(h, XRHandJointID.IndexTip, out var t)) return;
            bool was = left ? pinched : RightPinch; var mid = t.position;
            if (!left && Joint(h, XRHandJointID.MiddleTip, out var mt0)) { MiddleTip = mt0.position; MiddleGap = Joint(h, XRHandJointID.ThumbTip, out var th0) ? Vector3.Distance(th0.position, mt0.position) : 1; }
            if (Joint(h, XRHandJointID.ThumbTip, out var th)) { pinch = Vector3.Distance(th.position, t.position) < (was ? 0.035f : 0.018f); mid = (th.position + t.position) * 0.5f; if (!pinch && Joint(h, XRHandJointID.MiddleTip, out var mt)) middle = Vector3.Distance(th.position, mt.position) < ((left ? midL : midR) ? .04f : .02f); }
            // the turn of the wrist comes from where the joints are: the headsets do not agree on the axes they report
            if (Joint(h, XRHandJointID.MiddleProximal, out var m) && Joint(h, XRHandJointID.IndexProximal, out var i) && Joint(h, XRHandJointID.LittleProximal, out var l))
            {
                var f = m.position - w.position; var side = i.position - l.position; var up = left != Swapped ? Vector3.Cross(f, side) : Vector3.Cross(side, f); if (f.sqrMagnitude > 1e-6f && up.sqrMagnitude > 1e-9f) w.rotation = Quaternion.LookRotation(f, up);
            }
            if (left) { LeftTracked = true; LeftWrist = w; LeftTip = t.position; }
            else { RightTracked = true; RightWrist = w; RightTip = t.position; RightPinchPos = mid; back = w.rotation * Vector3.up; along = w.rotation * Vector3.forward; }
        }
    }
}
