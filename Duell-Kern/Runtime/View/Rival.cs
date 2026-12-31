using System.Collections;
using System.Collections.Generic;
using Duell.Rules;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The virtual opponent: an android in a long coat with a duel disk on the left arm. It is put down a few metres in front of the player and stays exactly there, so one can
    /// walk around it like around a person. In the duel it draws, lays cards, points at what it attacks and takes blows. The body is made of stiff parts (Werkstatt~/teile4.py);
    /// everything is computed in the room of its feet: x right, y up, z to the front.
    /// </summary>
    public class Rival
    {
        /// <summary>How tall it stands in metres, up to the tip of its crest, and what its parts are enlarged by for that: as they are built they reach up to Built.</summary>
        public const float Tall = 2.43f, Built = 1.868f, Size = Tall / Built; const float Away = 4.8f, Upper = .285f, Fore = .25f, Thigh = .44f, Shin = .41f; readonly Rig rig; readonly ArmDevice arm; readonly Transform root; readonly List<Part> parts = new List<Part>(); readonly List<Mesh> meshes = new List<Mesh>(); readonly Color glow;
        readonly Transform hips, chest, head; readonly Transform[] upper = new Transform[2], fore = new Transform[2], hand = new Transform[2], thigh = new Transform[2], shin = new Transform[2], foot = new Transform[2], coat = new Transform[2]; Part flatHand, pointHand;
        DuelView view; float gone = 1, wantGone, yaw, wantYaw, seed = Random.value * 20; bool leaving; CardObj card;
        // what the body does right now, 0..1 each, and where the free hand goes
        float duel, kneel, wantKneel, hurt, cheer, wantCheer, twist, wantTwist, lean, wantLean, point; Vector3 free, freeSpeed, freeGoal; bool busy; float headYaw, headPitch, swing, swingSpeed, lastTwist; Vector3? gaze; int act;
        static readonly Vector3 Hang = new Vector3(.29f, .93f, .1f), Ready = new Vector3(.3f, 1.02f, .24f);

        public Rival(Rig rig, ArmDevice arm)
        {
            this.rig = rig; this.arm = arm; var tones = new[] { "5fe3d6", "ffc857", "ff6a5a", "b48cff", "6fe36a", "ff8ad0" }; glow = Look.Hex("#" + tones[Random.Range(0, tones.Length)]); root = new GameObject("KI").transform; root.localScale = Vector3.one * Size;
            hips = Joint("rv_huefte", 1); chest = Joint("rv_brust", 1); head = Joint("rv_kopf", 1);
            for (int i = 0; i < 2; i++) { int m = i == 0 ? 1 : -1; upper[i] = Joint("rv_oberarm", m); fore[i] = Joint("rv_unterarm", m); hand[i] = Joint("rv_hand", m); if (i == 1) { flatHand = parts[parts.Count - 1]; pointHand = Add("rv_zeigen", hand[1], m); pointHand.t.gameObject.SetActive(false); } thigh[i] = Joint("rv_schenkel", m); shin[i] = Joint("rv_wade", m); foot[i] = Joint("rv_fuss", m); coat[i] = Joint("rv_schoss", m); }
            free = freeGoal = Hang; Put(Away);
        }
        Transform Joint(string part, int mirror) { var j = new GameObject(part).transform; j.SetParent(root, false); Add(part, j, mirror); return j; }
        /// <summary>The parts look to -z and the left side is the modelled one; what shines takes the colour of this opponent.</summary>
        Part Add(string name, Transform joint, int mirror)
        {
            var p = new Part(name, joint, Vector3.zero, 1, Quaternion.Euler(0, 180, 0)); p.t.localScale = new Vector3(mirror, 1, 1); var f = p.t.GetComponent<MeshFilter>(); var m = Object.Instantiate(f.sharedMesh); var c = m.colors32; Color32 g = glow;
            for (int i = 0; i < c.Length; i++) if (c[i].a < 128) c[i] = new Color32(g.r, g.g, g.b, c[i].a); m.colors32 = c; f.sharedMesh = m; meshes.Add(m); p.Edge(glow * 2); p.Dissolve = 1; parts.Add(p); return p;
        }

        // ------------------------------------------------------------------ its place
        public Vector3 Feet => root.position; float keep = Away;
        public float From(Vector3 p) { var d = p - root.position; d.y = 0; return d.magnitude; }
        /// <summary>The system has moved the room: the same distance in front of the player again.</summary>
        public void Again() => Put(keep);
        /// <summary>To this place, or back to the usual one.</summary>
        public void Behind(Vector3 at) => Put(at); public void Free() => Put(Away);
        /// <summary>The numbers of the room have changed, the place in it has not.</summary>
        public void Shift(System.Func<Vector3, Vector3> to, float turn) { root.position = to(root.position); yaw += turn; wantYaw += turn; }
        /// <summary>It rides on this motorbike, next to the player (Ride); null = it stands on its feet.</summary>
        public void Rides(Transform on) { bike = on; if (!on) wantYaw = yaw; } Transform bike; float seat; public Quaternion Facing => Quaternion.Euler(0, yaw, 0);
        public void Place(Pose p, float dt) { root.position = p.position; yaw = wantYaw = p.rotation.eulerAngles.y; root.rotation = Facing; }
        void Put(float far)
        {
            var c = rig.Cam.transform; var f = Vector3.ProjectOnPlane(c.forward, Vector3.up); f = f.sqrMagnitude < .01f ? Vector3.forward : f.normalized; Put(rig.Stand + f * far);
        }
        void Put(Vector3 at)
        {
            var f = at - rig.Stand; f.y = 0; root.position = at; yaw = wantYaw = Quaternion.LookRotation(-f).eulerAngles.y; keep = f.magnitude;
            gone = 1; wantGone = 0; Sfx.Play("summon", root.position); Fx.Ring(root.position + Vector3.up * .02f, 2.2f, glow * 1.5f, .9f); Fx.Burst(root.position + Vector3.up * .9f, glow * 1.5f, 60, .7f, .03f, .5f, .8f);
        }
        public void Begin(DuelView v) { Rescue(); view = v; keep = From(rig.Stand); var d = rig.Stand - root.position; d.y = 0; wantYaw = Quaternion.LookRotation(d).eulerAngles.y; wantKneel = wantCheer = 0; }
        public void End() { Rescue(); view = null; act++; busy = false; Drop(); wantKneel = wantCheer = wantTwist = wantLean = point = 0; gaze = null; freeGoal = Hang; }

        // ------------------------------------------------------------------ what others need to know
        Pose headPose = Pose.identity, wrist = Pose.identity; public Pose Head => headPose; public Pose Wrist => wrist;

        // ------------------------------------------------------------------ what happens in the duel
        public void Noted(Frame f)
        {
            bool mine = f.player == 1; switch (f.kind)
            {
                case NoteKind.Turn: if (mine) Do(Gesture(new Vector3(.34f, 1.42f, .3f), .35f)); break;
                case NoteKind.Draw: if (mine) Do(Drawing(f.turn == 0 ? .5f : 1)); break;
                case NoteKind.Summon: case NoteKind.SpecialSummon: case NoteKind.Set: if (mine) Do(Laying(f.kind == NoteKind.Set, f.kind != NoteKind.Set, Zone.Monster)); break;
                case NoteKind.Activate: if (mine) Do(Laying(false, true, Zone.Spell)); break;
                case NoteKind.Attack: if (mine) Do(Pointing(bike ? rig.Stand + Vector3.up * .8f : root.TransformPoint(new Vector3(0, .8f, keep * .7f / Size)))); break;
                case NoteKind.Damage: if (mine && f.n > 0) { hurt = Mathf.Clamp(.45f + f.n / 2500f, .45f, 1); if (f.n >= 1500) Fx.Burst(chest.position + Vector3.up * .25f, glow * 1.6f, 40, 1.2f, .03f, .15f); } break;
                case NoteKind.Win when f.player < 2: act++; busy = false; Drop(); if (mine) wantCheer = 1; else wantKneel = 1; break;
            }
        }
        /// <summary>The ground under it opens (Abyss): it looks down, jumps up, waves its arms, and falls with the last piece: it stands on that piece and goes down exactly as fast.</summary>
        public void Sink(float wait, float slow) { sinkAt = Time.time + wait; sinkSlow = slow; }
        float sinkAt = -1, sinkSlow = 1, panic, drop;
        void Sinking()
        {
            float t = (Time.time - sinkAt) / sinkSlow; if (sinkAt < 0 || t < 0) return; if (t > Abyss.Crack) gaze = root.position + root.forward * .5f; if (t > Abyss.Break) wantKneel = 0; panic = Mathf.Clamp01((t - Abyss.Break) / 1.2f);
            if (t > Abyss.Break) kneel = Mathf.MoveTowards(kneel, 0, Time.deltaTime * 1.6f); if (t < Abyss.Island - .45f) return;
            float f = t - Abyss.Island; if (!falls) { falls = true; Sfx.Play("wind", chest.position); } drop = Abyss.Fallen(f); if (f > 1.6f) wantGone = 1; var p = root.position; p.y = -Mathf.Min(drop, 30); root.position = p;
        }
        bool falls; void Rescue() { sinkAt = -1; panic = 0; falls = false; if (drop == 0) return; drop = 0; var p = root.position; p.y = 0; root.position = p; gone = 1; wantGone = 0; }
        void Do(IEnumerator e) { act++; Drop(); busy = true; Runner.I.StartCoroutine(Run(e, act)); }
        IEnumerator Run(IEnumerator e, int me) { while (act == me && root && e.MoveNext()) yield return e.Current; if (act == me) { busy = false; point = 0; gaze = null; wantTwist = wantLean = 0; Drop(); freeGoal = view ? Ready : Hang; } }

        Vector3 Local(Vector3 world) => root.InverseTransformPoint(world);
        void Take(int id) { Drop(); card = new CardObj(null, .06f * Size, id); } void Drop() { card?.Dispose(); card = null; }
        /// <summary>The hand goes to the deck and pulls a card out in one large sweep.</summary>
        IEnumerator Drawing(float full)
        {
            gaze = arm.Point(Zone.Deck); wantTwist = -14 * full; for (float t = 0; t < .24f; t += Time.deltaTime) { freeGoal = Local(arm.Point(Zone.Deck)) + new Vector3(.02f, .05f, 0); yield return null; }
            Take(0); Sfx.Play("draw", hand[1].position); wantTwist = 26 * full; gaze = null; freeGoal = Vector3.Lerp(new Vector3(.4f, 1.3f, .3f), new Vector3(.56f, 1.55f, .1f), full); for (float t = Hidden; t > 0; t -= Time.deltaTime) yield return null; freeGoal = new Vector3(.26f, 1.24f, .36f); wantTwist = 0; for (float t = .22f; t > 0; t -= Time.deltaTime) yield return null;
        }
        const float Hidden = .42f;
        /// <summary>A card goes from the fan to the disk; then the arm shows the field what is coming.</summary>
        IEnumerator Laying(bool down, bool show, Zone z)
        {
            freeGoal = new Vector3(.25f, 1.26f, .38f); gaze = root.TransformPoint(new Vector3(.23f, 1.28f, .4f)); for (float t = .16f; t > 0; t -= Time.deltaTime) yield return null; Take(0); int seat = Random.Range(1, 4);
            for (float t = .3f; t > 0; t -= Time.deltaTime) { freeGoal = Local(arm.Point(z, seat)) + Vector3.up * .05f; gaze = arm.Point(z, seat); yield return null; }
            Drop(); Sfx.Play("place", arm.Point(z, seat)); if (down) { for (float t = .2f; t > 0; t -= Time.deltaTime) yield return null; yield break; }
            gaze = null; if (show) { wantTwist = 18; freeGoal = new Vector3(.42f, 1.42f, .42f); for (float t = .8f; t > 0; t -= Time.deltaTime) yield return null; }
        }
        IEnumerator Pointing(Vector3 at)
        {
            wantTwist = -18; freeGoal = new Vector3(.42f, 1.5f, -.1f); for (float t = .2f; t > 0; t -= Time.deltaTime) yield return null; point = 1; wantTwist = 24; wantLean = 9; var to = Local(at); var from = new Vector3(.2f, 1.42f, 0); freeGoal = from + (to - from).normalized * .54f; Sfx.Play("wind", hand[1].position); for (float t = 1.1f; t > 0; t -= Time.deltaTime) yield return null;
        }
        IEnumerator Gesture(Vector3 at, float time) { freeGoal = at; wantTwist = 10; for (float t = time; t > 0; t -= Time.deltaTime) yield return null; }

        // ------------------------------------------------------------------ the body, every frame
        static Quaternion Down(Vector3 dir, Vector3 front) { var f = Vector3.ProjectOnPlane(front, dir); if (f.sqrMagnitude < 1e-5f) f = Vector3.ProjectOnPlane(Vector3.up, dir); return Quaternion.LookRotation(f, -dir); }
        /// <summary>Elbow or knee between two points; pole says to which side it bends.</summary>
        static Vector3 Bend(Vector3 a, ref Vector3 b, float l1, float l2, Vector3 pole)
        {
            var d = b - a; float n = Mathf.Clamp(d.magnitude, .12f, l1 + l2 - .002f); d = d.normalized; b = a + d * n; float x = (l1 * l1 - l2 * l2 + n * n) / (2 * n), h = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x)); return a + d * x + Vector3.ProjectOnPlane(pole, d).normalized * h;
        }
        static void Set(Transform t, Vector3 p, Quaternion q) { t.localPosition = p; t.localRotation = q; }
        public void Tick(Vector3 eye)
        {
            if (!root) return; Sinking(); float dt = Mathf.Min(.05f, Time.deltaTime), now = Time.time + seed; float k(float s) => 1 - Mathf.Exp(-dt * s); if (gone != wantGone) { gone = Mathf.MoveTowards(gone, wantGone, dt * .9f); foreach (var p in parts) p.Dissolve = gone; }
            if (!bike) { var d = eye - root.position; d.y = 0; if (d.sqrMagnitude > .09f) { float w = Quaternion.LookRotation(d).eulerAngles.y; if (Mathf.Abs(Mathf.DeltaAngle(wantYaw, w)) > 28) wantYaw = w; } }
            yaw = Mathf.LerpAngle(yaw, wantYaw, k(3)); root.rotation = Quaternion.Euler(-Mathf.Min(38, drop * 14) + Mathf.Sin(now * 9) * 3 * panic, yaw, Mathf.Sin(now * 7) * 4 * panic);
            duel = Mathf.MoveTowards(duel, view ? 1 : 0, dt * 1.6f); kneel = Mathf.MoveTowards(kneel, wantKneel, dt * .8f); cheer = Mathf.MoveTowards(cheer, wantCheer, dt * 1.5f); hurt = Mathf.MoveTowards(hurt, 0, dt * 1.3f); twist = Mathf.Lerp(twist, wantTwist, k(7)); lean = Mathf.Lerp(lean, wantLean, k(6));
            float e = Fx.Ease(duel), kn = Fx.Ease(kneel), ch = Fx.Ease(cheer), hit = Mathf.Sin(hurt * Mathf.PI * .5f) * hurt, breath = Mathf.Sin(now * 1.5f), sway = Mathf.Sin(now * .6f);
            // hips and feet; on the motorbike it sits and the feet are on the pegs
            seat = Mathf.MoveTowards(seat, bike ? 1 : 0, dt * 1.5f); float sits = Fx.Ease(seat);
            var h = new Vector3(sway * .018f, .955f - .035f * e - .43f * kn + breath * .003f, -.02f * e - .09f * hit + lean * .006f); h.y += .06f * sits; h.z -= .22f * sits; var hq = Quaternion.Euler(kn * 6, twist * .35f, sway * 1.2f); Set(hips, h, hq);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1; var j = h + hq * new Vector3(s * .092f, -.05f, 0); bool back = i == 1; var a = new Vector3(s * (.115f + .035f * e), .085f, (back ? -.13f : .12f) * e); if (back) a = Vector3.Lerp(a, new Vector3(.12f, .1f, -.42f), kn); else a = Vector3.Lerp(a, new Vector3(-.13f, .085f, .2f), kn); a = Vector3.Lerp(a, new Vector3(s * .23f, .36f, .14f), sits);
                var knee = Bend(j, ref a, Thigh, Shin, new Vector3(s * .12f, 0, 1)); Set(thigh[i], j, Down(knee - j, Vector3.forward)); Set(shin[i], knee, Down(a - knee, back && kn > .5f ? Vector3.down : Vector3.forward)); Set(foot[i], a, Quaternion.Euler(back ? 62 * kn : 0, s * (8 + 12 * e), 0));
            }
            // trunk and head
            var c = h + hq * new Vector3(0, .09f, 0); var cq = Quaternion.Euler(3 * e + lean + breath * .8f - hit * 20 + kn * 26 - ch * 6, twist, sway * -1.4f + hit * 5); Set(chest, c, cq); var neck = c + cq * new Vector3(0, .425f + breath * .003f, .012f);
            var see = (gaze.HasValue ? Local(gaze.Value) : Local(eye)) - (neck + Vector3.up * .18f); float wy = Mathf.Clamp(Mathf.Atan2(see.x, see.z) * Mathf.Rad2Deg, -68, 68), wp = Mathf.Clamp(-Mathf.Atan2(see.y, new Vector2(see.x, see.z).magnitude) * Mathf.Rad2Deg, -28, 38); headYaw = Mathf.Lerp(headYaw, wy + Mathf.Sin(now * .37f) * 3, k(6)); headPitch = Mathf.Lerp(headPitch, Mathf.Lerp(wp, 34, kn) - hit * 16 - ch * 8, k(6));
            var nq = Quaternion.Euler(headPitch, headYaw, sway * 2); Set(head, neck, nq);
            headPose = new Pose(root.TransformPoint(neck + nq * new Vector3(0, .2f, .06f)), root.rotation);
            // the arm with the disk: the device finds the elbow in the same way as with people, so both fit together
            var wp0 = Vector3.Lerp(new Vector3(-.31f, 1.0f, .24f), new Vector3(-.17f, 1.13f, .37f), e); wp0 = Vector3.Lerp(wp0, new Vector3(-.3f, .8f, .3f), kn) + cq * new Vector3(0, 0, 0) + new Vector3(sway * .01f, breath * .006f - hit * .05f, -hit * .1f); var fwd = Vector3.Slerp(new Vector3(.25f, -.25f, .94f), new Vector3(.86f, .06f, .5f), e).normalized; var top = Vector3.ProjectOnPlane(Vector3.Slerp(new Vector3(-.5f, .85f, .1f), new Vector3(0, .84f, -.54f), e), fwd).normalized;
            wrist = new Pose(root.TransformPoint(wp0), root.rotation * Quaternion.LookRotation(fwd, top)); var dir = root.InverseTransformDirection(Forearm.Direction(headPose, wrist, false, Size)).normalized; var el = wp0 - dir * Fore; var sh = c + cq * new Vector3(-.205f, .355f, 0); Set(upper[0], sh, Down(el - sh, Vector3.forward)); upper[0].localScale = new Vector3(1, Mathf.Clamp((el - sh).magnitude / Upper, .8f, 1.25f), 1);
            var handFront = Vector3.Cross(top, fwd); Set(fore[0], el, Quaternion.LookRotation(Vector3.ProjectOnPlane(handFront, dir), -dir)); Set(hand[0], wp0, Quaternion.LookRotation(handFront, -fwd));
            // the free arm
            if (!busy) freeGoal = view ? Ready : Hang; var goal = Vector3.Lerp(freeGoal, new Vector3(.3f, 1.98f, .1f), ch); goal = Vector3.Lerp(goal, new Vector3(.2f, .52f, .34f), kn) + new Vector3(sway * .012f, breath * .008f, 0) + new Vector3(.12f, .06f, -.08f) * hit; goal = Vector3.Lerp(goal, new Vector3(.55f + Mathf.Cos(now * 13) * .12f, 1.5f + Mathf.Sin(now * 13) * .22f, .12f), panic); free = Vector3.SmoothDamp(free, goal, ref freeSpeed, busy ? .085f : .2f, 99, dt);
            var rs = c + cq * new Vector3(.205f, .355f, 0); var w1 = free; var elbow = Bend(rs, ref w1, Upper, Fore, new Vector3(.75f, -.5f, -.55f)); Set(upper[1], rs, Down(elbow - rs, Vector3.forward)); var fd = (w1 - elbow).normalized; var outward = Vector3.ProjectOnPlane(point > 0 || busy ? new Vector3(.2f, 1, 0) : new Vector3(1, .1f, 0), fd).normalized; if (outward == Vector3.zero) outward = Vector3.ProjectOnPlane(Vector3.right, fd).normalized;
            var rf = Vector3.Cross(outward, -fd); Set(fore[1], elbow, Quaternion.LookRotation(rf, -fd)); Set(hand[1], w1, Quaternion.LookRotation(rf, -fd)); bool finger = point > 0; if (pointHand.t.gameObject.activeSelf != finger) { pointHand.t.gameObject.SetActive(finger); flatHand.t.gameObject.SetActive(!finger); }
            if (card != null && card.root) { card.root.position = root.TransformPoint(w1 + fd * .11f); card.root.rotation = root.rotation * Quaternion.LookRotation(-rf, outward); }
            // the coat follows with a little delay
            float turn = (twist - lastTwist) / Mathf.Max(.001f, dt); lastTwist = twist; swingSpeed += (-turn * .5f - swing * 34 - swingSpeed * 4.5f) * dt; swing += swingSpeed * dt; for (int i = 0; i < 2; i++) { float s = i == 0 ? -1 : 1; Set(coat[i], h + hq * new Vector3(0, .02f, 0), hq * Quaternion.Euler(3 + e * 5 + Mathf.Sin(now * 1.3f + i) * 1.6f + hit * 18 + kn * 30, Mathf.Clamp(swing * .5f, -25, 25), s * (2 + e * 5 + Mathf.Sin(now * 1.1f + i * 2) * 1.3f))); }
        }

        /// <summary>Falls apart into light; the parts go when nothing is left to see.</summary>
        public void Dispose()
        {
            if (leaving || !root) return; leaving = true; view = null; act++; Drop(); Sfx.Play("poof", root.position); Fx.Burst(root.position + Vector3.up, glow * 1.4f, 50, .6f, .03f, .5f, .8f); if (Runner.I) Runner.I.StartCoroutine(Away_()); else Clear();
        }
        IEnumerator Away_() { for (float t = gone; t < 1 && root; t += Clock.Delta * 1.4f) { foreach (var p in parts) p.Dissolve = t; yield return null; } Clear(); }
        void Clear() { foreach (var p in parts) p.Kill(); foreach (var m in meshes) Object.Destroy(m); parts.Clear(); meshes.Clear(); if (root) Object.Destroy(root.gameObject); }
    }
}
