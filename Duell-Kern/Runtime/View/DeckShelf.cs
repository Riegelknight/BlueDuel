using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Changing the deck without a menu: touch the deck in the duel disk, the room gets dark and the saved decks float around
    /// you as boxes. Swipe through them, tap one, and its cards fly into the disk.
    /// Swipe and tap work by touching the boxes, from a distance with a pinch or the trigger, or with thumbstick and A.
    /// </summary>
    public class DeckShelf
    {
        const float Radius = .5f, Step = 17f, Near = .455f, Far = .66f, Dark = .78f, MaxSpeed = 6f;
        readonly Rig rig; readonly ArmDevice arm; readonly Action<int> chosen, edit; readonly List<DeckBox> boxes = new List<DeckBox>(); readonly List<Deck> decks = new List<Deck>(); List<int> slots = new List<int>(); Transform root; PokeButton editKey;
        float scroll, speed, dim, wantDim, open; bool taking; int last;
        // the hand that is swiping
        bool grip, pinched; float gripAngle, gripScroll, travel, gripTime; int under;
        public bool Open => root && !taking; public bool Busy => root;

        public DeckShelf(Rig rig, ArmDevice arm, Action<int> chosen, Action<int> edit) { this.rig = rig; this.arm = arm; this.chosen = chosen; this.edit = edit; }
        public void Toggle() { if (taking) return; if (root) Hide(); else Show(); }

        void Show()
        {
            var eye = rig.Cam.transform; root = new GameObject("Decks").transform; var f = Vector3.ProjectOnPlane(eye.forward, Vector3.up); root.SetPositionAndRotation(eye.position + Vector3.down * .16f, Quaternion.LookRotation(f.sqrMagnitude < .001f ? Vector3.forward : f)); decks.Clear();
            _ = Deck.Worn; slots = Deck.Shown(); foreach (int i in slots) { var d = Deck.Load(i); decks.Add(d); var b = new DeckBox(root); b.Set(d, i); b.Dissolve = 1; boxes.Add(b); }
            scroll = last = Mathf.Max(0, slots.IndexOf(Settings.Now.Slot)); speed = 0; open = 0; wantDim = Dark; grip = false; editKey = new PokeButton(root, Vector3.zero, new Vector2(.085f, .026f), Txt.Of("shelf.edit"), Look.Slate, () => { int s = slots[Mathf.Clamp(Mathf.RoundToInt(scroll), 0, slots.Count - 1)]; Hide(); edit(s); }, .011f); Sfx.Play("activate", eye.position + eye.forward * .5f);
        }
        /// <summary>While cards are flying the shelf ends by itself; only the start of a duel (now) cuts it short.</summary>
        public void Hide(bool now = false) { if (!root || taking && !now) return; Clear(); wantDim = 0; }
        void Clear() { foreach (var b in boxes) b.Dispose(); boxes.Clear(); if (root) { root.gameObject.SetActive(false); UnityEngine.Object.Destroy(root.gameObject); } root = null; taking = false; }

        static Vector3 On(float angle, float r) => new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * r, 0, Mathf.Cos(angle * Mathf.Deg2Rad) * r);
        public void Tick()
        {
            float dt = Clock.Delta; if (dim != wantDim) { dim = Mathf.MoveTowards(dim, wantDim, dt * 1.6f); rig.Dim(dim); } if (!root || taking) return;
            open = Mathf.MoveTowards(open, 1, dt * 1.7f); Hand(dt); if (!root || taking) return; int focus = Mathf.Clamp(Mathf.RoundToInt(scroll), 0, boxes.Count - 1); if (focus != last) { last = focus; Sfx.Play("tap", root.TransformPoint(On(0, Radius))); }
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i]; float a = (i - scroll) * Step, near = Mathf.Clamp01(1 - Mathf.Abs(i - scroll)), come = Fx.Ease(Mathf.Clamp01(open * 1.8f - Mathf.Abs(i - scroll) * .2f)), side = Mathf.Clamp01((Mathf.Abs(a) - 42) / 14);
                bool inDisk = slots[i] == Settings.Now.Slot && !decks[i].Empty; b.root.localPosition = On(a, Radius - near * .035f) + Vector3.up * (Mathf.Sin(Time.time * 1.3f + i) * .004f - (1 - come) * .12f); b.root.localRotation = Quaternion.Euler(0, a + (i - scroll) * 6 + Mathf.Sin(Time.time * .8f + i) * 5 * near, 0); b.root.localScale = Vector3.one * (1 + near * .3f) * Mathf.Lerp(.6f, 1, come);
                b.Dissolve = Mathf.Max(b.Base, 1 - come, side); b.Words(come * (1 - side) * Mathf.Lerp(.35f, 1, near)); b.Glow(inDisk ? Look.Mint : Color.white, (inDisk ? .35f : 0) + near * .12f);
            }
            editKey.root.localPosition = On(0, Radius - .04f) + Vector3.down * .125f; editKey.root.gameObject.SetActive(open > .9f && !grip && Mathf.Abs(speed) < .3f);
        }

        void Hand(float dt)
        {
            if (rig.Stick(0) != 0 && !grip) { speed = 0; scroll = Mathf.Clamp(Mathf.Round(scroll) + rig.Stick(0), 0, boxes.Count - 1); } var ray = PileView.Reach(rig, root, Radius);
            var p = root.InverseTransformPoint(rig.RightTip); float r = new Vector2(p.x, p.z).magnitude, a = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg; bool onArm = arm.ZoneAt(rig.RightTip, out _, .035f) != Zone.None; bool touch = rig.Pokes && rig.RightTracked && !onArm && r > Near && r < Far && Mathf.Abs(p.y) < .1f && Mathf.Abs(a) < 60, far = rig.RightTracked && rig.RightPinch && !onArm; if (ray.HasValue && !(grip ? !pinched : touch)) { p = ray.Value; a = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg; if (!grip && Mathf.Abs(p.y) > .25f) far = false; }
            if (!grip)
            {
                if (touch || far && rig.RightPinchDown) { grip = true; pinched = !touch; gripAngle = a; gripScroll = scroll; travel = 0; gripTime = Clock.Now; under = Under(a); speed = 0; return; }
                // rolls on after a swipe and settles on a box
                scroll += speed * dt; speed *= Mathf.Exp(-dt * 4); float goal = Mathf.Clamp(Mathf.Round(scroll), 0, boxes.Count - 1); if (Mathf.Abs(speed) < 1.2f || scroll < 0 || scroll > boxes.Count - 1) { speed = Mathf.MoveTowards(speed, 0, dt * 12); scroll = Mathf.Lerp(scroll, goal, 1 - Mathf.Exp(-dt * 11)); } return;
            }
            bool still = pinched ? far : touch;
            if (still) { float move = a - gripAngle, was = scroll; travel = Mathf.Max(travel, Mathf.Abs(move)); if (travel > 3.5f) { scroll = Mathf.Clamp(gripScroll - move / Step * (pinched && !ray.HasValue ? 1.6f : 1), -.4f, boxes.Count - .6f); speed = Mathf.Lerp(speed, (scroll - was) / Mathf.Max(dt, .001f), .35f); } return; }
            grip = false; speed = Mathf.Clamp(speed, -MaxSpeed, MaxSpeed); if (travel > 3.5f || Clock.Now - gripTime > 1f) return; speed = 0; int i = pinched && under < 0 ? Mathf.RoundToInt(scroll) : under; if (i < 0 || i >= boxes.Count) return;
            Pick(i);
        }
        void Pick(int i)
        {
            if (decks[i].Empty) { int s = slots[i]; Hide(); edit(s); return; }
            Runner.I.StartCoroutine(Take(i));
        }
        /// <summary>The box in the middle, by button.</summary>
        public void Pick() { if (Open && open > .5f) Pick(Mathf.Clamp(Mathf.RoundToInt(scroll), 0, boxes.Count - 1)); }
        int Under(float angle) { int i = Mathf.RoundToInt(scroll + angle / Step); return Mathf.Abs((i - scroll) * Step - angle) < 6.5f && i >= 0 && i < boxes.Count ? i : -1; }

        /// <summary>The box comes forward, opens, and the deck goes into the disk, back side out.</summary>
        IEnumerator Take(int at0)
        {
            taking = true; chosen(slots[at0]); var b = boxes[at0]; var d = decks[at0]; editKey.root.gameObject.SetActive(false); Sfx.Play("summon", b.root.position); var from = b.root.localPosition; var rot = b.root.localRotation; float size = b.root.localScale.x; b.Words(0); foreach (var x in boxes) if (x != b) x.Words(0);
            yield return Fx.Over(.5f, t => { if (!b.root) return; t = Fx.Ease(t); foreach (var x in boxes) if (x != b) x.Dissolve = Mathf.Max(x.Dissolve, t); b.root.localPosition = Vector3.Lerp(from, On(0, .42f) + Vector3.up * .035f, t); b.root.localRotation = Quaternion.Slerp(rot, Quaternion.Euler(-14, 0, 0), t); b.root.localScale = Vector3.one * Mathf.Lerp(size, 1.15f, t); b.Glow(Look.Mint, t * .3f); });
            // a deck that is not legal is chosen, but its place in the disk stays empty until a duel against the AI begins: the box only fades
            if (!d.Playable) { if (!b.root) yield break; Sfx.Play("place", b.root.position); Fx.Note(Txt.Of("shelf.not"), Look.Gold); wantDim = 0; yield return Fx.Over(.5f, t => { if (b.root) b.Dissolve = Mathf.Max(b.Dissolve, t); }); if (b.root) Clear(); yield break; }
            if (!b.root) yield break; yield return Fx.Over(.3f, t => { if (b.root) b.Open(Fx.Ease(t)); }); if (!b.root) yield break; Fx.Burst(b.Mouth, Look.Mint * 1.5f, 26, .35f, .012f, .02f, .7f); arm.ShowDeck(null, 0); b.Open(1);
            // the deck rises out of the box and goes into the disk as one stack
            float high = .001f + d.main.Count * .0003f; var stack = new GameObject("Stapel").transform; var side = Look.Prim(PrimitiveType.Cube, stack, new Vector3(0, 0, high / 2), new Vector3(.98f, CardObj.Ratio * .98f, 1), Look.Hex("#D8D2C4")).transform; var top = new CardObj(stack, 1, 0); b.Fill(0); wantDim = 0; Vector3 a0 = b.root.position, a1 = b.root.position + b.root.up * .12f * b.root.lossyScale.y; var q0 = b.root.rotation; float w0 = .06f * b.root.lossyScale.x; Sfx.Play("draw", a0);
            void Size(float w) { stack.localScale = Vector3.one * w; side.localScale = new Vector3(.98f, CardObj.Ratio * .98f, high / w); side.localPosition = new Vector3(0, 0, high / w / 2 + .004f); }
            yield return Fx.Over(.28f, t => { stack.SetPositionAndRotation(Vector3.Lerp(a0, a1, Fx.Ease(t)), q0); Size(w0); });
            yield return Fx.Over(.55f, t => { float s = Fx.Ease(t), q = 1 - s; var to = arm.Point(Zone.Deck) + arm.Out * (.004f + high); stack.SetPositionAndRotation(q * q * a1 + 2 * q * s * (to + arm.Out * .12f) + s * s * to, Quaternion.Slerp(q0, arm.Rot(Zone.Deck), s)); Size(Mathf.Lerp(w0, .046f, s)); if (b.root) b.Dissolve = Mathf.Max(b.Dissolve, t); });
            top.Dispose(); UnityEngine.Object.Destroy(stack.gameObject); if (!b.root) yield break; arm.ShowDeck(d, d.Seen);
            var at = arm.Point(Zone.Deck); Sfx.Play("place", at); Fx.Ring(at + arm.Out * .012f, .13f, Look.Mint * 1.5f, .5f, arm.Out); Fx.Say(at + Vector3.up * .06f, d.name, Look.Gold, .018f, 1.6f, .03f); Clear();      // no shuffling here: that belongs to the start of a duel and to effects
        }
        public float Darkness => dim; public Vector3 Middle => root ? root.position : Vector3.zero; public Vector3 Forward => root ? root.forward : Vector3.forward;
    }
}
