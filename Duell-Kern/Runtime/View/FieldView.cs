using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>One card on the big field between the players, with its monster if there is a model.</summary>
    public class FieldCard : MonoBehaviour
    {
        enum Look3 { None, Down, Up, Model }
        public Rec rec; public CardObj card; public Monster monster; public bool dying, spent, used, through;
        FieldView field; Look3 now; bool busy, modelHeld; int modelId; TextMeshPro label; Transform ring, plate; Material ringMat, plateMat, labelMat; bool striking; Vector3 push, pos;
        /// <summary>shake: trembles by this much (metres). rise: the next appearance comes out of the ground.</summary>
        public float shake; public bool rise; /// <summary>Comes through an effect that has its own look: the card turns quickly.</summary>
        public bool brisk;
        /// <summary>The other player has activated it: it stands up and faces the one who looks, so that everybody sees what comes.</summary>
        public bool shows;
        /// <summary>The middle of its place on the field, on the ground. Whoever means this card points there, and every line to it ends there, however large the monster is and whatever it is just doing.</summary>
        public Vector3 Ground => field.Half(rec.ctrl).TransformPoint(field.Spot(rec.ctrl, rec.loc, rec.seq));
        /// <summary>How far a spot on the ground is from the middle of its place: up to 1 it lies within.</summary>
        public float Within(Vector3 spot) { var d = field.Half(rec.ctrl).InverseTransformPoint(spot) - field.Spot(rec.ctrl, rec.loc, rec.seq); return Mathf.Max(Mathf.Abs(d.x) / (.24f * S), Mathf.Abs(d.z) / (.25f * S)); }
        /// <summary>The other player rides so much higher that their ground is hardly to be seen from here: then the figure itself is pointed at. Up to 1 the ray meets it.</summary>
        public float Beside(Ray r)
        {
            var g = Ground; float flat = r.direction.x * r.direction.x + r.direction.z * r.direction.z; if (flat < 1e-4f) return 99; float t = ((g.x - r.origin.x) * r.direction.x + (g.z - r.origin.z) * r.direction.z) / flat; if (t <= 0) return 99;
            var p = r.GetPoint(t); float high = Mathf.Max(.3f * S, monster && Figure ? monster.Height : 0), off = p.y < g.y ? g.y - p.y : Mathf.Max(0, p.y - g.y - high); return Mathf.Max(new Vector2(p.x - g.x, p.z - g.z).magnitude, off) / (.3f * S);
        }
        /// <summary>Activated by the other player it stands up for a while: then it is pointed at itself, not only its place on the ground. How far away the ray meets it, null = not at all.</summary>
        public float? Meets(Ray r)
        {
            if (!shows || dying || now != Look3.Up || !rec.faceUp) return null; var t = card.root; var o = t.InverseTransformPoint(r.origin); var d = t.InverseTransformVector(r.direction); if (Mathf.Abs(d.z) < 1e-5f) return null;
            float k = -o.z / d.z; var p = o + d * k; return k > 0 && Mathf.Abs(p.x) < .56f && Mathf.Abs(p.y) < CardObj.Ratio * .5f + .06f ? k : (float?)null;
        }
        public float Span => (monster && now == Look3.Model ? .62f : .4f) * S;
        float S => field.unit; /// <summary>A figure stands there, not a card.</summary>
        public bool Figure => monster && now == Look3.Model;
        public bool IsMonster => rec.loc == Loc.Mon;
        public CardDef Def => Library.Get(rec.id);

        public void Setup(FieldView f, Rec r)
        {
            field = f; rec = r; card = new CardObj(transform, .30f * S, r.id) { Dissolve = 1 };
            ringMat = Fx.Mat(1, Color.clear); ring = Fx.Quad("Kreis", transform, ringMat).transform; ring.localRotation = Quaternion.Euler(90, 0, 0); ring.localPosition = new Vector3(0, .012f, 0); ring.localScale = Vector3.one * .4f * S;
            plateMat = Fx.Mat(6, new Color(0, 0, 0, .75f)); plateMat.renderQueue = 2985; plate = Fx.Quad("Werte", transform, plateMat).transform; label = Look.Text(transform, Vector3.zero, new Vector2(.4f * S, .095f * S), .0725f * S, "", Look.Paper); label.fontSizeMin = label.fontSizeMax * .3f; Look.Wrap(label, false); label.fontStyle = FontStyles.Bold; labelMat = new Material(Shader.Find("Duell/Schrift")); labelMat.SetTexture("_MainTex", label.font.atlasTexture); label.fontSharedMaterial = labelMat; label.UpdateMeshPadding();
            Place(true);
        }
        public void Place(bool snap)
        {
            var half = field.Half(rec.ctrl); if (transform.parent != half) transform.SetParent(half, !snap);
            var p = field.Spot(rec.ctrl, rec.loc, rec.seq); var q = Quaternion.Euler(0, rec.ctrl == 0 ? 0 : 180, 0); lastSpot = p;
            if (snap) { transform.localPosition = p; transform.localRotation = q; } else if (isActiveAndEnabled) StartCoroutine(Slide(q));
        }
        IEnumerator Slide(Quaternion q) { sliding++; var a = transform.localPosition; var b = transform.localRotation; yield return Fx.Over(.6f, t => { t = Fx.Ease(t); transform.localPosition = Vector3.Lerp(a, field.Spot(rec.ctrl, rec.loc, rec.seq), t); transform.localRotation = Quaternion.Slerp(b, q, t); }); sliding--; }
        /// <summary>Face-down cards are mixed: all of them go to one and the same spot and from there back to the places, those that stay as well. So nobody can follow with the eyes which one is which.</summary>
        public IEnumerator Gather(Vector3 mid) { sliding++; var a = transform.localPosition; yield return Fx.Over(.4f, t => transform.localPosition = Vector3.Lerp(a, mid, Fx.Ease(t))); transform.localPosition = mid; yield return null; sliding--; }
        float peek; int sliding; Vector3 lastSpot; float lastHigh;
        /// <summary>5D's (Herd): the place itself goes about, and the card with it. Effects that carry the card somewhere keep doing so: only the way of the place is added, and what is missing is made up for when it is quiet.</summary>
        void Follow(Herd h)
        {
            if (dying || h == null) return; var p = field.Spot(rec.ctrl, rec.loc, rec.seq); float high = Mathf.MoveTowards(lastHigh, Figure && IsMonster ? h.High(Mathf.Min(rec.seq, 4)) : 0, Clock.Delta * Mathf.Max(h.Climb(Mathf.Min(rec.seq, 4)), lastHigh > .4f ? 3 : 0)); var step = p - lastSpot + Vector3.up * (high - lastHigh); lastSpot = p; lastHigh = high; if (sliding > 0) return;
            var at = transform.localPosition + step; if (field.Calm > 0 && h.Lively) { float k = 1 - Mathf.Exp(-Clock.Delta * 5); at = Vector3.Lerp(at, p + Vector3.up * high, k); var turn = Quaternion.Euler(0, rec.ctrl == 0 ? 0 : 180, 0) * h.Turn(IsMonster, Mathf.Min(rec.seq, 4), Figure); transform.localRotation = Quaternion.Slerp(transform.localRotation, turn, k); } transform.localPosition = at;
        }

        bool pressed; Quaternion Shut_ => transform.rotation * Quaternion.LookRotation(Vector3.up, IsMonster ? Vector3.right : Vector3.forward);
        /// <summary>An effect has already laid it face-down with its own picture, a moment before the rules say so. Nothing moves any more when they do.</summary>
        public bool Pressed => pressed;
        public void Press()
        {
            if (dying) return; pressed = true; if (monster) { Destroy(monster.gameObject); monster = null; Free(); } now = Look3.Down; Low = false; push = Vector3.zero; Flat();
        }
        /// <summary>It came to nothing: it lies open again as the rules have it.</summary>
        public void Unpress() { if (!pressed) return; pressed = false; if (!dying && !Settled) StartCoroutine(Settle()); }
        void Flat() { card.Dissolve = 0; card.Glow(Edge, 0); card.root.localPosition = pos = new Vector3(0, .015f + field.Lift(this), 0); card.root.rotation = Shut_; }
        Look3 Want => !rec.faceUp || pressed ? Look3.Down : IsMonster && rec.id != 0 && Library.Body(rec.id) is int look && (Library.ModelIds.Contains(look) || Library.HoloIds.Contains(look)) && !field.Jails(rec) && !field.Towers(rec) ? Look3.Model : Look3.Up;
        Color Edge { get { var d = Def; return d == null ? Look.Mint : d.IsMonster ? CardFace.AttrColor(d.attr) * 1.5f : CardFace.FrameColor(d) * 1.4f; } }
        /// <summary>Lies open on the ground, like a card on a table. A monster without a model or hologram stays like that: a card on its edge looks odd.</summary>
        public bool Low { get; private set; }
        bool Lies => Low && (now == Look3.Up || now == Look3.Model && !monster) && !shows;
        /// <summary>Already lying there from the moment the hand laid it on the disk.</summary>
        bool there; /// <summary>Called in the moment in which the monster begins to come out of its card.</summary>
        public System.Action comes;
        public void Lie()
        {
            there = IsMonster && rec.faceUp; Low = rec.faceUp; now = rec.faceUp ? Look3.Up : Look3.Down; card.Set(rec.id); card.EdgeColor(Edge); card.Dissolve = 0; pos = new Vector3(0, .015f, 0); card.root.localPosition = pos; card.root.rotation = rec.faceUp ? Open : transform.rotation * Quaternion.LookRotation(Vector3.up, IsMonster ? Vector3.right : Vector3.forward);
        }
        public Vector3 Aim => monster && now == Look3.Model ? monster.Chest : card.root.position;
        public float Radius => (monster && now == Look3.Model ? Mathf.Max(.16f * S, monster.Height * .4f) : .2f * S);

        /// <summary>New data for the same card; the picture follows in Settle.</summary>
        public void Set(Rec r)
        {
            bool moved = r.ctrl != rec.ctrl || r.seq != rec.seq || r.loc != rec.loc; rec = r; if (!r.faceUp) pressed = false; if (r.id != 0) card.Set(r.id); else if (now == Look3.Down || now == Look3.None) card.Set(0);
            if (moved) Place(false);
        }
        /// <summary>The turn in which it came with a big entrance of its own: its first effect then needs no circle on the ground as well.</summary>
        public int entered = -1;
        public bool Settled => !this || dying || now == Want && !busy && !there;
        /// <summary>Waits until the visible state is in line with the data. The work itself always runs on the card, so that it finishes even when the caller (an effect stage) goes away.</summary>
        public IEnumerator Settle() { while (!Settled) { if (!busy) StartCoroutine(Bringing()); yield return null; } }
        IEnumerator Bringing() { busy = true; var want = Want; yield return DuelView.Safe(Bring(want)); if (!dying && now != want) now = want; busy = false; }
        /// <summary>Lay down, stand up, let the monster come out.</summary>
        IEnumerator Bring(Look3 want)
        {
            card.EdgeColor(Edge); card.Set(rec.id); bool was = there; there = false;
            if (want == Look3.Down)
            {
                if (now == Look3.Model && monster) { var m = monster; monster = null; float gone = m.Dissolve; now = Look3.Down; Low = false; Flat(); card.Dissolve = 1;      // it comes into sight where it will lie, not upright in the air
                    yield return Fx.Over(gone > .9f ? .3f : .5f, t => { if (m) m.Dissolve = Mathf.Max(gone, t); card.Dissolve = 1 - t; }); if (m) Destroy(m.gameObject); Free(); }
                bool fresh = now == Look3.None; now = Look3.Down; Low = false; card.Dissolve = 0; Sfx.Play("place", transform.position);
                yield return Fx.Over(.3f, t => push = fresh ? Vector3.up * (1 - t * t) * .45f * S : Vector3.up * Mathf.Sin(t * Mathf.PI) * .1f * S); push = Vector3.zero;
            }
            else
            {
                if (want == Look3.Up && monster) { var m = monster; monster = null; now = Look3.None; yield return Fx.Over(.5f, t => { if (m) m.Dissolve = Mathf.Max(m.Dissolve, t); }); if (m) Destroy(m.gameObject); Free(); }      // the second Lava Golem takes over the cage: back into its card
                IEnumerator load = want == Look3.Model && !monster ? Load() : null; Coroutine c = load != null ? StartCoroutine(load) : null;
                if (now == Look3.Down) yield return TurnOver(); else if (!was) yield return LayDown(); if (c != null) yield return c;
                if (monster)
                {
                    // the card lies there for a moment, then it dissolves and the monster comes out of it
                    yield return new WaitForSeconds(brisk ? .05f : .6f); Sfx.Play("summon", transform.position); comes?.Invoke(); comes = null; var m = monster; m.Defend(rec.defPos); m.StartCoroutine(rise ? m.Rise(Edge, brisk ? 1.8f : 1.3f) : m.Appear(Edge));
                    yield return Fx.Over(brisk ? .45f : .9f, t => { card.Dissolve = t; card.Glow(Edge, t * .5f); }); yield return new WaitForSeconds(brisk ? rise ? .5f : .1f : rise ? .6f : .4f); rise = false; card.Glow(Edge, 0); now = Look3.Model;
                }
                else now = want;      // neither model nor hologram: the card stays where it lies
            }
        }
        Quaternion Open => transform.rotation * Quaternion.LookRotation(Vector3.down, rec.defPos && IsMonster ? Vector3.right : Vector3.forward);
        /// <summary>A card from the hand is put down open.</summary>
        IEnumerator LayDown()
        {
            Low = true; now = Look3.Up; striking = true; var r = card.root; Sfx.Play("draw", transform.position);
            yield return Fx.Over(brisk ? .22f : .34f, t => { card.Dissolve = Mathf.Max(0, 1 - t * 2.5f); r.rotation = Open * Quaternion.Euler(-24 * (1 - t), 0, 0); r.localPosition = new Vector3(0, .015f + (1 - t * t) * .4f * S, 0); }); Landed();
        }
        void Landed()
        {
            card.Dissolve = 0; card.root.rotation = Open; card.root.localPosition = pos = new Vector3(0, .015f, 0); push = Vector3.zero; card.Glow(Edge, 0); striking = false;
            Sfx.Play("place", transform.position); if (!IsMonster) Sfx.Play("activate", transform.position); if (!IsMonster) Fx.Ring(transform.position + Vector3.up * .02f, .6f * S, Edge);
        }
        /// <summary>Like a hand would do it: one edge lifts off the ground, the card goes over along its long side and lies there again, now open.</summary>
        IEnumerator TurnOver()
        {
            Low = true; now = Look3.Up; striking = true; var r = card.root; var from = r.localPosition; float w = .30f * S; Vector3 a = transform.rotation * (IsMonster ? Vector3.right : Vector3.forward), b = Open * Vector3.up; Sfx.Play("draw", transform.position);
            yield return Fx.Over(.5f, t => { float e = Fx.Ease(t); var along = Vector3.Slerp(a, b, e); r.rotation = Quaternion.AngleAxis(180 * (1 - e), along) * Quaternion.LookRotation(Vector3.down, along); r.localPosition = Vector3.Lerp(from, new Vector3(0, .015f, 0), e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * w * .52f; card.Glow(Edge, Mathf.Sin(t * Mathf.PI) * .5f); }); Landed();
        }
        IEnumerator Load()
        {
            int id = Library.Body(rec.id); GameObject p = null; AnimationClip[] a = null; yield return Library.LoadModel(id, (x, y) => { p = x; a = y; });
            if (!p) { if (dying) yield break; Texture art = null, mask = null; yield return Hologram.Load(id, (x, y) => { art = x; mask = y; }); if (art && dying) { Destroy(art); Destroy(mask); } else if (art) monster = Monster.Project(art, mask, transform, id, S, CardFace.AttrColor(Def?.attr)); yield break; }
            modelHeld = true; modelId = id; if (dying) { Free(); yield break; }
            monster = Monster.Create(p, a, transform, Library.Meters(rec.id > 0 ? rec.id : Library.Sized(rec.id, id)), S, id);
        }
        void Free() { if (modelHeld) Library.Release(modelId); modelHeld = false; }

        void Update()
        {
            if (field == null) return; { bool looks = field.hover == this && !rec.faceUp && rec.id != 0 && now == Look3.Down && !dying; peek = Mathf.MoveTowards(peek, looks ? 1 : 0, Time.deltaTime * 5); if (rec.faceUp || rec.id == 0) peek = 0; card.Peek(peek, rec.id); }
            Follow(field.HerdOf(rec.ctrl)); float k = 1 - Mathf.Exp(-Time.deltaTime * 9); var eye = Fx.Eye ? Fx.Eye.position : transform.position - transform.forward;
            var to = transform.position - eye; to.y = 0; var face = Quaternion.LookRotation(to.sqrMagnitude < .001f ? transform.forward : to) * Quaternion.Euler(8, 0, 0);
            Vector3 p; Quaternion q;
            if (now == Look3.Down || now == Look3.None && !rec.faceUp) { p = new Vector3(0, .015f + field.Lift(this), 0); q = transform.rotation * Quaternion.LookRotation(Vector3.up, IsMonster ? Vector3.right : Vector3.forward); }      // back up
            else if (Lies) { p = new Vector3(0, .015f, 0); q = transform.rotation * Quaternion.LookRotation(Vector3.down, rec.defPos ? Vector3.right : Vector3.forward); }      // the hologram stands on its own card
            else { float w = .30f * S, h = w * CardObj.Ratio; p = new Vector3(0, .06f * S + (rec.defPos ? w : h) / 2 + Mathf.Sin(Time.time * 1.4f + rec.uid) * .008f * S, 0); q = face * Quaternion.Euler(0, 0, rec.defPos ? 90 : 0); }
            pos = pos == Vector3.zero ? p : Vector3.Lerp(pos, p, k); if (!striking)
            {
                card.root.localPosition = pos + push; card.root.rotation = Quaternion.Slerp(card.root.rotation, q, k);
                if (shake > 0) { float f = Time.time * 34 + rec.uid * 1.7f; card.root.localPosition += new Vector3(Mathf.Sin(f), Mathf.Abs(Mathf.Sin(f * .7f)) * 1.4f, Mathf.Cos(f * 1.3f)) * shake; card.root.rotation = card.root.rotation * Quaternion.Euler(Mathf.Sin(f * .9f) * shake * 160, 0, Mathf.Cos(f) * shake * 200); }
            }
            if (monster && !dying) monster.transform.localPosition = shake > 0 ? new Vector3(Mathf.Sin(Time.time * 47), 0, Mathf.Cos(Time.time * 39)) * shake * .6f : shaken ? Vector3.zero : monster.transform.localPosition; shaken = shake > 0;
            if (monster && !dying) monster.Defend(rec.defPos); if (field.Split && monster && !dying) { monster.Haste = field.Haste(rec.ctrl); monster.Gait = rec.defPos ? 0 : field.HerdOf(rec.ctrl).Loose * .9f; } if (field.Split && monster && !dying && now == Look3.Model)
            {
                if (rec.ctrl == field.Me) monster.Veiled = field.HerdOf(rec.ctrl).Before(rec.seq, monster.Height, field.Aside);      // only while it is in the way: the road ahead stays in sight
                else { var d = Fx.Eye ? Fx.Eye.position - monster.transform.position : Vector3.one * 99; d.y = 0; monster.Veiled = d.magnitude < .9f + Mathf.Min(1.2f, monster.Height * .35f); }      // one of the other player: when somebody rides into it
            }
            bool show = rec.faceUp && !pressed && now != Look3.None && !dying && (IsMonster || rec.counters > 0); label.gameObject.SetActive(show); plate.gameObject.SetActive(show);
            if (show)
            {
                var state = (rec.id, rec.atk, rec.def, rec.defPos, rec.counters, IsMonster); if (state != written) { written = state; string s = !IsMonster ? "" : (rec.defPos ? rec.def : rec.atk).ToString(); var d = Def; if (IsMonster && d != null) { string Tone(int now, int full) => now > Mathf.Max(0, full) ? "#6FE3C1" : now < Mathf.Max(0, full) ? "#FF7A59" : "#F3EFE6"; s = $"<b><color={(rec.defPos ? Tone(rec.def, d.def) : Tone(rec.atk, d.atk))}>{s}</color></b>"; }      // only what counts in this position; the rest stands on the card
                if (rec.counters > 0) s += (s == "" ? "" : "  ") + "<color=#FFC857>+" + rec.counters + "</color>"; label.text = s; }
                // on the ground on the side of the one who looks: behind the own monsters, in front of those of the opponent. Far away it is drawn out like writing on a road, so that it can still be read.
                var near = field.Split && rec.ctrl != field.Me ? Vector3.ProjectOnPlane(eye - transform.position, Vector3.up).normalized : field.root.rotation * (field.Me == 0 ? Vector3.back : Vector3.forward); var at = transform.position + near * .25f * S; at.y = field.Half(rec.ctrl).position.y + .022f; var way = at - eye; float flat = Mathf.Clamp(new Vector2(way.x, way.z).magnitude / Mathf.Max(.4f, -way.y), 1, 1.8f); at += near * (rec.ctrl == field.Me ? .22f - .25f - .05f * (flat - 1) : .037f * (flat - 1)) * S;      // never wider than the column (.48) and never beyond the middle of the arena; the own ones end before the spells and traps, which begin at .285
                // no monster and no effect ever covers it, neither the own ones nor those behind: for the depth it counts as close to the eye, but still farther than the cards in the hand and the disk. Only behind the body of the other player it goes like everything else
                float fore = Mathf.Min(Mathf.Clamp(1.1f * S, .3f, .95f), way.magnitude * .8f); int turn = Veil.Hides(at) ? 2985 : 3050; if (plateMat.renderQueue != turn) { plateMat.renderQueue = turn; labelMat.renderQueue = turn + 1; } plateMat.SetFloat("_Fore", fore); labelMat.SetFloat("_Fore", fore);
                var lie = Quaternion.LookRotation(Vector3.down, -near); var size = new Vector3(1, flat, 1) / Mathf.Max(.01f, transform.localScale.x); label.transform.SetPositionAndRotation(at, lie); label.transform.localScale = size * .01f; plate.SetPositionAndRotation(at + Vector3.down * .006f, lie); plate.localScale = new Vector3(.44f * S, .1f * S * flat, 1) / Mathf.Max(.01f, transform.localScale.x);
            }
            card.Tint(rec.negated && rec.faceUp ? .45f : 1); if (monster) { monster.Grey(rec.negated ? 1 : 0); int full = Def?.atk ?? 0; monster.Grow = full > 0 && rec.faceUp ? Mathf.Clamp(Mathf.Pow(Mathf.Max(1, rec.atk) / (float)full, .12f), .93f, 1.1f) : 1; }      // only a hint: a small one with much ATK never outgrows a large one
        }
        (int, int, int, bool, int, bool) written = (-99, 0, 0, false, 0, false);      // what the label says at the moment
        /// <summary>Outline and ground ring: null = nothing to do here.</summary>
        public void Mark(Color? c) { card.Rim(now == Look3.Model && monster ? null : c); ringMat.SetColor("_BaseColor", c ?? Color.clear); ring.gameObject.SetActive(c.HasValue); }
        Sheet seal; /// <summary>A tribute chosen by the card in the hand, before anything is laid down: a seal writes itself on the ground under it and stays until it is no longer chosen.</summary>
        public bool Sealed => seal != null && seal.Alive;
        public void Seal(bool on)
        {
            if (on == Sealed) return; if (!on) { seal.Kill(); seal = null; return; } var s = seal = new Sheet(Sheet.Circle, Parts.Disc, transform, new Vector3(0, .02f, 0), Vector3.one * .33f * S, SealTone, SealTone, new Vector4(6, .5f, 0, 0), 0).Order(4);
            StartCoroutine(Fx.Over(.35f, t => { if (s.Alive) s.Age = Fx.Ease(t); }));
        }
        public static readonly Color SealTone = new Color(1.6f, .74f, .16f);

        public IEnumerator Pulse(Color c, float time = .7f) { yield return Fx.Over(time, t => { float a = Mathf.Sin(t * Mathf.PI); card.Glow(c, a); if (monster) monster.Glow(c, a * .35f); push = Lies ? Vector3.zero : Vector3.up * a * .05f * S; }); push = Vector3.zero; card.Glow(c, 0); if (monster) monster.Glow(c, 0); }
        public IEnumerator Strike(Vector3 target, System.Action hit) => Strike(() => target, hit);
        /// <summary>target is asked again and again: a player may walk on while the blow is under way.</summary>
        public IEnumerator Strike(System.Func<Vector3> target, System.Action hit)
        {
            if (now == Look3.Model && monster) { yield return monster.Attack(target, Edge, hit); yield break; }
            var a = card.root.position; Sfx.Play("attack", a); striking = true;
            yield return Fx.Over(.3f, t => card.root.position = Vector3.Lerp(a, a + (a - target()).normalized * .15f * S + Vector3.up * .08f * S, Fx.Ease(t))); var b = card.root.position;
            yield return Fx.Over(.16f, t => card.root.position = Vector3.Lerp(b, Vector3.Lerp(a, target(), .8f), t * t)); hit(); var c = card.root.position;
            yield return Fx.Over(.35f, t => card.root.position = Vector3.Lerp(c, a, Fx.Ease(t))); striking = false;
        }
        bool shaken;
        // what effects may do with a card (see Stage)
        /// <summary>0 = whole, 1 = gone.</summary>
        public float Gone { set { if (Lies) card.Dissolve = value; if (monster && now == Look3.Model) monster.Dissolve = value; else card.Dissolve = value; } }
        public void Edges(Color c) { card.EdgeColor(c); if (monster) monster.EdgeColor(c / 1.6f); }
        public void Light(Color c, float a) { card.Glow(c, a * .7f); if (monster) monster.Glow(c, a * .5f); }
        public void Cut(float y) { card.Floor(y); if (monster) monster.Floor(y); }
        /// <summary>Goes in the way an effect wants it.</summary>
        public IEnumerator Leave(System.Func<FieldCard, IEnumerator> way) { if (dying) yield break; dying = striking = true; shake = 0; Mark(null); Seal(false); label.gameObject.SetActive(false); plate.gameObject.SetActive(false); if (monster && now == Look3.Model) card.Dissolve = 1; yield return way(this); spent = true; }
        /// <summary>destroyed: breaks with sparks. Otherwise it just fades away.</summary>
        public IEnumerator Leave(bool destroyed)
        {
            if (dying) yield break; dying = true; Mark(null); Seal(false); var e = destroyed ? new Color(1.6f, .7f, .2f) : Edge; card.EdgeColor(e);
            if (monster && now == Look3.Model) { if (destroyed) { Sfx.Play("destroy", transform.position); yield return monster.Die(e); } else { var m = monster; yield return Fx.Over(.6f, t => m.Dissolve = t); } }
            else { if (destroyed) { Sfx.Play("destroy", transform.position); Fx.Burst(card.root.position, e, 45, .9f * S, .045f * S, .12f * S); } yield return Fx.Over(destroyed ? .7f : .45f, t => { card.Dissolve = t; push = Vector3.up * .1f * t * S; }); }
            spent = true;
        }
        void OnDestroy() { Free(); Seal(false); card?.Dispose(); if (ringMat) Destroy(ringMat); if (plateMat) Destroy(plateMat); if (labelMat) Destroy(labelMat); }
    }

    /// <summary>The arena shows only what fights: monsters, the laid cards behind them and effects such as the field spell. Places, piles and life points are on the disk.</summary>
    public class FieldView
    {
        /// <summary>How large everything on the field is: the places, the cards and the monsters.</summary>
        public readonly Transform root; public readonly float unit;
        /// <summary>The unit as a part of the way between the players. The field (2.16 units long) takes three quarters of it, the rest is the space before the feet of both.</summary>
        public const float Share = .34f;
        public readonly Dictionary<int, FieldCard> cards = new Dictionary<int, FieldCard>();
        readonly int me; public int Me => me; readonly MonoBehaviour host;
        GameObject ground; Material groundMat; int groundId; Texture2D groundArt; Color groundColor; float groundIn;
        public FieldCard hover;

        readonly Ride ride; readonly Transform other;
        public FieldView(MonoBehaviour host, int me, float half, Ride ride = null)
        {
            this.me = me; this.host = host; this.ride = ride; unit = half; root = new GameObject("Arena").transform; if (ride == null) return; other = new GameObject("Arena Gegner").transform; herds = new[] { new Herd(this, 0, unit), new Herd(this, 1, unit) }; Carry();
        }
        /// <summary>5D's (Ride): each player takes an own half along. root is the own one then, and both count their places as on the common field.</summary>
        public bool Split => ride != null; public bool Fast => ride != null && ride.Fast; public float Haste(int p) => ride != null ? ride.Haste(p == me) : 1;
        /// <summary>The motorbike of the one who lost.</summary>
        public void Crash(bool own, int seed = 0) => ride?.Crash(own, seed); public bool Down(bool own) => ride == null || ride.Down(own);
        /// <summary>What the places of this player hang on: the field itself, or their half of it.</summary>
        public Transform Half(int player) => other && player == 1 - me ? other : root;
        public float Aside => ride?.Aside ?? 0; /// <summary>The motorbike this player rides (Ride.Saddle), null = on foot.</summary>
        public Pose? Saddle(int p) => ride?.Saddle(p == me);
        public void Carry() { if (rushAt != Time.frameCount) ride.Apart(herds[me], herds[1 - me], unit); foreach (int p in new[] { 0, 1 }) { var h = ride.Half(p, me, unit); Half(p).SetPositionAndRotation(h.position, h.rotation); if (rushAt == Time.frameCount) continue; if (p != me) herds[p].Told(ride.Theirs); herds[p].Tick(Clock.Delta, Rests ? 0 : ride.Stir(p == me), !Rests && ride.Rushes(p == me), ride.Speed(p == me), Calm, ride.Far(unit), p == me); if (p == me) ride.Mine = herds[p].Code; } rushAt = Time.frameCount; }
        /// <summary>On the move the places go about by themselves (Herd). Calm: 1 = freely, 0 = everything holds still, because something happens that needs its place. Rests: it is over, they line up again.</summary>
        public float Calm = 1; public bool Rests; readonly Herd[] herds; int rushAt = -1; public Herd HerdOf(int player) => herds?[player];
        public Vector3 Spot(int player, Loc loc, int seq) => ride != null ? herds[player].Spot(loc == Loc.Mon, loc == Loc.Mon ? Mathf.Min(seq, 4) : seq) : Spot(player, loc, seq, unit);
        public static Vector3 Spot(int player, Loc loc, int seq, float unit)
        {
            float side = player == 0 ? -1 : 1; if (loc == Loc.Sp && seq == 5) return new Vector3(side * 1.36f * unit, 0, side * .36f * unit);
            return new Vector3(-side * (seq - 2) * .48f * unit, 0, side * (loc == Loc.Mon ? .36f : .86f) * unit);
        }
        public float Lift(FieldCard c) => c == hover ? .02f : 0;
        /// <summary>The eyes of a player, live. Where somebody confirmed their place only decides how large the field is: afterwards they walk around freely, and everything that is meant for them finds them.</summary>
        public System.Func<int, Vector3?> eyes;
        /// <summary>The ground before the field, where the duel was started from.</summary>
        public Vector3 Seat(int p) => Half(p).TransformPoint(new Vector3(0, 0, (p == 0 ? -1 : 1) * (ride != null ? ride.Far(unit) : unit / (2 * Share))));
        /// <summary>The field lies on a table; the floor people stand on is y = 0.</summary>
        public bool Raised => root && root.position.y > .3f; public float Floor => Raised || !root ? 0 : root.position.y; /// <summary>The same under the field of this player: in 5D's one may ride higher than the other.</summary>
        public float Base(int p) => Split ? Half(p).position.y : Floor;
        /// <summary>The ground under the feet of a player, wherever they are now: usually the floor of the field, but who has gone up on a dyke or a bridge (or down from there) stands on that. The field itself stays level where it is.</summary>
        public Vector3 Under(int p) { var h = eyes?.Invoke(p); return h.HasValue ? new Vector3(h.Value.x, Base(p) + (Raised ? 0 : Climbed(h.Value.y - Base(p), Tall(p, h.Value.y - Base(p)))), h.Value.z) : Seat(p); }
        /// <summary>The opponent of the computer never leaves the ground, it only kneels: -1.</summary>
        public int bound = -1; readonly float[] tall = new float[2]; float Tall(int p, float eye) { if (p == bound) return 0; if (tall[p] <= 0) tall[p] = Mathf.Clamp(eye, 1.7f, 2.05f); return tall[p]; }
        /// <summary>How high the eyes of this player are when they stand, measured where both lined up: there it is certain that they stood on the floor of the field.</summary>
        public void Stands(int p, float eye) { if (eye > 1) tall[p] = Mathf.Clamp(eye, 1.45f, 2.1f); }
        /// <summary>They stand straight; false = they bend down, sit or lean over the field.</summary>
        public bool Upright(int p) { var h = eyes?.Invoke(p); return p == bound || !h.HasValue || h.Value.y - Under(p).y > Tall(p, h.Value.y - Base(p)) - .22f; }
        /// <summary>How much higher than the field somebody stands whose eyes are so high above it. Who crouches, sits or stands on tiptoe is still on the ground. tall: how high the eyes are when standing, 0 = always on the ground.</summary>
        public static float Climbed(float eye, float tall) { if (tall <= 0) return 0; float up = eye - tall; return up > 0 ? up * Mathf.SmoothStep(0, 1, (up - .25f) / .2f) : up * Mathf.SmoothStep(0, 1, (.5f - eye) / .3f); }
        /// <summary>The chest of a player as they stand there now, a hand's breadth before the body on the side the blow comes from (from; otherwise the middle of the field).</summary>
        public Vector3 PlayerPoint(int p, Vector3? from = null)
        {
            var h = eyes?.Invoke(p); var c0 = Under(p); var c = c0 + Vector3.up * (h.HasValue ? Mathf.Max(Mathf.Clamp((h.Value.y - c0.y) * .57f, .45f, 1.6f), Raised ? root.position.y + .1f : 0) : Raised ? .2f : .9f); var d = (from ?? Half(p).position) - c; d.y = 0; return c + (d.sqrMagnitude > .04f ? d.normalized * .2f : Vector3.zero);
        }
        readonly int[] jail = { -1, -1 }, tower = { -1, -1 };
        bool Stays(int u, int player, int id) => u >= 0 && cards.TryGetValue(u, out var c) && c && !c.dying && c.rec.faceUp && c.rec.loc == Loc.Mon && c.rec.ctrl == player && c.rec.id == id;
        /// <summary>The Obelisk that stands behind this player instead of on the field, -1 = none.</summary>
        public int TowerOf(int player) => Stays(tower[player], player, Colossus.Obelisk) ? tower[player] : -1;
        public bool Towers(Rec r) { if (r.id != Colossus.Obelisk || r.loc != Loc.Mon || !r.faceUp || !Library.ModelIds.Contains(r.id)) return false; if (TowerOf(r.ctrl) < 0) tower[r.ctrl] = r.uid; return tower[r.ctrl] == r.uid; }
        /// <summary>The Lava Golem that keeps this player in the cage, -1 = none. The first one stays it for as long as it lies there open under the same control. Obelisk drives it away.</summary>
        public int JailOf(int player) => TowerOf(player) < 0 && Stays(jail[player], player, Jail.Golem) ? jail[player] : -1;
        public bool Jails(Rec r) { if (r.id != Jail.Golem || r.loc != Loc.Mon || !r.faceUp || TowerOf(r.ctrl) >= 0) return false; if (JailOf(r.ctrl) < 0) jail[r.ctrl] = r.uid; return jail[r.ctrl] == r.uid; }
        /// <summary>The body that fights for a card when it does not stand on it.</summary>
        public System.Func<FieldCard, Monster> giant;
        public FieldCard Of(int uid) => cards.TryGetValue(uid, out var c) && !c.dying ? c : null;

        /// <summary>Asked for every new card: does it already lie there, because this player has just laid it on the disk?</summary>
        public System.Func<int, bool> Laid;
        /// <summary>Own tributes: put away in the moment the new card was laid, the rules follow a blink later.</summary>
        public readonly HashSet<int> Paid = new HashSet<int>();
        /// <summary>Destroyed, but the board still has them on their old place until the note with the graveyard comes: they must not be laid down a second time.</summary>
        public readonly Dictionary<int, Rec> Doomed = new Dictionary<int, Rec>();
        public bool Falling(Rec r)
        {
            if (!Doomed.TryGetValue(r.uid, out var d)) return false; if (r.OnField && r.loc == d.loc && r.seq == d.seq && r.ctrl == d.ctrl) return true; Doomed.Remove(r.uid); return false;
        }
        public FieldCard Make(Rec r)
        {
            if (cards.TryGetValue(r.uid, out var old) && old && old.dying) host.StartCoroutine(Gone(old));
            var g = new GameObject("Feldkarte"); g.transform.SetParent(Half(r.ctrl), false); var c = g.AddComponent<FieldCard>(); c.Setup(this, r); cards[r.uid] = c; if (Laid != null && Laid(r.uid)) c.Lie(); return c;
        }
        /// <summary>Whatever the animations did: afterwards the field shows exactly the board.</summary>
        public void Sync(Board b, bool animate = true)
        {
            foreach (var r in b.cards.Values.Where(r => r.OnField).ToList())
            {
                if (Paid.Contains(r.uid) || Falling(r)) continue; if (cards.TryGetValue(r.uid, out var c) && c.dying) { cards.Remove(r.uid); host.StartCoroutine(Gone(c)); c = null; }
                if (c == null) c = Make(r); else c.Set(r);
                if (!c.Settled) c.StartCoroutine(c.Settle());
            }
            foreach (int u in Doomed.Keys.ToList()) if (!b.cards.TryGetValue(u, out var d) || !d.OnField) Doomed.Remove(u);
            foreach (var k in cards.Where(k => !b.cards.TryGetValue(k.Key, out var r) || !r.OnField).ToList()) { cards.Remove(k.Key); if (!k.Value.dying) k.Value.StartCoroutine(k.Value.Leave(false)); host.StartCoroutine(Gone(k.Value)); }
            foreach (var c in cards.Values) if (c && (c.rec.id == Colossus.Obelisk || c.rec.id == Jail.Golem) && !c.Settled) c.StartCoroutine(c.Settle());      // the place behind the player is free or taken: the next one goes there, or back onto the field
            var f = b.cards.Values.Where(r => r.loc == Loc.Sp && r.seq == 5 && r.faceUp).Select(r => r.id).FirstOrDefault(); if (f != groundId) host.StartCoroutine(Ground(f));
        }
        static IEnumerator Gone(FieldCard c) { float t = 0; while (c && !c.spent && (t += Time.deltaTime) < (c.used ? 9 : 4)) yield return null; if (c) Object.Destroy(c.gameObject); }

        // ------------------------------------------------------------------ field spell: its picture becomes the ground, its colour hangs in the air
        /// <summary>A circle that goes far out to the sides; in front and behind it is cut off straight before the spells and traps begin, so that nothing lies over the feet of the players. A card with a drawing of its own in Resources/Boden shows that instead (the Black Garden: its labyrinth of roses).</summary>
        const float Round = 1.55f, Deep = .66f; static readonly Color Garden = Look.Hex("#B45CE0");
        IEnumerator Ground(int id)
        {
            groundId = id; float from = groundIn; if (ground) yield return Fx.Over(.8f, t => { groundIn = from * (1 - t); groundMat.SetFloat("_Size", groundIn); });
            if (ground) { Object.Destroy(ground); Object.Destroy(groundMat); if (groundArt) Object.Destroy(groundArt); ground = null; }
            if (id == 0 || groundId != id || !root) yield break;
            Texture2D art = null, own = Resources.Load<Texture2D>("Boden/" + id); if (own) art = own; else yield return Library.Art(id.ToString(), t => art = t); if (!root || groundId != id) { if (art && !own) Object.Destroy(art); yield break; }
            groundArt = own ? null : art; groundColor = own ? Garden : Average(art); groundMat = Fx.Mat(3, art ? new Color(groundColor.r, groundColor.g, groundColor.b, .42f) : new Color(groundColor.r * .12f, groundColor.g * .12f, groundColor.b * .12f, .3f)); if (!art) { groundArt = art = new Texture2D(2, 2, TextureFormat.RGB24, false); var g0 = groundColor * .16f; art.SetPixels(new[] { g0, g0 * 1.4f, g0 * 1.4f, g0 }); art.Apply(); } groundMat.SetTexture("_BaseMap", art); groundMat.SetFloat("_Cut", own ? 2 : Deep / Round); if (own) { groundMat.SetFloat("_Solid", .03f); groundMat.SetColor("_BaseColor", new Color(groundColor.r, groundColor.g, groundColor.b, .8f)); }
            ground = Fx.Quad("Feldzauber", root, groundMat); ground.transform.localPosition = new Vector3(0, .002f, 0); ground.transform.localRotation = Quaternion.Euler(90, me == 0 ? 0 : 180, 0); ground.transform.localScale = Vector3.one * 2 * Round * unit;
            Sfx.Play("summon", root.position); Fx.Ring(root.position + Vector3.up * .02f, 2.2f * Round * unit, groundColor * 1.5f, 1.4f); yield return Fx.Over(1.4f, t => { groundIn = Fx.Ease(t); if (groundMat) groundMat.SetFloat("_Size", groundIn); });
        }
        static Color Average(Texture2D t)
        {
            if (!t) return Look.Mint; var rt = RenderTexture.GetTemporary(4, 4, 0); Graphics.Blit(t, rt); var old = RenderTexture.active; RenderTexture.active = rt; var s = new Texture2D(4, 4, TextureFormat.RGB24, false); s.ReadPixels(new Rect(0, 0, 4, 4), 0, 0); s.Apply(); RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt);
            var c = Color.black; foreach (var p in s.GetPixels()) c += p / 16f; Object.Destroy(s); Color.RGBToHSV(c, out float h, out float a, out _); return Color.HSVToRGB(h, Mathf.Clamp01(a * 1.6f), 1);
        }

        public void Tick()
        {
            if (ground && groundIn > .5f && Random.value < Time.deltaTime * 14) { var r = Random.insideUnitCircle * Round * .9f * unit; r.y = Mathf.Clamp(r.y, -Deep * unit, Deep * unit); Fx.Burst(root.TransformPoint(new Vector3(r.x, .05f, r.y)), groundColor, 1, .12f, .035f * unit, .02f, 1.5f); }
        }
        public void Dispose() { foreach (var c in cards.Values) if (c) Object.Destroy(c.gameObject); cards.Clear(); if (groundMat) Object.Destroy(groundMat); if (groundArt) Object.Destroy(groundArt); if (root) Object.Destroy(root.gameObject); if (other) Object.Destroy(other.gameObject); }
    }
}
