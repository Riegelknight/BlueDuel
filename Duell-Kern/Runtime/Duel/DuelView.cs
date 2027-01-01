using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The duel as one player lives it: plays every message one after the other as animation, shows questions and turns
    /// hand movements into answers. Works the same on host and guest.
    /// </summary>
    public class DuelView : MonoBehaviour
    {
        public int me; public bool over; public string foeName = "", alert = ""; public Action<byte[]> answer; public Action finished, again;
        /// <summary>Told about everything that happens at the moment it is seen: the virtual opponent moves to it.</summary>
        public Action<Frame> noted; /// <summary>Someone has won: true = this player. A line about it comes back.</summary>
        public Func<bool, string> decided; /// <summary>Nobody has won.</summary>
        public Action drawn; public string score = ""; Music music;
        /// <summary>Head of the other player in the world, for the card backs in front of them.</summary>
        public Func<Pose> foeHead; /// <summary>Tip of the other player's free hand, if it is seen.</summary>
        public Func<Pose?> foeTip; readonly FoeReads foeReads = new FoeReads();
        HeadPlate plate; TurnSign sign; readonly float[] lpNow = new float[2], lpGoal = new float[2], lpFrom = new float[2]; bool lpOn, slow, ended_, won; float slowBase = 1; Stage ending; int lastHitter = -1; FieldCard admired;
        internal readonly Board board = new Board(); readonly Queue<object> queue = new Queue<object>(); Rig rig; ArmDevice arm, foeArm; internal FieldView field; HandView hand, foeHand; Pose arenaShared;
        AskMsg ask; Panel panel; public Panel Plate => panel; readonly List<int> picked = new List<int>(); int page;
        HandView.Item held; public History log;  readonly HashSet<int> waitingDraw = new HashSet<int>(); bool drawTaken; bool waitDraw; FieldCard aim; PileView pile; bool atFoe, onFoe; TextMeshPro foeHint; LineRenderer line;

        /// <param name="foeSize">1 = the opponent is as large as a person</param>
        public static DuelView Create(Rig rig, ArmDevice arm, ArmDevice foeArm, int me, Pose arenaShared, float half, float foeSize = 1, Ride ride = null)
        {
            var v = new GameObject("Duell").AddComponent<DuelView>(); v.rig = rig; v.arm = arm; v.foeArm = foeArm; v.me = me; v.arenaShared = arenaShared; v.foeSize = foeSize; v.field = new FieldView(v, me, half, ride) { eyes = p => p == me ? rig.Cam.transform.position : v.foeHead != null ? v.foeHead().position : (Vector3?)null }; v.hand = new HandView(true); v.foeHand = new HandView(false, foeSize);
            arm.Idle(false); arm.Shut = !arm.Ready; if (foeArm != null) { foeArm.Idle(false); foeArm.Shut = !foeArm.Ready; } arm.Touched += v.Zoned; arm.FoeTouched += v.FoeKey; arm.LogTouched += v.LogKey; v.log = new History(me, v.ReadHere) { keyed = s => v.Keyed(s, false) }; v.pile = new PileView(rig, arm, v.PileTapped) { lifted = v.Lifted }; v.plate = new HeadPlate(foeSize); v.jails = new[] { new Jail(v, v.field, 0, me == 1 ? foeSize : 1), new Jail(v, v.field, 1, me == 0 ? foeSize : 1) }; v.swallowed = new Swallowed(v, v.field); v.towers = new[] { new Colossus(v, v.field, 0), new Colossus(v, v.field, 1) }; v.field.giant = c => !c ? null : v.towers[c.rec.ctrl].Of(c.rec.uid) is Monster m && m ? m : v.jails[c.rec.ctrl].Of(c.rec.uid); v.field.Laid = uid => { if (v.early == null || v.earlyUid != uid) return false; v.EndEarly(); return true; }; v.sign = new TurnSign(v.field, me); v.run = v.StartCoroutine(v.Run()); return v;
        }
        float foeSize = 1; public void Move(Pose arena) => arenaShared = arena; public Vector3 PlayerSpot(int p) { return field.Seat(p); }
        public void Receive(Msg m, BinaryReader r)
        {
            if (over) return; if (m == Msg.Frame) { var f = Frame.Read(r); if (f.hasNote && f.kind == NoteKind.Win && f.text == "giveup") Cut(); queue.Enqueue(f); } else if (m == Msg.Ask) queue.Enqueue(AskMsg.Read(r)); else if (m == Msg.Wait) queue.Enqueue(true); else if (m == Msg.Sync) queue.Enqueue(r.ReadInt32());
        }
        /// <summary>The message that this player has won because the other one is gone, for a headset that does not run the rules itself.</summary>
        public byte[] Won(int player) => new Frame { hasNote = true, kind = NoteKind.Win, player = player, text = "giveup", lp = board.lp.ToArray(), turn = board.turn, active = board.active, phase = board.phase }.Bytes();
        /// <summary>Somebody gave up: whatever still plays or waits (drawing by hand, a long chain) stops here, the end comes next.</summary>
        void Cut() { Calm(); serious = false; fresh.Clear(); foeHoldsUntil = readUntil = 0; foeReads.Tell(-1); plan = null; strike = null; ahead = null; Unlay(); fetched?.card.Dispose(); fetched = null; EndEarly(); Unpoint(); late = null; queue.Clear(); pulled?.Dispose(); pulled = null; PutBack(); rests?.card.Dispose(); rests = null; if (run != null) StopCoroutine(run); if (waitDraw) { waitDraw = PokeButton.Blocked = false; arm.DeckGlow(false); arm.Beckon(false); } waitingDraw.Clear(); side.Clear(); Curtain(); casts.Clear(); ask = null; ClosePanel(); run = StartCoroutine(Run()); }
        Coroutine run;
        public bool MyTurn => board.active == me; public Phase Phase => board.phase; public bool Asked => ask != null;

        // ------------------------------------------------------------------ playing the messages
        IEnumerator Run()
        {
            while (true)
            {
                // somebody reads: what happens next waits on both headsets, and a moment longer. What this player does goes on meanwhile, with every question that belongs to it (tributes, a target)
                if (Waits && !(foeOnly && Next)) { stuck_ = queue.Count > 0 || MyTurn && ask == null ? stuck_ + Clock.Delta : 0; yield return null; continue; } stuck_ = 0;
                if (queue.Count == 0) { if (hurried && Clock.Now - busyAt > .3f) Calm(); yield return null; continue; }
                var x = queue.Dequeue(); if (hurried && !MyTurn && (x is int || x is Frame g && g.hasNote && g.kind == NoteKind.Activate) || !(x is Frame) && !(x is int)) Calm(); else if (MyTurn && (stuck || late.HasValue)) Hurry();
                if (x is Frame n && n.hasNote && n.kind == NoteKind.Activate && n.player != board.active && board.turn > 0) yield return Sure_(Interrupt(), null);
                if (x is Frame f) { Think(false); acting = Works(f); yield return Sure_(Play(f), f); acting = false; busyAt = Clock.Now; } else if (x is AskMsg q) { Think(false); remade = false; if (q.nr == sentNr && sent != null) answer(sent); else if (ask == null || ask.nr != q.nr) Asks(q); } else if (x is int nr) { Old(); answer(Proto.Played(nr, Stopped)); } else if (x is bool) { Old(); Think(true); }
            }
        }
        /// <summary>A picture may break, the duel goes on: the error is written down and the table shown as it is now. Unlike Safe there is no limit in time, because drawing a card by hand may take as long as it likes.</summary>
        IEnumerator Sure_(IEnumerator e, Frame f)
        {
            var l = new Stack<IEnumerator>(); l.Push(e);
            while (l.Count > 0) { object now = null; bool more; try { more = l.Peek().MoveNext(); if (more) now = l.Peek().Current; } catch (Exception x) { Broke(x, f); yield break; } if (!more) { l.Pop(); continue; } if (now is IEnumerator n) { l.Push(n); continue; } yield return now; }
        }
        /// <summary>5D's on the move: how freely the monsters may go about. While a card works they hold still, so that its picture stays where they are. Looking for a target and blows are no reason for that.</summary>
        bool acting; float Freely => over || acting && !waitDraw || serious || stage && !stays.ContainsValue(stage) ? 0 : 1; static bool Works(Frame f) => f.hasNote && !(f.kind is NoteKind.Attack or NoteKind.BattleHit or NoteKind.Phase or NoteKind.Turn);
        Frame shown;      // the last message that is on the board already
        void Broke(Exception x, Frame f)
        {
            Debug.LogError("[Duell] Ablauf: " + x); try
            {
                Calm(); serious = opens = false; if (waitDraw) { waitDraw = PokeButton.Blocked = false; arm.DeckGlow(false); arm.Beckon(false); } waitingDraw.Clear(); pulled?.Dispose(); pulled = null; if (f == null) return; if (shown != f) { board.Apply(f); shown = f; }
                if (!f.hasNote || f.kind != NoteKind.Win) { Refresh(); return; } if (!over) { if (f.player > 1) drawn?.Invoke(); else decided?.Invoke(f.player == me); } if (!ended_) Finish(Txt.Of(f.player > 1 ? "draw" : f.player == me ? "win" : "lose"), "");
            }
            catch (Exception y) { Debug.LogError("[Duell] Ablauf, danach: " + y); }
        }
        /// <summary>A question always reaches the player: if its own picture breaks, as a plain list; and if that breaks too, it is answered with nothing or the first that is allowed.</summary>
        int sentNr = -1; byte[] sent; bool remade;      // the last answer: it is given once more if it got lost on the way
        /// <summary>The rules are further than the open question: it is none any more.</summary>
        void Old() { if (!remade) return; remade = false; if (ask == null) return; ask = null; ClosePile(); ClosePanel(); Marks(); }
        void Asks(AskMsg q)
        {
            try { Open(q); return; } catch (Exception x) { Debug.LogError("[Duell] Frage " + q.key + ": " + x); } if (ask == null) return;
            try { if (Free) return; ClosePile(); Unframe(); Grid(q, ""); return; } catch (Exception x) { Debug.LogError("[Duell] Frage " + q.key + ", Liste: " + x); }
            ClosePanel(); int pass = q.options.FindIndex(o => o.act == Act.Pass); Send(pass >= 0 ? new[] { pass } : q.cancel ? new int[0] : Enumerable.Range(0, Mathf.Clamp(q.min, 1, Mathf.Max(1, q.options.Count))).ToArray());
        }
        float unseenFor;
        /// <summary>A question that is to be seen nowhere, for whatever reason, comes back after a moment.</summary>
        void Lost()
        {
            bool there = ask == null || Free || over || hidden || log.Open || pile.Open || held != null || pulled != null || late.HasValue || Framed || panel != null && panel.root || ask.key == "attack" || ask.key == "hold"; unseenFor = there ? 0 : unseenFor + Clock.Delta;
            if (unseenFor > 1) { unseenFor = 0; Debug.LogWarning("[Duell] Frage war nicht zu sehen: " + ask.key); ShowAsk(); }
        }
        TextMeshPro afar; float afarOn;
        /// <summary>The other headset is out of reach: a few dim words at the upper edge of the disk, nothing else. The duel stays as it is and goes on as soon as they hear of each other.</summary>
        void Afar()
        {
            bool on = alert != "" && !hidden && !over; afarOn = Mathf.MoveTowards(afarOn, on ? 1 : 0, Clock.Delta * 1.5f); if (!afar) { if (!on) return; afar = Look.Text(arm.hold, new Vector3(.01f, .165f, -.04f), new Vector2(.3f, .02f), .0125f, "", Look.Hex("#C3CED8")); afar.transform.localRotation = Quaternion.Euler(-24, 0, 0); }
            if (alert != "") afar.text = alert; afar.alpha = afarOn; if (afar.gameObject.activeSelf != afarOn > 0) afar.gameObject.SetActive(afarOn > 0);
        }
        bool hidden;
        /// <summary>
        /// Effects never hold the game up: who already plays on makes everything that still runs come to its end at once, also on the other headset.
        /// The whole clock runs faster for that moment; hands and keys do not depend on it.
        /// </summary>
        public void Hurry(bool own = true)
        {
            if (hurried || serious || holding || Waits || !own && casts.Count > 0 || slow || over || waitDraw || ask != null || wait || board.turn == 0 || own != MyTurn) return; hurried = true; busyAt = Clock.Now; pace = Time.timeScale; Time.timeScale = pace * 7; if (own) answer(Proto.Hurry());
        }
        /// <summary>
        /// Somebody answers in the turn of the other one. That is important: the game stands still for both, first everything that is still on its way arrives, then the card and its
        /// whole effect are shown at their normal pace. What the turn player had already laid down in advance goes back into the hand, because the field may look different now.
        /// </summary>
        IEnumerator Interrupt()
        {
            Calm(); wish = null; later = -1; if (late.HasValue) { late = null; PutBack(); } if (serious) yield break; serious = true; if (MyTurn) rig.Buzz(.8f, .15f);
            for (float t = 0; t < 4 && field.cards.Values.Any(c => c && !c.dying && !c.Settled); t += Time.deltaTime) { foreach (var c in field.cards.Values.ToList()) if (c && !c.dying && !c.Settled) StartCoroutine(c.Settle()); yield return new WaitForSeconds(.1f); t += .1f; }
        }
        /// <summary>The chain is through: the last picture ends, what was hit is gone, and there is a moment to look at the field. Then the turn goes on.</summary>
        IEnumerator Quiet(Stage last)
        {
            for (float t = 0; t < 6 && (last && !stays.ContainsValue(last) || field.root.GetComponentsInChildren<FieldCard>().Concat(field.Half(1 - me).GetComponentsInChildren<FieldCard>()).Any(c => c.dying) || field.cards.Values.Any(c => c && !c.dying && !c.Settled)); t += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(.8f); serious = false;
        }
        bool serious;
        // cards of the other player that are activated but do not work yet; the one that was already read; who holds the game
        readonly HashSet<int> fresh = new HashSet<int>(); int wasRead = -1; float foeHoldsUntil, toldAt; bool holding;
        /// <summary>As long as this player reads any card, or points at what the other one has just activated, the time stands still. The key for stepping in is stronger, and a card that was read does not hold again.</summary>
        bool Studies => !over && (Reads || reading == null && !rig.Calling && lastAim && fresh.Contains(lastAim.rec.uid) && lastAim.rec.uid != wasRead && Clock.Now - lastAimAt < .4f);
        /// <summary>The other headset says that its player looks at a card. It is repeated every second; without that it ends by itself.</summary>
        public void FoeHolds(bool on, int uid = -1) { if (!on && Clock.Now < foeHoldsUntil && foeReads.Uid >= 0) readUntil = Clock.Now + Breath; foeHoldsUntil = on ? Clock.Now + 3 : 0; foeReads.Tell(on ? uid : -1); if (on && hurried) Calm(); }
        bool Reads => reading != null && !readHome;
        /// <summary>Not this player reads, only the other one.</summary>
        bool foeOnly => !Reads && !Studies;
        /// <summary>Nothing is left to be shown before the next question to this player.</summary>
        bool Next { get { foreach (var x in queue) { if (x is AskMsg) return true; if (!(x is Frame f) || f.hasNote || f.full) return false; } return false; } }
        float stuck_; /// <summary>The reading really holds something up: the duel would go on now. Before that nobody waits, and no sign says so.</summary>
        bool Held => stuck_ > .25f;
        /// <summary>Both may read at the same time, also the same card. It goes on when nobody reads any more, and not at once: everybody looks up again first.</summary>
        bool Waits { get { if (over) return false; if (Reads) readUntil = Clock.Now + Breath; return Studies || Clock.Now < foeHoldsUntil || Clock.Now < readUntil; } } float readUntil; const float Breath = .9f;
        int ReadsUid => Reads && taken ? taken.rec.uid : -1; int toldUid = -1;
        void TellHold() { bool now = Studies; int which = ReadsUid; if (now == holding && which == toldUid && (!now || Clock.Now - toldAt < 1)) return; toldUid = which; if (now && hurried) Calm(); holding = now; toldAt = Clock.Now; answer(Proto.Hold(now, which)); }
        /// <summary>It is the opponent's turn and up to them: gone while this player is asked something or really holds up the game by reading, that is whenever the other one sees the exclamation mark over this player. No sign over the opponent always means: it is up to me.</summary>
        bool FoeOn => !over && board.turn > 0 && !MyTurn && ask == null && !(holding && Held) && !waitDraw;
        /// <summary>The game waits because of the other player: they are asked, or they read while something is to go on. Reading alone is seen by the band to the card, not by this sign.</summary>
        bool FoeStops => !over && board.turn > 0 && (Clock.Now < foeHoldsUntil && Held || wait && (MyTurn || casts.Count > 0));
        void Calm() { if (slow) { slow = false; Time.timeScale = slowBase; } if (hurried) Time.timeScale = pace; hurried = false; }
        float holdAt; bool hurried; float pace = 1, busyAt; int? late;
        /// <summary>Monsters that just left as materials, for the picture of a fusion.</summary>
        public readonly List<int> Used = new List<int>(); readonly int[] veil = { -1, -1 };
        bool Digs => stage != null && stage.act.dig;
        bool RiftOpen => stays.Values.Any(s => s && s.act.rift);
        bool wait; void Think(bool on) => wait = on;      // the other one is asked; seen only by the exclamation mark, never why
        /// <summary>This player wants to step in (thumb on middle finger, or A or X held): the game stops for them at the next step, whether they can do something or not.</summary>
        bool Stopped => rig.Calling && held == null && (reading == null || readStays) && !over; bool wasUp, wasNo;
        void PhaseWord(int n) { bool own = board.active == me; Banner((own ? Txt.Of("you") : Txt.Of("foe")) + "  ·  " + Txt.Of("ph" + n), own ? Look.Mint : Look.Coral, 2); }
        Jail[] jails; Colossus[] towers; Swallowed swallowed; /// <summary>Lava runs down the cage of this player.</summary>
        public IEnumerator Drip(int player) => jails[player].Drip();
        /// <summary>A number or a word for a player: at the other one above their life points, never over them.</summary>
        void Say(int p, string s, Color c, float high, float time) { if (p != me && plate != null) plate.Say(s, c, high, time); else Fx.Say(LpPoint(p), s, c, high * 1.1f * field.unit, time); }
        Vector3 LpPoint(int p) => p != me && plate != null ? plate.Point :  field.root.TransformPoint(new Vector3((me == 0 ? 1 : -1) * .75f * field.unit, .55f * field.unit, (p == 0 ? -1 : 1) * .45f * field.unit));

        bool opened; void Shut(bool on) { arm.Shut = on; if (foeArm != null) foeArm.Shut = on; }
        IEnumerator Play(Frame f)
        {
            if (opens && !f.full && f.hasNote && (f.kind != NoteKind.Reveal || Digs || !Choosing())) { doing = f; yield return Raise(); }
            var was = f.a >= 0 ? field.Of(f.a) : null; int before = f.kind == NoteKind.Move && board.cards.TryGetValue(f.a, out var past) ? past.id : 0; bool hid = f.kind == NoteKind.Move && board.cards.TryGetValue(f.a, out var lay) && lay.OnField && !lay.faceUp, restored = f.full; int hides = (f.kind == NoteKind.Set || f.kind == NoteKind.Position) && board.cards.TryGetValue(f.a, out var open_) && open_.loc == Loc.Mon && open_.faceUp ? open_.id : 0; board.Apply(f); shown = f; if (f.kind is NoteKind.Activate or NoteKind.Phase or NoteKind.Turn or NoteKind.Summon) went.Clear();
            if (restored)
            {
                remade = true;
                // back in reach: what is on the table already stays as it is, only the differences are made up for. An open question stays open too, the same one comes again right after this (Asks)
                bool There(int uid) => board.cards.TryGetValue(uid, out var x) && x.OnField; field.Doomed.Clear(); if (stage && !stays.ContainsValue(stage)) Destroy(stage.gameObject); stage = null; foreach (var k in stays.Where(k => !k.Value || !There(k.Key)).ToList()) { if (k.Value) Destroy(k.Value.gameObject); stays.Remove(k.Key); } casts.Clear();
            }
            lpOn |= board.turn > 0; if (board.turn > 0) Shut(false); if (restored && board.turn > 0) StartCoroutine(sign.To(board.active, false)); if (board.turn == 0 && !opened) { opened = true; yield return Opening(); }
            if (!f.hasNote) { Refresh(); yield break; } log.Add(f, foeName); noted?.Invoke(f);
            var def = Library.Get(f.aId); bool mine = f.player == me; handFrom = null; if (f.kind is NoteKind.Resolve or NoteKind.Phase or NoteKind.Turn or NoteKind.Win) Unpoint(); if (stage != null && f.kind is NoteKind.Activate or NoteKind.Phase or NoteKind.Turn or NoteKind.Attack or NoteKind.BattleHit or NoteKind.Summon) Curtain();
            switch (f.kind)
            {
                case NoteKind.Draw:
                    // whatever makes a player draw, in whatever step: the own card is always pulled from the deck by hand. Out of the effect itself it only comes for the other player, or with drawing by itself switched on
                    if (stage != null && stage.act.draw && (!mine || Settings.Now.autoDraw || board.turn < 1)) { handFrom = stage.W(stage.spot); Sfx.Play("draw", handFrom.Value); Refresh(); yield return new WaitForSeconds(.34f); }
                    else if (mine && board.turn > 0) yield return DrawByHand(f.a); else { Sfx.Play("draw", mine ? arm.Point(Zone.Deck) : (Vector3?)null); Refresh(); yield return new WaitForSeconds(board.turn == 0 ? .11f : .22f); }
                    break;
                case NoteKind.Turn: attacker = attacked = summoned = -1; serious = false; Unasked(); Used.Clear(); wish = null; Refresh(); if (board.turn <= 1) yield return sign.To(f.player, true); else StartCoroutine(sign.To(f.player, false)); Banner(Txt.Of(mine ? board.turn <= 1 ? "first.me" : "turn.me" : board.turn <= 1 ? "first.foe" : "turn.foe"), mine ? Look.Mint : Look.Coral, 2.8f, Fx.Large); if (mine) rig.Buzz(.7f, .12f); if (board.turn <= 1) yield return new WaitForSeconds(1.7f); break;
                case NoteKind.Phase: attacker = attacked = summoned = -1; Unasked(); Used.Clear(); Refresh(); if ((Phase)f.n == Phase.Battle) { PhaseWord(f.n); yield return new WaitForSeconds(.45f); } else if ((Phase)f.n == Phase.Main2) { PhaseWord(f.n); yield return new WaitForSeconds(.2f); } break;
                case NoteKind.Summon: case NoteKind.SpecialSummon: case NoteKind.Set: case NoteKind.Flip:
                    if (hides != 0 && f.kind == NoteKind.Set) { bool lies_ = was && was.Pressed; Hidden(f, hides); Refresh(false); if (!lies_ && field.Of(f.a) is FieldCard sh && sh) { yield return sh.Settle(); if (!mine) yield return new WaitForSeconds(.4f); } break; }
                    Refresh(false); if (f.kind != NoteKind.Set) summoned = f.a; var s = field.Of(f.a); if (s != null) { if (f.kind != NoteKind.Flip && Giver(f.player) is Stage by && by) { by.waits = false; s.brisk = true; yield return Safe(by.act.bring(by, s)); Home(s); yield return s.Settle(); } else if (f.kind == NoteKind.Set) { yield return s.Settle(); if (!mine) yield return new WaitForSeconds(.4f); } else if (f.kind == NoteKind.Flip) yield return FlipUp(s, def, f); else yield return Enter(s, def, f); }
                    break;
                case NoteKind.Position: Refresh(); Sfx.Play("place", was ? was.transform.position : (Vector3?)null); yield return new WaitForSeconds(mine ? .45f : .8f); break;
                case NoteKind.Activate: Refresh(false); yield return Activated(f, def); break;
                case NoteKind.Done: { var last = stage; yield return Over(f.a); Refresh(); if (serious && casts.Count == 0) yield return Quiet(last); break; }
                case NoteKind.Move: Inform(f, before, hid); yield return Moved(f, was); break;
                case NoteKind.Resolve: Refresh(); yield return Begin(f, def); break;
                case NoteKind.Negated: Refresh(); Sfx.Play("negate"); if (was) Fx.Say(was.Aim + Vector3.up * .1f, "X", Look.Coral, .16f * field.unit); else Say(f.player, "X", Look.Coral, .15f, 1.4f); if (was) yield return was.Pulse(new Color(1, .2f, .1f), .5f); else yield return new WaitForSeconds(.5f); break;
                case NoteKind.Attack: ahead = null; Refresh(); attacker = f.a; attacked = f.b; if (was) { var to = field.Of(f.b); Unpoint(); int by = f.player; Vector3 low = Vector3.up * .06f * field.unit, a0 = was.Ground + low, b0 = to ? to.Ground + low : field.PlayerPoint(1 - by); bool body = !to; pointer = new Fx.Pointer(() => was && !was.dying ? a0 = was.Ground + low : a0, () => body ? field.PlayerPoint(1 - by, a0) : to && !to.dying ? b0 = to.Ground + low : b0, .03f * field.unit, Look.Coral); yield return was.Pulse(Look.Coral, .6f); } break;
                case NoteKind.BattleHit:
                    Refresh(); lastHitter = f.a; if (pointer != null) { Unpoint(); yield return new Clock.Rest(.14f); } if (was)
                    {
                        bool final = f.n != 0, struck = false; if (final) { lastHitter = f.n == 1 ? f.a : f.b; StartCoroutine(SlowMotion(() => struck)); } bool safe = veil[1 - f.player] == board.turn;
                        var to = field.Of(f.b); bool body = !to; var a1 = was.transform.position; Vector3 b1 = to ? to.Aim : Vector3.zero; Vector3 Goal() => body ? field.PlayerPoint(1 - f.player, a1) : to && !to.dying ? b1 = to.Aim : b1; if (to && to.IsMonster && !to.Settled) yield return to.Settle();
                        yield return Shows.Attack(this, field, was, Goal, body, () => { struck = true; var p = Goal(); var way = p - a1; way.y = 0; way = way.sqrMagnitude > .01f ? way.normalized : was.transform.forward; if (body && !safe) Blow(1 - f.player); if (safe) { Shows.Blessed(p, to, field.unit, way); return; } Sfx.Play("hit", p); Fx.Burst(p, new Color(1.5f, 1.1f, .6f), 35, 1.1f * field.unit, .05f * field.unit); Fx.Ring(p, .8f * field.unit, new Color(1.5f, 1.1f, .6f), .35f, way); if (to && to.monster) to.monster.Hurt(); }, final ? 1.1f : Settings.Now.shortShows ? 1.6f : 1.1f); struck = true;
                    }
                    break;
                case NoteKind.Destroyed:
                    Refresh(false); if (!was) break; if (board.cards.TryGetValue(f.a, out var fell) && fell.OnField) field.Doomed[f.a] = fell; if (stage != null && f.b == stage.cast.uid && stage.act.leave != null && (f.n & (int)Why.Battle) == 0) { var on = stage; StartCoroutine(was.Leave(k => Safe(on.act.leave(on.act.own ? on : on.Full, k)))); yield return on.Wait(on.act.gap); } else if (RiftOpen && was.rec.id > 0) { int owner = was.rec.owner; StartCoroutine(was.Leave(k => Shows.Swallow(k, () => PilePoint(owner, Zone.Grave), field.unit))); yield return new WaitForSeconds(.45f); } else { StartCoroutine(was.Leave(true)); yield return new WaitForSeconds(.45f); }
                    break;
                case NoteKind.Sign: { Refresh(); if (f.text == "countdown") { var bell = Stage.Make(this, field, new Cast { uid = f.a, player = f.player, def = def }, new Show(), Settings.Now.shortShows ? 1.6f : 1.1f); yield return Safe(Shows.Countdown(bell, f.n)); StartCoroutine(Safe(bell.Close())); break; } var on = stays.TryGetValue(f.a, out var x) && x ? x : stage && stage.cast.uid == f.a ? stage : null; if (on && on.act.sign != null) yield return Safe(on.act.sign(on, f.n, f.text)); break; }
                case NoteKind.Damage: case NoteKind.Pay: if (f.kind == NoteKind.Pay && casts.Count > 0 && stays.TryGetValue(casts[casts.Count - 1].uid, out var till) && till && till.act.pay != null) till.Go(Safe(till.act.pay(till))); Refresh(); if (f.n > 0) { if (mine && f.kind == NoteKind.Damage) Blow(me); Sfx.Play("damage"); if (!mine) Say(f.player, "-" + f.n, Look.Coral, .15f, 2.2f); yield return new WaitForSeconds(.9f); } break;
                case NoteKind.Heal: Refresh(); Sfx.Play("heal"); if (!mine) Say(f.player, "+" + f.n, Look.Mint, .15f, 2.2f); yield return new WaitForSeconds(.9f); break;
                case NoteKind.Target: Refresh(); if (f.b >= 0) casts.FindLast(k => k.uid == f.a)?.targets.Add(f.b); var t = field.Of(f.b >= 0 ? f.b : f.a); if (t) { if (f.b >= 0 && was) Fx.Beam(was.Ground + Vector3.up * .06f * field.unit, t.Ground + Vector3.up * .06f * field.unit, .02f * field.unit, Look.Mint, .5f); Fx.Ring(t.transform.position + Vector3.up * .04f, .55f * field.unit, Look.Mint * 1.4f, .5f); yield return new WaitForSeconds(.3f); } break;
                case NoteKind.Equip: Refresh(); var e = field.Of(f.b); if (was && e) { Fx.Beam(was.Ground + Vector3.up * .06f * field.unit, e.Ground + Vector3.up * .06f * field.unit, .025f * field.unit, Look.Hex("#FFC857"), .6f); yield return e.Pulse(Look.Hex("#FFC857"), .5f); } break;
                case NoteKind.Counter: Refresh(); if (was) yield return was.Pulse(Look.Hex("#FFC857"), .35f); break;
                case NoteKind.Control: Refresh(); Sfx.Play("activate"); yield return new WaitForSeconds(.6f); break;
                // what the opponent decides or names stands with them for a moment, whole sentences only in the log
                case NoteKind.Chosen: Refresh(); if (!mine && Word(f.text) is var word && word != "" && word.Length <= 28) { Sfx.Play("place"); Say(f.player, word, Look.Paper, .14f * Mathf.Clamp(16f / word.Length, .4f, 1), 2.4f); yield return new WaitForSeconds(.9f); } break;
                case NoteKind.Coin: case NoteKind.Die: Refresh(); Sfx.Play("place"); Say(f.player, f.kind == NoteKind.Die ? f.n.ToString() : Txt.Of(f.n > 0 ? "heads" : "tails"), Look.Paper, .14f, 1.8f); yield return new WaitForSeconds(1f); break;
                case NoteKind.Reveal: Refresh(); if (Digs && f.aId != 0) { yield return Safe(stage.act.put(stage, f.aId)); break; } yield return Revealed(def, f); break;
                case NoteKind.Shuffle: if (f.text.StartsWith("set:")) { yield return Mixed(f); break; } Refresh(); yield return (mine ? arm : foeArm)?.Shuffle(); break;
                case NoteKind.Win: Refresh(); yield return End(f.player, f.text); yield break;
                default: Refresh(); break;
            }
            field.Sync(board); Holds();
        }

        void Refresh(bool syncField = true)
        {
            hand.Sync(board, me, () => handFrom ?? arm.Point(Zone.Deck), waitingDraw); foeHand.Sync(board, 1 - me, () => handFrom ?? PilePoint(1 - me, Zone.Deck)); if (syncField) field.Sync(board);
            else foreach (var r in board.cards.Values.Where(r => r.OnField)) if (field.Of(r.uid) is FieldCard c && c) c.Set(r); else if (!field.Paid.Contains(r.uid) && !field.Falling(r)) field.Make(r);
            Marks();
        }

        /// <summary>A card is played: it stands up on the field and glows. Nothing is written above it, the card itself says what it is. From the hand or the graveyard it rises small at its place; the other player also gets it at the side.</summary>
        IEnumerator Activated(Frame f, CardDef def)
        {
            var c = field.Of(f.a); var col = CardFace.FrameColor(def) * 1.5f; if (c && !c.Settled) yield return c.Settle(); var k = new Cast { uid = f.a, player = f.player, def = def, from = Source(f.a, f.player) }; var below = casts.LastOrDefault(); casts.Add(k); if (f.player != me) { fresh.Add(f.a); wasRead = -1; } if (def == null) yield break;
            var act = Shows.Of(k); var on = Stage.Make(this, field, k, act, serious ? Whole : Speed(def.id, false)); on.whole = serious; on.spot = on.Home; if (c) { Sfx.Play("activate", c.transform.position); if (c.entered != board.turn) on.Go(Safe(Shows.Lit(on))); c.entered = -1; } if (act.play != null) on.Go(Safe(act.play(on)));
            if (f.n > 1) { if (c) Fx.Say(c.Aim + Vector3.up * .2f * field.unit, "CHAIN " + f.n, Look.Hex("#FFC857"), .09f * field.unit); else Say(f.player, "CHAIN " + f.n, Look.Hex("#FFC857"), .08f, 1.4f); if (below != null && field.Of(below.uid) && c) on.Go(Safe(Shows.Links(on, on.Chest(field.Of(below.uid)), on.Chest(c)))); }
            if (c && c.IsMonster) { if (c.monster) c.monster.Act(); yield return c.Pulse(col, .8f); } else if (c) { c.shows = f.player != me; yield return c.Pulse(col, (f.player == me && !serious ? .6f : 1.8f) / on.speed); }      // the own one lies open on the ground, the one of the other player stands up; who wants to read it takes it
            else { StartCoroutine(Rise(def, k.from, f.player)); if (f.player != me) side.Show(f.a, def.id, k.from, Told.Effect, false); yield return new WaitForSeconds((f.player == me ? .55f : .9f) / on.speed); }
            StartCoroutine(Safe(on.Close()));
        }

        // ------------------------------------------------------------------ effects: every resolving card gets its stage
        /// <summary>For the log: which effect is being shown.</summary>
        public string Doing => stage ? "Effekt " + stage.cast.def?.name : "kein Effekt";
        readonly List<Cast> casts = new List<Cast>(); Stage stage; readonly Dictionary<int, Stage> stays = new Dictionary<int, Stage>(); readonly Dictionary<int, int> seen = new Dictionary<int, int>(); Vector3? handFrom; int attacker = -1, attacked = -1, summoned = -1;
        public FieldCard Attacker => field.Of(attacker); public FieldCard Attacked => field.Of(attacked); public FieldCard Summoned => field.Of(summoned);
        /// <summary>The frame at which the effect on stage begins: it is not on the board yet.</summary>
        Frame doing;
        /// <summary>The monster this effect really gets rid of. The rules are ahead of the pictures, so it is looked up in what comes next and never guessed from who was summoned last. Null = it destroys nothing that stands here.</summary>
        public FieldCard Victim(Cast k)
        {
            if (k == null) return null; FieldCard card = null; if (Hit(doing, out bool end)) return card; if (end) return null;
            foreach (var x in queue) { if (!(x is Frame g)) continue; if (Hit(g, out end)) return card; if (end) return null; } return null;
            bool Hit(Frame g, out bool stop) { stop = false; if (g == null || !g.hasNote) return false; if (g.kind == NoteKind.Done && g.a == k.uid || g.kind is NoteKind.Activate or NoteKind.Phase or NoteKind.Turn) { stop = true; return false; } if (g.kind != NoteKind.Destroyed || g.b != k.uid || g.a == k.uid) return false; card = field.Of(g.a); return card && card.IsMonster; }
        }
        /// <summary>The monster an effect without a target is about: the one it destroys, else the one that has just come.</summary>
        public FieldCard Meant(Cast k) { var v = Victim(k); return v ? v : Summoned; }
        /// <summary>The card that lies one step deeper in the chain: what a counter hits.</summary>
        public Cast Below(Cast k) { int i = casts.IndexOf(k); return i > 0 ? casts[i - 1] : null; }
        /// <summary>The disk of a player, if there is one to be seen.</summary>
        /// <summary>Where the eyes of a player are right now.</summary>
        public Vector3 Eyes(int player) => player == me ? rig.Cam.transform.position : foeHead().position;
        public ArmDevice Disk(int player) => player == me ? arm : foeArm != null && foeArm.root.gameObject.activeInHierarchy ? foeArm : null;
        public Vector3 PilePoint(int player, Zone z) => player == me ? arm.Point(z) : foeArm != null && foeArm.root.gameObject.activeInHierarchy ? foeArm.Point(z) : foeHead().position + Vector3.down * .35f;
        /// <summary>The number of a card this player may know, 0 if not.</summary>
        public int IdOf(int uid) => board.cards.TryGetValue(uid, out var r) ? r.id : 0;
        public Vector3 HandPoint(int player) => player == me ? hand.Middle : foeHand.Middle;
        public void Dark(Stage s, float v) { if (!pile.Open) rig.Dim(v); }
        /// <summary>The first time in full length, later quicker.</summary>
        float Speed(int id, bool count) { seen.TryGetValue(id, out int n); if (count) seen[id] = n + 1; return (n == 0 ? 1 : n == 1 ? 1.25f : 1.5f) * (Settings.Now.shortShows ? 1.7f : 1); }
        static float Whole => Settings.Now.shortShows ? 1.4f : 1;
        /// <summary>An effect may break, the duel may not: errors are written down and the show ends.</summary>
        public static IEnumerator Safe(IEnumerator e)
        {
            var l = new Stack<IEnumerator>(); if (e != null) l.Push(e); float end = Time.time + 14;
            while (l.Count > 0) { object now = null; bool more; try { more = l.Peek().MoveNext(); if (more) now = l.Peek().Current; } catch (Exception x) { Debug.LogError("[Duell] Effekt: " + x); yield break; } if (!more) { l.Pop(); continue; } if (now is IEnumerator n) { l.Push(n); continue; } yield return now; if (Time.time > end) { Debug.LogWarning("[Duell] Effekt dauert zu lange"); yield break; } }
        }
        IEnumerator Begin(Frame f, CardDef def)
        {
            Curtain(); fresh.Remove(f.a); if (field.Of(f.a) is FieldCard up && up) up.shows = false; if (def == null) yield break; var k = casts.FindLast(x => x.uid == f.a); if (k == null) casts.Add(k = new Cast { uid = f.a, player = f.player, def = def }); k.effect = f.n;
            stage = Stage.Make(this, field, k, Shows.Of(k), serious ? Whole : Speed(def.id, true), Shows.Of(k).size); stage.whole = serious; Used.Clear(); if (stage.act.guards) veil[f.player] = board.turn; opens = true; if (stage.act.helper) stage.Warm(stage.act.figure != 0 ? stage.act.figure : def.id);
        }
        /// <summary>
        /// The card works, but its picture has not begun. If the player has something to choose first, nothing is to be seen until that is done: the picture starts with the first
        /// thing that really happens (Play), so it already knows what was chosen. Without a choice that is at once.
        /// </summary>
        bool opens;
        IEnumerator Raise()
        {
            opens = false; var s = stage; if (!s) yield break; s.opened = true; if (s.act.open != null && !(s.act.keep && stays.ContainsKey(s.cast.uid))) yield return Safe(s.act.open(s));
        }
        /// <summary>Cards are only shown so that somebody can choose among them: the question is already behind them in the line.</summary>
        bool Choosing()
        {
            foreach (var x in queue) { if (x is Frame g && (!g.hasNote || g.kind == NoteKind.Reveal)) continue; return x is AskMsg || x is bool; } return false;
        }
        /// <summary>A card that stays and is just about to bring a monster.</summary>
        Stage Giver(int player) => stays.Values.FirstOrDefault(x => x && x.waits && x.act.bring != null && x.cast.player == player);
        /// <summary>The monster did not come after all.</summary>
        void Unasked() { foreach (var x in stays.Values) if (x && x.waits) { x.waits = false; if (x.act.sign != null) x.Go(Safe(x.act.sign(x, 0, "back"))); } }
        IEnumerator Over(int uid) { fresh.Remove(uid); side.End(uid); if (field.Of(uid) is FieldCard up && up) up.shows = false; if (stage != null && stage.cast.uid == uid) { yield return new WaitForSeconds(.12f); Curtain(); } int i = casts.FindLastIndex(k => k.uid == uid); if (i >= 0) casts.RemoveAt(i); }
        void Curtain()
        {
            var s = stage; stage = null; opens = false; if (!s) return; var c = s.Card; if (s.act.keep && c && c.rec.faceUp && !c.rec.negated && !stays.ContainsKey(s.cast.uid)) { stays[s.cast.uid] = s; s.holds = true; s.Dim(0); if (s.act.hold != null) s.Go(Safe(s.act.hold(s, false))); } else StartCoroutine(Safe(s.Close()));
        }
        /// <summary>The card only shows something together with its monster, and that one is not there any more: the card may go on lying there, but its picture is over.</summary>
        bool Left(Show a, FieldCard c) => a.bound && c.rec.equip < 0 && !casts.Any(k => k.uid == c.rec.uid);
        /// <summary>What stays around lying cards follows the board alone, so it is right again after a lost connection.</summary>
        void Holds()
        {
            foreach (var u in stays.Keys.ToList()) { var s = stays[u]; var c = field.Of(u); if (s && c && c.rec.faceUp && !c.rec.negated && c.rec.ctrl == s.cast.player && c.rec.id == s.cast.def.id && !Left(s.act, c)) continue; stays.Remove(u); if (s) StartCoroutine(Safe(s.Close())); }
            foreach (var c in field.cards.Values) { if (!c || c.dying || !c.rec.faceUp || c.rec.negated || !c.Settled || stays.ContainsKey(c.rec.uid) || stage && stage.cast.uid == c.rec.uid || casts.Any(k => k.uid == c.rec.uid)) continue; var d = c.Def; if (d == null) continue; var k = new Cast { uid = c.rec.uid, player = c.rec.ctrl, def = d }; var act = Shows.Of(k); if (act.hold == null || Left(act, c)) continue; var s = Stage.Make(this, field, k, act, 1, act.keep ? act.size : 1); s.holds = true; stays[k.uid] = s; s.Go(Safe(act.hold(s, true))); }
        }
        /// <summary>Whatever the show did with it: now it stands where it belongs.</summary>
        static void Home(FieldCard s) { if (!s || s.dying) return; s.transform.localScale = Vector3.one; s.Place(true); }
        IEnumerator FlipUp(FieldCard s, CardDef def, Frame f)
        {
            s.rise = true; s.brisk = stage != null; if (stage != null || def == null) { yield return s.Settle(); yield break; }
            var on = Stage.Make(this, field, new Cast { uid = f.a, player = f.player, def = def }, Shows.FlipShow, Speed(-f.aId, true)); yield return Safe(on.act.arrive(on, s)); yield return s.Settle(); Weight(s, def); StartCoroutine(Safe(on.Close()));
        }
        static IEnumerator Touch(Stage on, IEnumerator what) { yield return Safe(what); if (on) yield return Safe(on.Close()); }
        /// <summary>What is being attacked shows only as long as somebody may still answer. Before the blow the line is gone.</summary>
        Fx.Pointer pointer; void Unpoint() { pointer?.End(); pointer = null; }
        IEnumerator Enter(FieldCard s, CardDef def, Frame f)
        {
            bool made = Used.Count + Mates.Count > 0;
            if (f.kind == NoteKind.SpecialSummon && def != null && !def.Is(Sub.Token) && s.rec.faceUp && Shows.Entrance(def, -1, made) == null && (stage == null || stage.act.arrive == null))
            {
                s.comes = () => { var on = Stage.Make(this, field, new Cast { uid = f.a, player = f.player, def = def }, new Show(), 1); StartCoroutine(Touch(on, Shows.Sign(on, s))); };
            }
            s.brisk = stage != null && stage.act.arrive != null || f.kind == NoteKind.SpecialSummon && stage != null;
            if (stage != null && stage.act.arrive != null) { var by = stage.act; yield return Safe(by.arrive(by.own ? stage : stage.Full, s)); if (by.quick) yield break; Home(s); }
            else if (Shows.Entrance(def, f.kind == NoteKind.Summon ? f.n : -1, made) is Show a) { var on = Stage.Make(this, field, new Cast { uid = f.a, player = f.player, def = def }, a, Speed(-f.aId, true)); if (f.kind == NoteKind.Summon) s.entered = board.turn; yield return Safe(a.arrive(on, s)); Home(s); StartCoroutine(Safe(on.Close())); }
            else if (stage == null && (def == null || !def.Is(Sub.Token))) s.rise = true;      // a plain summon: straight out of its card
            else if (def != null && def.Is(Sub.Token)) { StartCoroutine(s.Settle()); yield return new WaitForSeconds(.35f); yield break; }
            yield return s.Settle(); Weight(s, def);
        }
        /// <summary>Synchro materials that still stand on the field although the rules have already taken them away.</summary>
        public readonly List<FieldCard> Mates = new List<FieldCard>();
        static IEnumerator Wait4(FieldCard k)
        {
            var c = Stage.Hex("7dffb0", 1.6f); k.Edges(c); float t = 0; for (; k && !k.used && t < 3; t += Time.deltaTime) { k.Light(c, .25f + .2f * Mathf.Sin(t * 9)); yield return null; } if (k && k.used) { for (t = 0; k && !k.through && t < 6; t += Time.deltaTime) yield return null; yield break; }
            for (t = 0; k && t < 1; t += Time.deltaTime / .5f) { k.Gone = t; yield return null; }
        }
        /// <summary>A card changes its place: back to the hand, into the deck, out of the game.</summary>
        IEnumerator Moved(Frame f, FieldCard was)
        {
            var from = (Loc)(f.n & 255); var to = (Loc)(f.n >> 8); int own = board.cards.TryGetValue(f.a, out var r) ? r.owner : f.player; var goal = to == Loc.Hand ? HandPoint(own) : PilePoint(own, to == Loc.Deck ? Zone.Deck : to == Loc.Extra ? Zone.Extra : Zone.Grave);
            if ((to == Loc.Grave || to == Loc.Banish) && f.aId > 0 && Library.Get(f.aId)?.IsMonster == true && (f.text.Contains("Material") || stage != null && f.text.Contains("Tribute"))) Used.Add(f.aId);      // only what really becomes the new monster, not what was destroyed or discarded just before
            if (from == Loc.Deck && to == Loc.Banish && stage != null && stage.act.put != null && f.aId != 0) { yield return Safe(stage.act.put(stage, f.aId)); Refresh(); yield break; }
            if (was && !was.dying && was.IsMonster && was.rec.faceUp && f.text.Contains("Material") && f.text.Contains("Rule")) { Mates.RemoveAll(k => !k); Mates.Add(was); StartCoroutine(was.Leave(k => Wait4(k))); Refresh(); yield return new WaitForSeconds(.12f); yield break; }      // synchro: they stay a moment longer, they become the new monster
            if (was && !was.dying && was.IsMonster && f.text.Contains("Tribute") && f.text.Contains("Rule")) { StartCoroutine(was.Leave(false)); Refresh(); yield break; }      // tributes: simply put away, all at once, the new card follows without a pause
            if (was && !was.dying && (from & Loc.Field) != 0)
            {
                if (to == Loc.Hand) handFrom = was.Aim; var on = stage;
                if (on != null && on.act.leave != null && on.cast.uid != f.a && on.cast.targets.Count > 0 == on.cast.targets.Contains(f.a)) { StartCoroutine(was.Leave(k => Safe(on.act.leave(on.act.own ? on : on.Full, k)))); yield return on.Wait(on.act.gap); }
                else if (to == Loc.Hand || to == Loc.Deck || to == Loc.Extra) { Sfx.Play("draw", was.Aim); StartCoroutine(was.Leave(k => Stage.Travel(k, goal, .45f * field.unit))); yield return new WaitForSeconds(.35f); }
                else if (to == Loc.Banish && was.rec.faceUp) { StartCoroutine(was.Leave(k => RiftOpen ? Shows.Swallow(k, () => goal, field.unit) : Shows.Banish(k, field))); yield return new WaitForSeconds(.3f); }
            }
            else if (from == Loc.Deck && (to == Loc.Hand || to == Loc.Grave) && Shows.Helps(stage, own)) { yield return Safe(Shows.Pull(stage, own, to == Loc.Grave)); if (to == Loc.Grave) { StartCoroutine(Hop(f.aId, stage.W(stage.spot), goal, .4f)); yield return new WaitForSeconds(.12f); } else { handFrom = stage.W(stage.spot); Sfx.Play("draw", handFrom.Value); } }
            else if (from == Loc.Deck && to == Loc.Hand && stage != null && stage.act.fetch) { handFrom = stage.W(stage.spot); Sfx.Play("draw", handFrom.Value); }
            else if (from == Loc.Deck && to == Loc.Grave && Digs && Shows.Dealing(stage, f.aId)) yield return Safe(Shows.Buried(stage, f.aId));
            else if (from == Loc.Deck && to == Loc.Grave) { StartCoroutine(Hop(f.aId, PilePoint(own, Zone.Deck), goal, .5f)); yield return new WaitForSeconds(.17f); }
            else if (from == Loc.Hand && (to == Loc.Grave || to == Loc.Banish)) { var jaws = stage != null && stage.act.eat != null ? stage : null; StartCoroutine(Hop(f.aId, HandPoint(own), jaws ? jaws.W(jaws.spot) : goal, .5f)); if (jaws) jaws.act.eat(jaws); yield return new WaitForSeconds(.17f); }
            else if (from == Loc.Grave && (to == Loc.Banish || to == Loc.Deck)) { handFrom = null; StartCoroutine(Hop(f.aId, goal, stage != null ? stage.W(stage.spot) : goal + Vector3.up * .35f, .6f)); yield return new WaitForSeconds(.2f); }
            else if (from == Loc.Grave && to == Loc.Hand) handFrom = PilePoint(own, Zone.Grave);
            Refresh();
        }
        IEnumerator Hop(int id, Vector3 a, Vector3 b, float time)
        {
            var c = new CardObj(null, .07f, id); Sfx.Play("draw", a); yield return Fx.Over(time, t => { var p = Vector3.Lerp(a, b, Fx.Ease(t)) + Vector3.up * Mathf.Sin(t * Mathf.PI) * .12f; c.root.position = p; c.root.rotation = Quaternion.LookRotation(p - Fx.Eye.position) * Quaternion.Euler(0, 0, t * 90); c.Dissolve = Mathf.Clamp01((t - .75f) * 4); }); c.Dispose();
        }
        // ------------------------------------------------------------------ cards the game shows by itself: never before the face
        readonly SideCards side = new SideCards(); /// <summary>Where cards went since the last effect began: a card that is shown now was shown because of that.</summary>
        readonly Dictionary<int, Told> went = new Dictionary<int, Told>();
        /// <summary>
        /// News for the side: what has happened to a card that did not stand on the field, and what was used for a fusion, wherever it came from. Of the opponent everything one may know; of the own cards only what the player did not choose: out of the deck, or by an effect of the opponent.
        /// before: the card as it was known at its old place, for out of a pile it is no secret where it goes.
        /// </summary>
        /// <param name="hid">it lay face-down on the field: nobody but its player knew it, now that it lies open everybody may see what it was</param>
        void Inform(Frame f, int before, bool hid)
        {
            var from = (Loc)(f.n & 255); var to = (Loc)(f.n >> 8); bool stood = (from & Loc.Field) != 0; if (from == to || !stood && !(from is Loc.Hand or Loc.Deck or Loc.Grave or Loc.Banish or Loc.Extra)) return; Told? t = to switch { Loc.Grave => Told.Grave, Loc.Banish => Told.Banished, Loc.Hand => Told.Hand, Loc.Deck => Told.Deck, Loc.Extra => Told.Deck, _ => (Told?)null }; if (!(t is Told now)) return; went[f.a] = now; if (stood && hid) { if (!(to == Loc.Grave || to == Loc.Banish && board.cards.TryGetValue(f.a, out var lies) && lies.faceUp)) return; } else if (stood && !(f.text.Contains("Material") && !f.text.Contains("Rule"))) return;
            int id = f.aId != 0 ? f.aId : stood || from is Loc.Grave or Loc.Banish ? before : 0, own = board.cards.TryGetValue(f.a, out var r) ? r.owner : f.player; bool mine = own == me; if (id == 0 || mine && !(from == Loc.Deck && to is Loc.Grave or Loc.Banish) && !(casts.LastOrDefault() is Cast by && by.player != me)) return;
            side.Show(f.a, id, stood && field.Of(f.a) is FieldCard at && at ? at.Aim : from == Loc.Hand ? HandPoint(own) : PilePoint(own, from == Loc.Deck ? Zone.Deck : from == Loc.Extra ? Zone.Extra : Zone.Grave), now, mine, 3.5f);
        }
        /// <summary>A monster was turned face-down: everybody had seen it, so the place for news says for a while which one it was. Not for the player who did it to an own one.</summary>
        void Hidden(Frame f, int id)
        {
            if (!(field.Of(f.a) is FieldCard c) || !c) return; bool own = c.rec.ctrl == me; if (own && (!(casts.LastOrDefault() is Cast by) || by.player == me)) return; side.Show(f.a, id, c.Aim, Told.Down, own, 3.5f);
        }
        /// <summary>Where a card is right now, as a place in the room: on the field, in a hand or in a pile at the disk.</summary>
        Vector3 Source(int uid, int player)
        {
            if (field.Of(uid) is FieldCard c && c) return c.Aim; var l = Loc.Deck; if (board.cards.TryGetValue(uid, out var r)) { l = r.loc; player = r.owner; }
            if (l == Loc.Hand) return player == me ? hand.items.Find(i => i.uid == uid)?.pos ?? hand.Middle : foeHand.Middle; return PilePoint(player, l == Loc.Deck ? Zone.Deck : l == Loc.Extra ? Zone.Extra : Zone.Grave);
        }
        /// <summary>An effect from the graveyard or the hand: the card rises small right where it is, at the disk of its player, glows and sinks back. Nothing waits for it.</summary>
        IEnumerator Rise(CardDef d, Vector3 from, int player)
        {
            var disk = Disk(player); var out_ = disk != null ? disk.Out : Vector3.up; float w = player == me ? .06f : .1f; var col = CardFace.FrameColor(d) * 1.5f; var c = new CardObj(null, w, d.id) { Dissolve = 1 }; c.EdgeColor(col); Sfx.Play("activate", from); Fx.Ring(from + out_ * .01f, w * 2.4f, col, .5f, out_);
            void Put(float up) { if (!c.root) return; var p = from + (out_ + Vector3.up).normalized * (up * w * 1.5f); c.root.SetPositionAndRotation(p, Quaternion.LookRotation(p - Fx.Eye.position)); }
            yield return Fx.Over(.3f, t => { Put(Fx.Ease(t)); c.Dissolve = 1 - t; }); for (float t = 0; t < .9f; t += Time.deltaTime) { Put(1); c.Glow(col, Mathf.PingPong(t * 2, .5f)); yield return null; } yield return Fx.Over(.35f, t => { Put(1 - Fx.Ease(t)); c.Dissolve = t; }); c.Dispose();
        }
        /// <summary>A card is shown. What the player knows anyway (own hand, own extra deck, own set cards) needs no picture; everything else lies at the side for a while.</summary>
        IEnumerator Revealed(CardDef d, Frame f)
        {
            if (d == null) yield break; bool known = board.cards.TryGetValue(f.a, out var r) && r.owner == me && r.loc != Loc.Deck; if (known) { yield return new WaitForSeconds(.15f); yield break; }
            var from = Source(f.a, f.player); Sfx.Play("draw", from); side.Show(f.a, d.id, from, went.TryGetValue(f.a, out var told) ? told : Told.Shown, r.owner == me && board.cards.ContainsKey(f.a), 3.5f); yield return new WaitForSeconds(.5f);
        }
        void Banner(string s, Color c, float time = 2.2f, float height = Fx.Small) => Fx.Tell(s, c, height, time);
        /// <summary>What the other one just did stands over their head for a while, so that nobody has to guess.</summary>

        // ------------------------------------------------------------------ drawing: take the card from the deck on the arm
        IEnumerator DrawByHand(int uid)
        {
            drawnTurn = board.turn; if (Settings.Now.autoDraw || board.turn < 1) { Sfx.Play("draw", arm.Point(Zone.Deck)); Refresh(); yield return new WaitForSeconds(.4f); yield break; }
            Calm(); if (late.HasValue) PutBack(); waitingDraw.Add(uid); Refresh(); waitDraw = true; drawTaken = false; float t = 0;
            arm.Beckon(true);
            // nothing happens by itself: the trigger, or thumb and finger, takes the card, a short pull away from the deck (whichever arm moves) draws it, and let go too early it slips back.
            // Pointed at from further away the trigger pulls the card out of the deck to the controller. Pressed a moment before the deck is reached counts as well
            bool trigger = rig.RightPinch, near = false, flies = false; float pressed = -9, came = 0; var from = Vector3.zero; while (!drawTaken)
            {
                t += Time.deltaTime; arm.DeckGlow(true); var tip = rig.RightPinchPos; bool ctl = rig.Beam.HasValue; if (rig.RightPinch && !trigger) pressed = Clock.Now; trigger = rig.RightPinch; PokeButton.Blocked = OnDeck || pulled != null || held != null; if (ctl && AtDeck && !near) rig.Buzz(.15f); near = AtDeck; float far = !rig.RightTracked ? pulled != null ? 0 : 9 : Vector3.Distance(tip, arm.World(from));
                if (pulled != null && !rig.RightPinch && !flies) { pulled.Dispose(); pulled = null; Sfx.Play("draw", tip); }
                else if (pulled == null && held == null && reading == null && near && trigger && (!ctl || Clock.Now - pressed < .3f)) { flies = ctl && !OnDeck; came = Clock.Now; from = arm.Local(tip); far = 0; pulled = new CardObj(null, ArmDevice.CardSize.x * arm.Scale, 0); OffDeck(tip); Sfx.Play("tap", tip); rig.Buzz(.4f, .03f); }
                if (pulled != null) { float e = Fx.Ease(Mathf.Clamp01((Clock.Now - came) / (flies ? .18f : .1f))); var q = rig.Hand * deckGrip; pulled.root.localScale = Vector3.one * Mathf.Lerp(ArmDevice.CardSize.x * arm.Scale, HandWidth, e); pulled.root.SetPositionAndRotation(Vector3.Lerp(arm.Point(Zone.Deck), tip - q * deckPin * HandWidth, e), q * Flip); if (flies ? e >= 1 : far > .05f) drawTaken = true; } yield return null;
            }
            var start = pulled != null ? new Pose(pulled.root.position, pulled.root.rotation) : (Pose?)null; pulled?.Dispose(); pulled = null;
            waitDraw = PokeButton.Blocked = false; arm.DeckGlow(false); arm.Beckon(false); waitingDraw.Remove(uid); handFrom = start?.position; Refresh(); handFrom = null;
            // still gripped it stays in the hand, exactly as if it had been taken out of the row; it stays turned as it lay on the deck, the hand turns it over. Let go by now it flies to the others
            if (start is Pose s && rig.RightPinch && held == null && reading == null && !over && hand.items.Find(i => i.uid == uid) is HandView.Item it) { it.card.root.SetPositionAndRotation(s.position, s.rotation * Flip); it.card.root.localScale = Vector3.one * HandWidth; it.fresh = false; Hold(it); offDeck = unseen = true; grip = deckGrip; pin = deckPin; }
            else { Sfx.Play("draw", arm.Point(Zone.Deck)); rig.Buzz(.6f, .05f); }
            yield return new WaitForSeconds(.12f);
        }
        /// <summary>A card is just being drawn, or the hand is at the deck to do so. Everywhere else the cards of the hand can be looked at, also as long as the next one has not been drawn.</summary>
        bool AtPull => pulled != null || waitDraw && AtDeck; int drawnTurn = -1;
        /// <summary>A card laid down before the game asks for it may wait in the hand for a moment. Never before the duel has begun or before the card of this turn is drawn: there it would stick to the hand.</summary>
        bool MayWait => ask == null && MyTurn && !over && board.turn > 0 && !waitDraw && (drawnTurn == board.turn || board.phase >= Phase.Main1 && board.phase <= Phase.Main2);
        /// <summary>The playing hand is at the deck, or the controller points at it.</summary>
        /// <summary>A page or a question is in front: in 5D's both lie low, right before the disk, and then the hand means their keys and not the deck behind them.</summary>
        bool Covered => hidden || Cockpit.On && (NearPanel(rig.RightTip) || panel != null && rig.Beam is Ray r && panel.Hit(r) < 3);
        bool AtDeck => OnDeck || !Covered && rig.Beam is Ray r && (arm.AimedAt(out var z, out _) ? z == Zone.Deck : PokeButton.Aimed == null && Vector3.Dot(arm.Point(Zone.Deck) - r.origin, r.direction) is > 0 and < 1.2f && Vector3.Cross(r.direction, arm.Point(Zone.Deck) - r.origin).magnitude < .065f);      // the deck is a key of the disk itself
        bool OnDeck => !Covered && rig.RightTracked && Vector3.Distance(rig.RightPinchPos, arm.Point(Zone.Deck)) < (rig.Beam.HasValue ? .09f : .055f);
        CardObj pulled; static readonly Quaternion Flip = Quaternion.Euler(0, 180, 0);
        /// <summary>
        /// In the moment the deck is gripped hand and card become one: held like this the card lies exactly as it lies on the deck, face-down, and every turn of the hand from then on turns it too. The hand has it where it took hold of it, at the nearest point of the card.
        /// pin: that point, in card widths from the middle; without it a card is held at its lower edge. unseen: the player has not turned it over yet, that first look is no choice.
        /// </summary>
        void OffDeck(Vector3 tip) { var lies = arm.Rot(Zone.Deck) * Flip; deckGrip = Quaternion.Inverse(rig.Hand) * lies; var p = Quaternion.Inverse(lies) * (tip - arm.Point(Zone.Deck)) / (ArmDevice.CardSize.x * arm.Scale); deckPin = new Vector3(Mathf.Clamp(p.x, -.5f, .5f), Mathf.Clamp(p.y, -CardObj.Ratio / 2, CardObj.Ratio / 2), 0); }
        Quaternion deckGrip; Vector3 deckPin; Vector3? pin; bool unseen;
        /// <summary>offDeck: the held card has just come from the deck, letting go never chooses it. Leaving: it is still over the disk because it was drawn there, not to be laid down.</summary>
        bool offDeck, wentOff; bool Leaving => offDeck && !wentOff && Clock.Now - heldAt < .8f;

        // ------------------------------------------------------------------ questions
        void Open(AskMsg q)
        {
            if (over || Planned(q)) return; if (Refuses(q)) { ask = q; Send(q.options.FindIndex(o => o.act == Act.Pass)); return; }      // no window, no sound: the duel simply runs on
            if (q.kind == Ask.Idle || q.kind == Ask.Battle) { Unpoint(); EndEarly(); if (field.Paid.Count + field.Doomed.Count > 0) { field.Paid.Clear(); field.Doomed.Clear(); field.Sync(board); } }
            if (q.key != "attack") ahead = null; ask = q; flat = false; askedAt = Clock.Now; armed = -1; if (held != null) { Means(held.uid); if (!Free && ask.kind != Ask.Chain && (Draws || For(held.uid).Count == 0)) PutBack(); } else Means(-1); if (laid != null && Free) { laid.held = false; laid = null; }  if (!Free) ClosePile(); picked.Clear(); page = 0; Marks(); Calm(); if (late.HasValue && held != null && Free) { int seat = late.Value; late = null; Places_(); if (Draws) Early_(seat); int n = Free1(seat); if (n >= 0) { spot = (fits[n].z, fits[n].i); Lay(fits[n].i, fits[n].o); return; } Refuse(); if (rig.Beam.HasValue) SlipBack(); } else if (late.HasValue && held != null && stuck && rig.Beam.HasValue) PutBack(); /* laid too early, and another question comes first: it does not stay at the controller, the trigger is not even held */ late = null; if (Struck()) return; if (Wish()) return; ShowAsk(); int use = later; later = -1; if (use >= 0 && Free && Clock.Now < laterUntil) Use(use); }
        /// <summary>The key for no is kept down: whatever the player could react with, they do not want to. Everything else is still asked.</summary>
        bool Refuses(AskMsg q) => rig.Refusing && !over && q != null && q.kind == Ask.Chain && q.key != "hold" && q.options.Any(o => o.act == Act.Pass);
        /// <summary>Probe.Play: the number of the open question, 0 = none, and the answer the AI gives to it.</summary>
        internal int OpenNr => ask == null || over ? 0 : ask.nr; internal void Say(int[] picks) => Send(picks);
        void Send(params int[] picks)
        {
            if (ask == null) return; var q = ask; ask = null; if (picks.Length == 1 && picks[0] >= 0 && picks[0] < q.options.Count && q.options[picks[0]] is var said) { if (q.key == "attack") ahead = (q.source, said.act == Act.Direct ? Player : said.uid); else if (said.act == Act.Attack && strike.HasValue) ahead = (said.uid, strike.Value); } if (q.kind == Ask.Chain && picks.Length == 1 && picks[0] >= 0 && picks[0] < q.options.Count && q.options[picks[0]].act == Act.Pass) Unpoint(); int seat = place; place = -1; var seats = Summons(q) ? picks.Select(i => i >= 0 && i < q.options.Count && comes.TryGetValue(q.options[i].uid, out var c) ? c.seat : 255).ToArray() : null; if (held == null) Means(-1); if (choosing) { Sfx.Play("target", pile.On(0, .5f)); Fx.Burst(pile.On(0, .5f), Look.Gold * 1.4f, 26, .35f, .012f, .05f); ClosePile(); } ClosePanel(); picked.Clear(); Marks(); sentNr = q.nr; sent = Proto.Answer(q.nr, picks, seat, seats); answer(sent);
        }
        bool Free => ask != null && (ask.kind == Ask.Idle || ask.kind == Ask.Battle);
        List<int> For(int uid) => ask == null ? new List<int>() : Enumerable.Range(0, ask.options.Count).Where(i => ask.options[i].uid == uid && uid >= 0).ToList();
        int Index(Act a) => ask == null ? -1 : ask.options.FindIndex(o => o.act == a && o.uid < 0);

        /// <summary>Which cards can do something right now: mint outline; chosen ones are coral.</summary>
        void Marks()
        {
            // what a card can do is never given away, the player has to know or read it. Only where a target has to be chosen the possible ones are marked
            var can = new HashSet<int>(); if (ask != null && ask.kind == Ask.Cards) foreach (var o in ask.options) if (o.uid >= 0) can.Add(o.uid); var prey = Prey();
            foreach (var c in field.cards.Values) if (c && !c.dying) { c.Mark(PickedUid(c.rec.uid) || prey.Contains(c.rec.uid) ? Look.Coral : can.Contains(c.rec.uid) ? Look.Mint : (Color?)null); c.Seal(paid.Contains(c.rec.uid)); }
            arm.Seals(paid.Where(u => board.cards.TryGetValue(u, out var r) && r.ctrl == me && r.loc == Loc.Mon).Select(u => (int)board.cards[u].seq).ToList());
            foreach (var i in hand.items) i.card.Rim(PickedUid(i.uid) ? Look.Coral : can.Contains(i.uid) ? Look.Mint : (Color?)null);
            hand.only = ask != null && ask.kind == Ask.Cards && hand.items.Any(i => can.Contains(i.uid)) ? can : null; arm.Show(board, me, can); foeArm?.Show(board, 1 - me);
            bool idle = ask != null && ask.kind == Ask.Idle, bat = ask != null && ask.kind == Ask.Battle; arm.Give(arm.end, idle || bat); arm.Give(arm.battle, idle && Index(Act.ToBattle) >= 0 || bat); 
            // the left key names the next phase that can be entered; when only the end phase is left it is empty
            arm.battle.label.text = bat || MyTurn && board.phase == Phase.Battle ? Txt.Of("main2") : MyTurn && (board.phase > Phase.Battle || idle && Index(Act.ToBattle) < 0) ? "" : Txt.Of("battle");
        }
        bool PickedUid(int uid) => ask != null && picked.Any(i => ask.options[i].uid == uid);

        // the turn player announces the phase by button or on the disk. A little early, it happens as soon as the pictures are through.
        Act? wish; float wishUntil;
        void Want(Act a) { if (!MyTurn || over || board.turn == 0) return; wish = a; wishUntil = Clock.Now + 10; Hurry(); Wish(); }
        bool Wish()
        {
            if (!wish.HasValue || !Free) return false; if (Clock.Now > wishUntil) { wish = null; return false; } int i = Index(wish.Value);
            if (i < 0 && wish == Act.EndTurn && (i = Index(Act.ToMain2)) >= 0) wishUntil = Clock.Now + 10; else wish = null;      // out of the battle the end comes right after Main Phase 2
            if (i < 0) { Hint("cant"); return false; } Send(i); return true;
        }
        public void ToBattle() { if (board.phase != Phase.Battle) Want(Act.ToBattle); } public void ToMain2() { if (board.phase != Phase.Main2) Want(Act.ToMain2); } public void EndKey() { if (over && ended_) finished(); else Want(Act.EndTurn); }
        public void PhaseKey() { if (over && ended_) { again(); return; } if (board.phase == Phase.Battle) ToMain2(); else ToBattle(); } public void BattleKey() => PhaseKey();

        // ------------------------------------------------------------------ attacking: the trigger (thumb and finger) holds the own monster on the field, and let go over a target it attacks that
        const int Player = -2; int? strike;
        /// <summary>The attack this player has confirmed, for as long as it has not begun, because the other one still reads for example: the arc stays, so one sees what comes next.</summary>
        (int by, int at)? ahead;
        FieldCard Ahead { get { if (!(ahead is var (by, at)) || over) return null; var c = field.Of(by); if (c && !c.dying && (at == Player || field.Of(at) is FieldCard t && t && !t.dying)) return c; ahead = null; return null; } }
        /// <summary>What the chosen monster could attack: monsters and, as Player, the opponent.</summary>
        HashSet<int> Prey() { if (held != null || optUid < 0 || Mode != Act.Attack) return new HashSet<int>(); return ask.options[opts[opt]].text.Split(',').Where(s => s != "").Select(s => s == "d" ? Player : int.Parse(s)).ToHashSet(); }
        bool Strikes => held == null && optUid >= 0 && Mode == Act.Attack;
        /// <summary>A target is being looked for: for the chosen monster, or because the rules ask for one.</summary>
        bool Hunts => !over && held == null && (Strikes || ask != null && ask.key == "attack");
        HashSet<int> Goals() => Strikes ? Prey() : ask.options.Select(o => o.act == Act.Direct ? Player : o.uid).ToHashSet();
        void Strike(int target) { strike = target; int i = opts[opt]; rig.Buzz(.7f, .06f); Sfx.Play("target", target == Player ? (Vector3?)null : field.Of(target)?.Aim); Send(i); }
        /// <summary>The target was pointed at before the game asked for it.</summary>
        bool Struck() { if (!strike.HasValue) return false; if (ask.key != "attack") { if (Free) strike = null; return false; } int t = strike.Value, i = ask.options.FindIndex(o => t == Player ? o.act == Act.Direct : o.uid == t); strike = null; if (i < 0) return false; Send(i); return true; }
        /// <summary>The opponent was pressed. While a target is looked for that is the direct attack; there is no other way to do it, so who runs away or hides cannot be struck directly. At any other time it opens their graveyard, like the key on the disk.</summary>
        void PressFoe()
        {
            if (Hunts) Send(ask.options.FindIndex(o => o.act == Act.Direct)); else if (!pile.Open) FoeKey();
        }
        // the own monster that is held for an attack; the one that is held already although the pictures are not through yet; when the opponent was pointed at last
        bool pulling; int soon = -1; float lastFoeAt;
        void Pull(int uid) { Means(uid); opt = opts.FindIndex(i => ask.options[i].act == Act.Attack); if (opt < 0) { opt = 0; Means(-1); return; } Meant(); Marks(); pulling = true; PokeButton.Blocked = true; Sfx.Play("tap"); rig.Buzz(.4f, .03f); }
        void Pulling()
        {
            if (atFoe) lastFoeAt = Clock.Now;
            if (soon >= 0) { int u = soon; if (!rig.RightPinch || over) soon = -1; else if (ask != null) { soon = -1; if (ask.kind == Ask.Battle && held == null && reading == null) { if (For(u).Any(i => ask.options[i].act == Act.Attack)) Pull(u); else if (field.Of(u) is FieldCard k && k) Tell("no.attack"); } } }
            if (!pulling || Strikes && !over && rig.RightPinch) return;
            pulling = false; Runner.After(.25f, () => { if (held == null && !pulling) PokeButton.Blocked = false; }); if (!Strikes || over) return;
            // let go: over a target it attacks, anywhere else nothing happens. A bare fingertip leaves the target while the fingers open, so what it pointed at just before counts
            var prey = Prey(); bool slip = !rig.Beam.HasValue && aimFree && !aim && !atFoe; var on = aim ? aim : slip && lastAim && Clock.Now - lastAimAt < .25f ? lastAim : null; bool foe = atFoe || slip && !on && Clock.Now - lastFoeAt < .25f;
            if (foe && prey.Contains(Player)) { Strike(Player); return; } if (!foe && on && prey.Contains(on.rec.uid)) { Strike(on.rec.uid); return; }
            Recall();
        }
        /// <summary>The attack is taken back, like a card that slips back into the hand.</summary>
        void Recall() { if (!Strikes) { if (ask != null && ask.cancel) Send(); return; } Means(-1); Marks(); Sfx.Play("draw", rig.RightTip); }
        // ------------------------------------------------------------------ attacking with the stick, besides pulling: left and right goes through the own monsters that can attack, A takes one, then through what it can attack, A attacks, B takes it all back
        enum Pick_ { None, Mine, Foe } Pick_ stage_; int chosen, goal; float nudged = -9, nudgedTo, refusedAt = -9;
        /// <summary>In the own battle phase the monster on the field stands for its attack only; its card and its effect are on the disk.</summary>
        bool Fights(FieldCard c) => c && MyTurn && !over && board.phase == Phase.Battle && (ask == null || ask.kind == Ask.Battle) && c.rec.ctrl == me && c.IsMonster && c.rec.faceUp;
        /// <summary>The ground as this player sees it from left to right.</summary>
        float Across(int uid) { Vector3 a = field.Under(me), b = field.Under(1 - me); var side = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(b - a, Vector3.up).normalized); return Vector3.Dot((uid == Player ? b : field.Of(uid).Ground) - a, side); }
        List<int> Lined(IEnumerable<int> l) => l.Distinct().Where(u => u == Player || field.Of(u) is FieldCard c && c && !c.dying).OrderBy(Across).ToList();
        List<int> Fighters() => ask == null || ask.kind != Ask.Battle ? new List<int>() : Lined(ask.options.Where(o => o.act == Act.Attack && !string.IsNullOrEmpty(o.text)).Select(o => o.uid));
        void Sticking()
        {
            int step = rig.Stick(0); bool free = !over && rig.Beam.HasValue && !rig.RightPinchDown && !rig.RightGrabDown && held == null && reading == null && pulled == null && !waitDraw && !pulling && soon < 0 && !pile.Open && !log.Open && !(panel != null && panel.root);
            if (stage_ != Pick_.None && (!free || ask == null || (stage_ == Pick_.Mine ? !Fighters().Contains(chosen) : !Hunts || !Goals().Contains(goal)))) Unchoose(false); if (!free) { nudged = -9; return; }
            if (ask == null) { if (step != 0 && MyTurn && board.phase == Phase.Battle && !serious) { nudged = Clock.Now; nudgedTo = step; Hurry(); } return; }      // the pictures are not through yet: it begins as soon as they are
            bool asked = ask.key == "attack"; if (ask.kind != Ask.Battle && !asked) { nudged = -9; return; } if (step == 0 && Clock.Now - nudged < 6) step = (int)nudgedTo; nudged = -9; if (step == 0) return;
            if (stage_ == Pick_.None && asked) { Across_(ask.source); return; }
            var l = stage_ == Pick_.Foe ? Lined(Goals()) : Fighters(); if (l.Count == 0) { if (Clock.Now - refusedAt > 1) Tell("no.attack"); refusedAt = Clock.Now; return; }
            if (stage_ == Pick_.None) { stage_ = Pick_.Mine; chosen = aim && l.Contains(aim.rec.uid) ? aim.rec.uid : step > 0 ? l[0] : l[l.Count - 1]; }
            else { int now = l.IndexOf(stage_ == Pick_.Foe ? goal : chosen), next = l[(now + step + l.Count) % l.Count]; if (stage_ == Pick_.Foe) goal = next; else chosen = next; }
            Sfx.Play("tap"); rig.Buzz(.3f, .03f);
        }
        /// <summary>Over to the other side: it begins with the target that stands closest across.</summary>
        void Across_(int from)
        {
            var l = Lined(Goals()); if (l.Count == 0) { Unchoose(false); return; } float x = field.Of(from) ? Across(from) : 0; goal = l.OrderBy(u => Mathf.Abs(Across(u) - x)).First(); stage_ = Pick_.Foe; Sfx.Play("tap"); rig.Buzz(.4f, .03f);
        }
        /// <summary>A: this one.</summary>
        void Choose_()
        {
            if (stage_ == Pick_.Mine) { int u = chosen; Means(u); opt = opts.FindIndex(i => ask.options[i].act == Act.Attack); if (opt < 0) { opt = 0; Unchoose(true); return; } Meant(); Marks(); Across_(u); return; }
            int t = goal; stage_ = Pick_.None; if (Strikes) { Strike(t); return; } int k = ask.options.FindIndex(o => t == Player ? o.act == Act.Direct : o.uid == t); if (k >= 0) { rig.Buzz(.7f, .06f); Sfx.Play("target", t == Player ? (Vector3?)null : field.Of(t)?.Aim); Send(k); }
        }
        void Unchoose(bool heard) { bool struck = Strikes && !pulling; stage_ = Pick_.None; if (struck) { Means(-1); Marks(); } if (heard) { Sfx.Play("draw", rig.RightTip); rig.Buzz(.3f, .04f); } }
        // ------------------------------------------------------------------ one card, two things: the trigger (thumb and finger) takes it into the hand to read it, A (bare hands: palm up) uses it
        /// <summary>A card on the field, or its twin on the disk, was pressed. Only a target or the own attacker is meant by that, otherwise the card comes into the hand as long as the press lasts.</summary>
        void Press(FieldCard c, bool disk = false)
        {
            if (!c || c.dying) return; int u = c.rec.uid; bool own = c.rec.ctrl == me, some = For(u).Count > 0; if (ask != null && ask.kind == Ask.Cards && some) { Choose(u); if (Confirms && !disk && rig.RightPinch && c.rec.id != 0) Take(c, true); return; }      // a target comes into the hand to be read as long as the trigger is held
            if (!disk && Hunts) return;
            // in the battle phase the monster on the field stands for its attack, its card is read on the disk
            if (!disk && own && c.IsMonster && c.rec.faceUp && ask == null && MyTurn && !serious && !over && board.phase == Phase.Battle && rig.RightPinch) { soon = u; Hurry(); return; }
            if (!disk && ask != null && ask.kind == Ask.Battle && own && c.IsMonster && c.rec.faceUp) { if (For(u).Any(i => ask.options[i].act == Act.Attack)) { Pull(u); return; } Tell("no.attack"); }
            if (c.rec.id == 0) { Tell("read.no"); return; } if (!disk && !rig.RightPinch) return; Take(c, true); readStays = disk && !rig.RightPinch;      // no card ever stays in front of the player by itself: it goes when the trigger, or the fingertip on the disk, lets go
        }
        FieldCard lastRead, steady; float lastReadAt, steadyAt, aimSince, steadySince, tookAt, askedAt; int lastPile = -1; float lastPileAt;
        /// <summary>The card that is meant: the one in the hand, otherwise the one that is pointed at. palm: the hand has just been turned and does not point any more, so it is what it pointed at calmly before that.</summary>
        FieldCard Subject(bool palm)
        {
            if (Reads && taken && !taken.dying) return taken; float now = Clock.Now; if (palm) return lastRead && now - lastReadAt < .35f ? lastRead : steady && now - steadyAt < .7f && !Fights(steady) ? steady : null;
            return arm.AimedAt(out _, out _) ? null : aim;      // on the disk the cards lie close together: there a card is only meant once it has been taken
        }
        /// <summary>The player may answer the opponent. The slip asks it and offers only No: whoever uses a card has said yes by that.</summary>
        bool Reacts => ask != null && ask.kind == Ask.Chain && ask.key != "trigger" && ask.key != "hold" && !over;
        /// <summary>
        /// A controller aims well and A means nothing but yes, so one press always counts; only what was pressed before the question, or in its first moment, does not (pressFrom). A bare palm turns up more easily by mistake: there it counts at once only for a card the player went to, or took, after the question had come.
        /// </summary>
        bool Fresh(FieldCard c, bool palm)
        {
            if (!c) return false; if (!palm) return true; if (Reads && taken == c) return tookAt >= askedAt; if (lastRead == c && tookAt >= askedAt && Clock.Now - lastReadAt < .5f) return true;
            return steady == c && steadySince >= askedAt;
        }
        int armed = -1;
        /// <summary>Bare hands: was the player there before the question, the first turn of the palm only says so, the second one counts.</summary>
        bool Twice(int uid, bool fresh) { if (fresh || armed == uid) return true; armed = uid; Hint("once.more", Look.Amber); Sfx.Play("tap", rig.RightTip); rig.Buzz(.4f, .05f); return false; }
        /// <summary>A target that is pointed at: chosen and confirmed in one go. Bare hands that were there before the question only mark it, and the next turn of the palm confirms.</summary>
        void Pick(FieldCard c, bool palm) { var l = For(c.rec.uid); if (l.Count == 0 || ask.kind != Ask.Cards) return; if (Confirms && ask.max == 1 && Fresh(c, palm)) Give(l[0]); else Toggle(l[0]); }
        /// <summary>A question with an own window is open, but the card in the hand has been taken since: it is meant.</summary>
        bool Straight(FieldCard c, bool palm) => c && For(c.rec.uid).Count > 0 && Reads && taken == c && Fresh(c, palm);
        FieldCard OnDisk(Zone z, int i) { if (z != Zone.Monster && z != Zone.Spell && z != Zone.Field) return null; var l = z == Zone.Monster ? Loc.Mon : Loc.Sp; int seq = z == Zone.Field ? 5 : i; return field.cards.Values.FirstOrDefault(c => c && !c.dying && c.rec.ctrl == me && c.rec.loc == l && c.rec.seq == seq); }
        /// <summary>The palm was turned up: the card in the hand, or the one that was pointed at, is used.</summary>
        void PalmUse()
        {
            if (over) { if (ended_ && Clock.Now >= pressFrom) { rig.UsePalm(); Settle(true); } return; } if (waitDraw || log.Open) return; bool cards = ask != null && ask.kind == Ask.Cards, enough = cards && picked.Count > 0 && picked.Count >= ask.min;
            if (pile.Open) { if (choosing && pile.HoldUid >= 0) { if (Clock.Now >= pressFrom && Confirms && !Summons(ask) && For(pile.HoldUid) is var mine && mine.Count > 0) { rig.UsePalm(); Fetch(mine[0]); } return; } if (enough) { rig.UsePalm(); Send(picked.ToArray()); } else if (!choosing && lastPile >= 0 && Clock.Now - lastPileAt < .35f) { rig.UsePalm(); Use(lastPile); } return; } if (enough) { rig.UsePalm(); Send(picked.ToArray()); return; } if (Hunts) return;
            var c = Subject(true); bool can = c && For(c.rec.uid).Count > 0; if (cards && can) { rig.UsePalm(); Pick(c, true); return; } if (Reacts && sure == null && can) { if (Clock.Now < pressFrom) return; rig.UsePalm(); if (Twice(c.rec.uid, Fresh(c, true))) Use(c.rec.uid); return; } if (sure != null && (sureUse || !Straight(c, true))) { Sure(); return; } if (c && !cards && (can || MyTurn || Reads || c == lastRead)) { if (can || MyTurn) rig.UsePalm(); Use(c.rec.uid); }      // who only points somewhere and holds the empty palm up in the turn of the other one bluffs
        }
        void Sure() { if (sure == null || Clock.Now < pressFrom) return; rig.UsePalm(); var s = sure; sure = null; s(); }
        /// <summary>The palm was turned up with a hand card between the fingers. Bare hands aim less surely than a controller, so they have one way less: an answer to the opponent out of the hand is only laid on the disk, never started by the palm (decided by the user). The palm still says yes to the question itself. In the own turn it starts a monster's effect, as laying that down would be a summon; close to the disk the monster is meant to be laid there face-down.</summary>
        void PalmHeld()
        {
            if (over || over_ || late.HasValue || paid.Count > 0 || Draws) return; if (ask == null) return; if (ask.kind == Ask.Chain) { if (sure != null) Sure(); else { rig.UsePalm(); Refuse(Txt.Of(For(held.uid).Count > 0 ? "lay.disk" : "no.act")); } return; }
            if (Both) { if (!byA && Vector3.Distance(rig.RightPinchPos, arm.Point(Zone.Monster, 2)) > .35f) { rig.UsePalm(); Switch_(true); } return; }      // the palm only switches it on: turning the hand back to lay the card down must not undo it
            if (For(held.uid).Any(k => ask.options[k].act == Act.Activate) && HeldDef?.IsMonster == true && Vector3.Distance(rig.RightPinchPos, arm.Point(Zone.Monster, 2)) > .35f) { rig.UsePalm(); UseHeld(); }
        }
        int later = -1; float laterUntil;
        /// <summary>Use this card now: its effect, or what else it can do on the field. If that is not possible the player is told so, they were not told before.</summary>
        void Use(int uid)
        {
            if (over || !board.cards.TryGetValue(uid, out var r)) return; bool own = (r.OnField ? r.ctrl : r.owner) == me; var l = For(uid).Where(i => ask.options[i].act != Act.Attack && (ask.options[i].act != Act.SpecialSummon || r.OnField)).ToList(); if (!own && l.Count == 0) return;
            if (ask == null && MyTurn && !serious && board.turn > 0) { later = uid; laterUntil = Clock.Now + 6; Hurry(); Sfx.Play("tap", rig.RightTip); rig.Buzz(.3f); return; }      // the pictures are not through yet: as soon as they are
            if (ask == null || l.Count == 0 || !Free && ask.kind != Ask.Chain) { Tell(Free && For(uid).Any(i => ask.options[i].act == Act.SpecialSummon) ? "lay.disk" : "no.act"); return; } if (l.Count == 1 && (ask.options[l[0]].act == Act.Activate || !r.OnField || ask.options[l[0]].act == Act.Flip && Reads && taken && taken.rec.uid == uid)) { Go(l[0]); return; }      // a face-down monster in the hand can only be turned up: nothing to ask
            // turning a monster into another position, or several things at once: a small slip asks, so that nothing happens by mistake
            var keys = l.OrderByDescending(i => ask.options[i].act == Act.Activate).Select(i => (Label(ask.options[i]), Look.Blue, (Action)(() => Go(i)))).ToList(); keys.Add((Txt.Of("not"), Look.Slate, () => { ClosePanel(); if (ask != null && !Free) ShowAsk(); })); Slip(Txt.Name(Library.Get(r.id)), "", keys.Count > 2, keys); sureUse = true;
        }
        void Go(int i) { if (reading != null) { readHome = true; reading.Rim(null); } if (pile.Open) ClosePile(); rig.Buzz(.7f, .06f); Send(i); }
        /// <summary>Why this does not work, at the one place for words to the player.</summary>
        void Tell(string key) { Fx.Note(Txt.Of(key), Look.Coral); Sfx.Play("negate", rig.RightTip); rig.Buzz(.6f, .12f); }
        /// <summary>The player means this card: a target, or a card that is asked for.</summary>
        void Choose(int uid)
        {
            if (uid < 0) return; var l = For(uid); if (l.Count > 0 && ask.kind == Ask.Cards) Toggle(l[0]);
        }
        /// <summary>
        /// Looking at a card, choosing it and confirming the choice are three things, the same for every question about cards, wherever they lie: field, hand, graveyard, deck, extra deck.
        /// Held it is only read. A short press marks it, and until the end another one can be marked instead. Only A (bare hands: palm up) or the key for it sends the answer.
        /// </summary>
        bool Confirms => ask != null && ask.kind == Ask.Cards && ask.key != "attack" && ask.key != "hold"; /// <summary>As many are marked as the question wants at least.</summary>
        bool Filled => Confirms && picked.Count >= ask.min && (picked.Count > 0 || ask.max > 1);
        /// <summary>An effect looks for cards on the field.</summary>
        bool Aims => ask != null && ask.kind == Ask.Cards && (ask.key == "target" || ask.key == "equip" || ask.key == "destroy" || ask.key.StartsWith("do")) && ask.options.Count > 0 && ask.options.All(o => o.uid >= 0 && board.cards.TryGetValue(o.uid, out var r) && r.OnField && field.Of(o.uid));
        void Toggle(int i)
        {
            if (Summons(ask)) { Tell("lay.disk"); return; }      // it is summoned by being laid down, never by a key
            if (Confirms)
            {
                if (ask.max == 1) { picked.Clear(); picked.Add(i); } else if (!picked.Remove(i)) { if (picked.Count >= ask.max) return; picked.Add(i); } Sfx.Play("target", rig.RightTip); rig.Buzz(.5f, .05f); Marks(); ShowAsk(); return;
            }
            Send(i);
        }
        /// <summary>A card was carried to its place on the disk with the own hand, or A was pressed with the card in the hand: nobody does that by mistake, so with the last one the answer is given and nothing is asked again.</summary>
        void Give(int i) { if (!Confirms) { Send(i); return; } if (!picked.Contains(i)) { if (ask.max == 1) picked.Clear(); if (picked.Count < ask.max) picked.Add(i); } if (picked.Count == ask.max) { Send(picked.ToArray()); return; } Marks(); ShowAsk(); }
        static string Label(AskOption o) => o.act == Act.Activate && !string.IsNullOrEmpty(o.text) ? Which(o.text) : Txt.Of("a." + o.act);
        /// <summary>One of several effects of a card: its own words, or its number if it has none.</summary>
        static string Which(string t) => t[0] == '@' ? Label(t) : Txt.Of("effectn", t);
        /// <summary>A line of a card or of the rules, by its number. %ls in it stands for a card, that is the one the question is about.</summary>
        static string Line(string desc, int card = 0) { string s = ulong.TryParse(desc, out ulong d) ? RuleData.Now.Text(d, Txt.German) : ""; return s.Contains("%") ? System.Text.RegularExpressions.Regex.Replace(s, "\\[?%l?[sdu]\\]?", card != 0 ? Txt.Name(Library.Get(card)) : "") : s; }

        void ClosePanel() { panel?.Dispose(); panel = null; sure = nope = null; sureUse = false; }
        Panel NewPanel(string title, Vector2 size) => Stand(() => new Panel(title, size));
        /// <summary>Nothing opens before the face: questions stand at the side of the playing hand, a little below the eyes, and stay there while one looks around.</summary>
        Panel Stand(Func<Panel> make) { var p = panel != null && panel.root ? new Pose(panel.root.position, panel.root.rotation) : (Pose?)null; ClosePanel(); panel = make(); gliding = false; var at = p ?? Beside(); panel.At(at.position, at.rotation); return panel; }
        bool gliding, sureUse; Action sure, nope; float pressFrom; int alerted;      // what the keys for yes and no do while a slip is open
        Pose Beside() { if (Cockpit.On && panel != null) return Cockpit.Seat(panel.size); var e = rig.Cam.transform; var f = Vector3.ProjectOnPlane(e.forward, Vector3.up); var p = e.position + Quaternion.Euler(0, Settings.Now.leftHanded ? -34 : 34, 0) * (f.sqrMagnitude < .001f ? Vector3.forward : f.normalized) * .52f + Vector3.down * .17f; return new Pose(p, Quaternion.LookRotation(p - e.position)); }
        /// <summary>It comes along only when the player has walked on or turned away, never while they look at it.</summary>
        void Follow()
        {
            if (panel == null || !panel.root) return; if (Cockpit.On) { var s = Beside(); panel.At(s.position, s.rotation); return; } var e = rig.Cam.transform; var d = panel.root.position - e.position; float a = Vector3.SignedAngle(Vector3.ProjectOnPlane(e.forward, Vector3.up), Vector3.ProjectOnPlane(d, Vector3.up), Vector3.up) * (Settings.Now.leftHanded ? -1 : 1); if (d.magnitude > .85f || d.magnitude < .25f || a > 72 || a < -40) gliding = true; if (!gliding) return;
            var to = Beside(); float k = 1 - Mathf.Exp(-Clock.Delta * 6); panel.At(Vector3.Lerp(panel.root.position, to.position, k), Quaternion.Slerp(panel.root.rotation, to.rotation, k)); if (Vector3.Distance(panel.root.position, to.position) < .015f) gliding = false;
        }
        /// <summary>A small slip with one line and a few small keys. tall: the keys stand below each other.</summary>
        void Slip(string title, string line, bool tall, List<(string text, Color color, Action act)> keys)
        {
            const float w = .23f, kh = .03f, gap = .006f; int n = keys.Count, rows = n == 0 ? 0 : tall ? n : 1; float h = .034f + (line == "" ? 0 : .015f) + rows * (kh + gap) + .004f; var p = Stand(() => Panel.Slip(new Vector2(w, h)));
            p.Text(-w / 2 + .012f, h / 2 - .018f, w - .024f, .022f, .0142f, title, Look.Paper, TextAlignmentOptions.Left).fontStyle = FontStyles.Bold; if (line != "") p.Text(-w / 2 + .012f, h / 2 - .036f, w - .024f, .014f, .0098f, line, Look.Dim, TextAlignmentOptions.Left);
            var b = new List<PokeButton>(); float kw = tall ? w - .024f : (w - .024f - (n - 1) * .008f) / Mathf.Max(1, n); for (int i = 0; i < n; i++) { var k = keys[i]; b.Add(p.Key(tall ? 0 : -w / 2 + .012f + kw / 2 + i * (kw + .008f), -h / 2 + .008f + kh / 2 + (tall ? (n - 1 - i) * (kh + gap) : 0), kw, kh, k.text, k.color, k.act, .0125f)); }
            Alert(); ByKeys(b, keys);
        }
        /// <summary>A new question: a sound, and for a moment A and B do nothing. What was pressed before one could see it does not answer it.</summary>
        void Alert()
        {
            if (ask == null || Free) { pressFrom = Clock.Now; return; } if (!Rests()) return; Sfx.Play("target", panel.root.position); rig.Buzz(.4f, .06f);
        }
        bool Rests() { if (ask == null || alerted == ask.nr) return false; alerted = ask.nr; pressFrom = Clock.Now + .25f; return true; }
        /// <summary>Every slip can be answered with the two keys alone (bare hands: palm up, thumb on middle finger for a moment). A single answer: B when it leads back (slate), otherwise A. Two answers: A is the first, B the second. More than two: A takes the marked one, B goes down one line, and after the last one begins at the top or goes on to "beyond".</summary>
        void ByKeys(List<PokeButton> b, List<(string text, Color color, Action act)> e, Action beyond = null)
        {
            if (e.Count == 0) return; if (e.Count == 1 && beyond == null) { bool yes = e[0].color != Look.Slate; b[0].label.text = Keyed(e[0].text, yes); if (yes) sure = e[0].act; else nope = e[0].act; return; }
            if (e.Count == 2 && beyond == null) { for (int i = 0; i < 2; i++) b[i].label.text = Keyed(e[i].text, i == 0); sure = e[0].act; nope = e[1].act; return; }
            void On(int m) { for (int i = 0; i < e.Count; i++) { b[i].label.text = i == m ? Keyed(e[i].text, true) : e[i].text; b[i].SetColor(i == m ? Look.Green : e[i].color); } sure = e[m].act; nope = () => { if (m + 1 == e.Count && beyond != null) beyond(); else On((m + 1) % e.Count); }; } On(0);
        }
        string Title(AskMsg q)
        {
            if (q.key == "text") return Line(q.arg, q.sourceId) is string line && line != "" ? line : Txt.Of("q.pick", q.min);
            if (q.key == "target" && Txt.Has("aim." + q.arg)) return Txt.Of(q.max > 1 ? "aim.many" : "aim.one", Txt.Of("aim." + q.arg)) + (q.max > 1 ? $"  ({picked.Count}/{q.max})" : ""); string k = "q." + q.key, told = q.kind == Ask.Cards ? Txt.Wanted(q.key, q.arg, q.min, q.max, q.options.Count) : null, s = told != null ? told : Txt.Has(k) ? Txt.Of(k) : q.max > 1 && q.max != q.min ? Txt.Of("q.pickmany", q.min, Mathf.Min(q.max, q.options.Count)) : Txt.Of("q.pick", q.min); if (q.max > 1 && q.kind == Ask.Cards && Txt.Has(k)) s += $"  ({picked.Count}/{(q.max >= q.options.Count ? q.min + "+" : q.max.ToString())})"; return s;
        }

        /// <summary>The word on a key that a button of the controller presses as well: that button stands behind it.</summary>
        string Keyed(string word, bool yes) => !rig.DiskByController ? word : $"{word} ({Letter(yes)})"; static string Letter(bool yes) => Settings.Now.leftHanded ? yes ? "X" : "Y" : yes ? "A" : "B";
        /// <summary>The disk changed to the other arm: what is open already names the buttons of the other hand from now on.</summary>
        void Letters()
        {
            if (lettered == Settings.Now.leftHanded) return; lettered = Settings.Now.leftHanded; foreach (var b in PokeButton.All) if (b.root && b.label) foreach (bool yes in new[] { true, false }) { string old = lettered ? yes ? " (A)" : " (B)" : yes ? " (X)" : " (Y)", s = b.label.text; if (s.EndsWith(old)) { b.label.text = s.Substring(0, s.Length - old.Length) + $" ({Letter(yes)})"; break; } }
        }
        bool lettered = Settings.Now.leftHanded;
        void ShowAsk()
        {
            var q = ask; if (q == null) return; string src = q.sourceId != 0 ? Txt.Name(Library.Get(q.sourceId)) : "";
            switch (q.kind)
            {
                case Ask.Idle: case Ask.Battle: ClosePanel(); break;
                case Ask.YesNo: { bool d = q.key == "defense"; Slip(Title(q), src, false, new List<(string, Color, Action)> { (Txt.Of(d ? "defense.1" : "yes"), d ? Look.Blue : Look.Green, () => Send(d ? 1 : 0)), (Txt.Of(d ? "defense.0" : "no"), d ? Look.Blue : Look.Slate, () => Send(d ? 0 : 1)) }); break; }
                case Ask.Chain when q.key != "hold":
                    {
                        int pass = q.options.FindIndex(o => o.act == Act.Pass); var can = Enumerable.Range(0, q.options.Count).Where(i => i != pass).ToList(); (string, Color, Action) no = (Txt.Of("no"), Look.Slate, () => Send(pass)); string Named(int i) => string.IsNullOrEmpty(q.options[i].text) ? Txt.Name(Library.Get(q.options[i].id)) : Which(q.options[i].text);
                        // an own effect that wants to begin has a name; for an answer to the opponent the player finds the card alone
                        if (q.key == "trigger" && can.Count == 1) { Slip(Title(q), Named(can[0]), false, new List<(string, Color, Action)> { (Txt.Of("yes"), Look.Green, () => Send(can[0])), no }); }
                        else if (q.key == "trigger") { if (can.Count > 6) { Grid(q, src); break; } var keys = can.Select(i => (Named(i), Look.Blue, (Action)(() => Send(i)))).ToList(); keys.Add(no); Slip(Title(q), src, true, keys); }
                        else Slip(Title(q), src, false, new List<(string, Color, Action)> { no });
                        break;
                    }
                case Ask.Option: case Ask.Number:
                    {
                        if (q.options.Count <= 3) { Slip(Title(q), src, true, q.options.Select((o, i) => (Label(o.text), Look.Blue, (Action)(() => Send(i)))).ToList()); break; } int n = q.options.Count, col = n > 10 ? 3 : n > 4 ? 2 : 1, rows = Mathf.CeilToInt(n / (float)col), max = 7; bool pages = rows > max; int per = max * col, show = Mathf.Min(n, pages ? per : n); int r = Mathf.Min(rows, max); float w = col == 1 ? .28f : col * .165f + .02f;
                        var p = NewPanel(Title(q), new Vector2(w, .09f + r * .046f + (pages ? .05f : 0) + (src != "" ? .02f : 0))); float top = p.size.y / 2 - .075f; if (src != "") { p.Text(-w / 2 + .02f, top + .008f, w - .04f, .02f, .013f, src, Look.Dim); top -= .022f; }
                        var b = new List<PokeButton>(); var e = new List<(string, Color, Action)>(); for (int k = 0; k < show && page * per + k < n; k++) { int i = page * per + k; e.Add((Label(q.options[i].text), Look.Blue, () => Send(i))); b.Add(p.Key((k % col - (col - 1) / 2f) * .165f, top - k / col * .046f, col == 1 ? .25f : .158f, .041f, e[k].Item1, Look.Blue, e[k].Item3, .0125f)); }
                        Action next = () => { page = (page + 1) % Mathf.CeilToInt(n / (float)per); ShowAsk(); }; Alert(); ByKeys(b, e, pages ? next : null); if (pages) p.Key(0, -p.size.y / 2 + .03f, .12f, .04f, $"{page + 1} / {Mathf.CeilToInt(n / (float)per)}", Look.Slate, next); break;
                    }
                default: if (q.key == "attack") { ClosePanel(); Unframe(); }      // no window: the target is pointed at
                    else if (q.key == "hold") { ClosePanel(); int nr_ = q.nr; Fx.Tell(Txt.Of("pause"), Look.Gold, Fx.Small, 1, () => ask != null && ask.nr == nr_); } else if (InHand(q)) AtHand(q, src); else if (InPiles(q) && !flat) Choosing(q, src); else if (InReach(q) && !flat) Pointing(q, src); else Grid(q, src); break;
            }
        }
        /// <summary>"card:id" stands for the name of that card, "@number" for a line of a card or of the rules, "zone:side:row:place" for a place on the field.</summary>
        /// <summary>What was decided, as told by the rules: several parts stand beside each other.</summary>
        public static string Word(string t) => string.Join(", ", t.Split('|').Where(x => x != "").Select(x => x.StartsWith("level:") ? Txt.Of("level.n", x.Substring(6)) : Label(x)));
        static string Label(string t)
        {
            if (t.StartsWith("card:") && int.TryParse(t.Substring(5), out int id)) return Txt.Name(Library.Get(id)); if (t[0] == '@') return Line(t.Substring(1)); if (!t.StartsWith("zone:")) return Txt.Of(t);
            var z = t.Split(':'); return (z[1] == "1" ? Txt.Of("foe") + ": " : "") + (z[3] == "5" ? Txt.Of("Field") : Txt.Of(z[2] == "0" ? "zone.mon" : "zone.sp", int.Parse(z[3]) + 1));
        }
        /// <summary>The key that leaves a question without a (further) card, always on B.</summary>
        (string, Color, Action) Leave(AskMsg q) => (Txt.Of(q.arg == "done" ? "done" : "back"), Look.Slate, () => Send()); /// <summary>What was marked is let go again.</summary>
        (string, Color, Action) Undo => (Txt.Of("back"), Look.Slate, () => { picked.Clear(); if (Summons(ask)) Unlay(false); Marks(); ShowAsk(); });
        HandFrame frame; bool Framed => frame != null && ask != null && frame.nr == ask.nr;
        /// <summary>Every card of this question is in the own hand: then the hand itself is the place to answer.</summary>
        bool InHand(AskMsg q) => q != null && q.kind == Ask.Cards && q.options.Count > 0 && !hand.hidden && q.options.All(o => o.uid >= 0 && hand.items.Any(i => i.uid == o.uid));
        void AtHand(AskMsg q, string src)
        {
            ClosePanel(); Unframe(); var keys = new List<(string, Color, Action)>(); if (Filled) { keys.Add((Keyed(Txt.Of("confirm"), true), Look.Green, () => Send(picked.ToArray()))); if (picked.Count > 0) { var u = Undo; u.Item1 = Keyed(u.Item1, false); keys.Add(u); } } else if (q.cancel) { var k = Leave(q); k.Item1 = Keyed(k.Item1, false); keys.Add(k); }
            frame = new HandFrame(q.nr, Title(q), src, keys); if (picked.Count == 0) { Sfx.Play("target", hand.Middle); rig.Buzz(.4f, .05f); } Rests();
        }
        void Unframe() { frame?.Dispose(); frame = null; }
        /// <summary>choosing: the arc shows the cards of a question. flat: the player wants to see them all at once instead.</summary>
        bool choosing, flat, marked; /// <summary>A confirms: the card in the middle is marked already, or no other one can be added.</summary>
        bool Settles => Filled && (PickedUid(pile.MiddleUid) || ask.max > 1 && picked.Count >= ask.max || For(pile.MiddleUid).Count == 0);
        bool InPiles(AskMsg q) => Summons(q) && !InHand(q) || q != null && q.kind == Ask.Cards && q.options.Count > 0 && q.options.All(o => o.uid >= 0 && o.id != 0 && (!board.cards.TryGetValue(o.uid, out var r) || r.loc == Loc.Grave || r.loc == Loc.Banish || r.loc == Loc.Deck || r.loc == Loc.Extra));
        /// <summary>Every card of the question lies on the field, in the own hand or in an open pile: it is pointed at, no window shows it a second time.</summary>
        bool InReach(AskMsg q) => q != null && q.kind == Ask.Cards && q.options.Any(o => o.uid >= 0) && q.options.All(o => o.uid < 0 || board.cards.TryGetValue(o.uid, out var r) && (r.OnField ? field.Of(o.uid) : r.loc == Loc.Hand ? hand.items.Any(i => i.uid == o.uid) : r.loc == Loc.Grave || r.loc == Loc.Banish));
        void Pointing(AskMsg q, string src)
        {
            var where = q.options.Where(o => o.uid >= 0).Select(o => board.cards[o.uid]).Select(r => ((r.OnField ? r.ctrl : r.owner) == me ? "" : Txt.Of("foe") + ": ") + Place(r)).Distinct().ToList(); var keys = new List<(string, Color, Action)>(); for (int k = 0; k < q.options.Count; k++) { int i = k; if (q.options[i].uid < 0) keys.Add((Label(q.options[i]), Look.Blue, () => Send(i))); }
            bool sure_ = Aims, enough = picked.Count > 0 && Filled; if (enough) { keys.Clear(); keys.Add((Txt.Of("confirm"), Look.Green, () => Send(picked.ToArray()))); keys.Add(Undo); } else if (q.cancel) keys.Add(Leave(q)); string how = !sure_ ? string.Join(", ", where) : rig.Beam.HasValue ? enough ? "" : Txt.Of("aim.pick") : Txt.Of(enough ? "aim.hand" : "aim.pinch"); Slip(Title(q), src == "" || how == "" ? src + how : src + "  ·  " + how, keys.Count > 3, keys);
        }
        /// <summary>Cards out of a graveyard, the deck …: they rise as an arc, a swipe leafs through them, a tap or A marks the one in the middle, A on the marked one confirms.</summary>
        void Choosing(AskMsg q, string src)
        {
            if (held != null) { Grid(q, src); return; }
            var all = q.options.Where((_, i) => !Summons(q) || !picked.Contains(i)).Select(o => board.cards.TryGetValue(o.uid, out var r) && r.id != 0 ? r : new Rec { uid = o.uid, id = o.id, loc = Loc.Deck, owner = (byte)me, ctrl = (byte)me, equip = -1 }).ToList(); var one = all[0]; bool mine = one.owner == me; int foes = all.Count(r => r.owner != me);
            var from = mine ? arm.Point(one.loc == Loc.Extra ? Zone.Extra : one.loc == Loc.Deck ? Zone.Deck : Zone.Grave) : foeArm != null && foeArm.root.gameObject.activeInHierarchy ? foeArm.Point(Zone.Grave) : foeHead().position + Vector3.down * .3f;
            string where = string.Join(" + ", all.GroupBy(r => (r.loc, r.owner)).Select(g => (g.Key.owner == me ? "" : Txt.Of("foe") + ": ") + Place(g.First()) + " (" + g.Count() + ")")); var keys = new List<(string, Color, Action)>();
            marked = Filled; if (marked) keys.Add((Keyed(Txt.Of("confirm"), true), Look.Green, () => Send(picked.ToArray()))); if (picked.Count > 0) { var u = Undo; u.Item1 = Keyed(u.Item1, false); keys.Add(u); } else if (q.cancel) { var k = Leave(q); k.Item1 = Keyed(k.Item1, false); keys.Add(k); } if (all.Count > 5) keys.Add((Txt.Of("pile.flat"), Look.Slate, () => { flat = true; ClosePile(); ShowAsk(); }));
            ClosePanel(); EndRead(); Rests(); hand.pale = true; choosing = true; pile.Show(one.loc, -1, all, Title(q), (src == "" ? "" : src + "  ·  ") + where, from, uid => PickedUid(uid) ? Look.Coral : (Color?)null, q.nr, keys.ToArray());
        }
        /// <summary>Cards to choose from, ten at a time. What lies on the field can also be pointed at.</summary>
        void Grid(AskMsg q, string src)
        {
            var l = Enumerable.Range(0, q.options.Count).Where(i => q.options[i].uid >= 0).ToList(); int per = 10, n = l.Count, pages = Mathf.Max(1, Mathf.CeilToInt(n / (float)per)); page %= pages; int here = Mathf.Min(per, n - page * per), col = Mathf.Min(5, Mathf.Max(here, 1)), rows = Mathf.CeilToInt(here / (float)col); if (pages > 1) { col = 5; rows = 2; }
            const float cw = .062f, ch = cw * CardObj.Ratio; var rest = Enumerable.Range(0, q.options.Count).Where(i => q.options[i].uid < 0).ToList(); bool foot = rest.Count > 0 || q.cancel || pages > 1 || q.kind == Ask.Cards; float w = Mathf.Max(.36f, col * (cw + .012f) + .04f), h = .075f + rows * (ch + .03f) + (foot ? .055f : 0) + (src != "" ? .02f : 0);
            var p = NewPanel(Title(q), new Vector2(w, h)); float top = h / 2 - .065f; if (src != "") { p.Text(-w / 2 + .02f, top + .004f, w - .04f, .02f, .013f, src, Look.Dim); top -= .02f; }
            for (int k = 0; k < here; k++)
            {
                int i = l[page * per + k]; var o = q.options[i]; float x = (k % col - (col - 1) / 2f) * (cw + .012f), y = top - ch / 2 - .004f - k / col * (ch + .03f); var key = p.Key(x, y, cw + .006f, ch + .006f, "", picked.Contains(i) ? Look.Coral : Look.Slate, () => { if (Summons(q)) { flat = false; ShowAsk(); if (pile.Open) pile.Seek(o.uid); } else if (q.kind == Ask.Cards) Toggle(i); else Send(i); });
                Look.Picture(key, o.id != 0 ? CardFace.Get(o.id) : CardFace.Back, new Vector2(cw, ch)); string where = ""; if (board.cards.TryGetValue(o.uid, out var rec)) where = (rec.OnField ? rec.ctrl : rec.owner) == me ? Place(rec) : Txt.Of("foe") + ": " + Place(rec); if (o.act == Act.Activate && o.text != "") where = Which(o.text);
                p.Text(x - cw / 2, y - ch / 2 - .012f, cw, .016f, .0085f, where, Look.Dim, TextAlignmentOptions.Center);
            }
            Alert(); if (!foot) return; float fy = -h / 2 + .032f, fx = w / 2 - .06f; if (pages > 1) p.Key(-w / 2 + .055f, fy, .08f, .04f, $"{page + 1} / {pages}", Look.Slate, () => { page = (page + 1) % pages; ShowAsk(); });
            foreach (int i in rest) { bool no = q.options[i].act == Act.Pass; Action go = () => Send(i); p.Key(fx, fy, .1f, .042f, no ? Keyed(Txt.Of("no"), false) : Label(q.options[i]), no ? Look.Slate : Look.Blue, go, .013f); if (no) nope = go; fx -= .11f; }
            if (Filled) p.Key(fx, fy, .1f, .042f, Keyed(Txt.Of("confirm"), true), Look.Green, () => Send(picked.ToArray())); else if (q.cancel && q.kind == Ask.Cards) { var (word, color, go) = Leave(q); p.Key(fx, fy, .1f, .042f, Keyed(word, false), color, go); }
        }
        static string Place(Rec r) => Txt.Of(r.loc == Loc.Hand ? "hand" : r.loc == Loc.Deck ? "deck" : r.loc == Loc.Grave ? "grave" : r.loc == Loc.Banish ? "banished" : r.loc == Loc.Extra ? "extra" : "field");

        // ------------------------------------------------------------------ reading: a light image of the card appears in the hand, a band of light shows where it comes from
        Tether band; Vector3 bandAt; float bandWide;
        CardObj reading; FieldCard taken; bool readStays, readHome, byPinch; Vector3 touched; float readIn; Vector3 readFrom; Quaternion readGrip; float readSize; FieldCard lastAim, maybe; float lastAimAt, maybeAt, grown = 1; /// <summary>A card in the hand is as large as one on the disk and grows with it.</summary>
        float HandWidth => ArmDevice.CardSize.x * arm.Scale; /// <summary>A card held up to be read is always this wide times 1.6 or more, however small the disk is.</summary>
        const float ReadWidth = .074f;
        /// <summary>Where a card in the playing hand is, and how large: as large as it is near the disk, larger in the free hand, largest before the face.</summary>
        Vector3 Carry(CardObj c, Vector3 tip, Vector3 eye, Quaternion h)
        {
            var cam = rig.Cam.transform; var l = arm.Local(tip); bool atDisk = c != reading && Mathf.Abs(l.x) < .28f && l.y > -.08f && l.y < .24f && Mathf.Abs(l.z) < .12f; float face = Mathf.InverseLerp(.66f, .42f, Vector3.Distance(eye, tip)) * Mathf.InverseLerp(48, 30, Vector3.Angle(cam.forward, tip - eye));
            grown = Mathf.Lerp(grown, atDisk ? 1 : ((c == reading ? 1.6f : 1.9f) + .9f * face) * ReadWidth / HandWidth, 1 - Mathf.Exp(-Clock.Delta * 9)); c.root.localScale = Vector3.one * HandWidth * grown; return c != reading && pin is Vector3 k ? tip - h * k * (HandWidth * grown) : tip + h * Vector3.up * (HandWidth * grown * CardObj.Ratio * .5f + .005f);
        }
        /// <summary>In the moment it is taken a card stands straight before the player, easy to read. This is how it then sits in the hand; from here on it is as if it was glued to it.</summary>
        Quaternion Gripped()
        {
            var eye = rig.Cam.transform.position; var tip = rig.RightPinchPos; var q = Quaternion.LookRotation(tip - eye); q = Quaternion.LookRotation(tip + q * Vector3.up * (ReadWidth * 1.8f * CardObj.Ratio * .5f) - eye); return Quaternion.Inverse(rig.Hand) * q;
        }
        /// <summary>
        /// The same for a card that is fetched from the field. The hand is then often low beside the body while it points at the ground, and seen from the eyes "up" would lead to the side: lifted to the face the card would lie across.
        /// So the lower the hand is, the more the top of the card points ahead, away from the body. Lifted up it then stands straight, no matter how the card or monster lies on the field.
        /// </summary>
        Quaternion Fetched()
        {
            var cam = rig.Cam.transform; var eye = cam.position; var ahead = Vector3.Cross(cam.right, Vector3.up).normalized;
            Quaternion To(Vector3 at) { var d = (at - eye).normalized; float down = Mathf.Clamp(-d.y, -1, 1); return Quaternion.LookRotation(d, ahead * down + Vector3.up * Mathf.Sqrt(1 - down * down)); }
            var tip = rig.RightPinchPos; return Quaternion.Inverse(rig.Hand) * To(tip + To(tip) * Vector3.up * (ReadWidth * 1.8f * CardObj.Ratio * .5f));
        }
        /// <summary>A controller is followed to the millimetre in the same picture; only a bare hand trembles and is calmed a little.</summary>
        float Glue => rig.Beam.HasValue ? 1 : 1 - Mathf.Exp(-Clock.Delta * 30);
        /// <summary>A card of the history: it comes into the hand as long as the trigger is held, or as long as a bare fingertip stays on the line.</summary>
        public void ReadHere(int id) { if (id != 0 && Library.Get(id) != null && held == null) Read(id, rig.RightTip + Vector3.down * .05f, HandWidth, !rig.RightPinch); byPinch = reading != null; }
        void Read(int id, Vector3 from, float size, bool stays)
        {
            EndRead(); byPinch = false; reading = new CardObj(null, size, id, true) { Dissolve = 1 }; reading.EdgeColor(Look.Mint * 1.6f); reading.root.position = readFrom = from; readGrip = Fetched(); reading.root.rotation = rig.Hand * readGrip; readSize = size; readIn = 0; readStays = stays; touched = rig.RightTip; readHome = false; grown = 1.6f * ReadWidth / HandWidth; Sfx.Play("draw", from); Tether.Waves(from, rig.Cam.transform.position, Look.Mint, HandWidth * 1.6f); rig.Buzz(.5f, .04f);
        }
        /// <summary>Face-down cards on the field were mixed. What was known of them is over, also for a card that is just being read.</summary>
        IEnumerator Mixed(Frame f)
        {
            var seats = f.text.Substring(4).Split(',').Select(int.Parse).ToList(); var l = field.cards.Values.Where(c => c && !c.dying && c.rec.ctrl == f.player && c.rec.loc == (Loc)f.n && seats.Contains(c.rec.seq)).ToList(); if (l.Count == 0) { Refresh(); yield break; }
            foreach (var c in l) if (!c.Settled) yield return c.Settle(); if (f.player != me && l.Contains(taken)) EndRead(); if (l.Contains(lastRead)) lastRead = null; var mid = l.Aggregate(Vector3.zero, (s, c) => s + field.Spot(f.player, c.rec.loc, c.rec.seq)) / l.Count;
            Sfx.Play("whoosh", l[0].Ground); foreach (var c in l) if (c) c.StartCoroutine(c.Gather(mid)); yield return new WaitForSeconds(.42f); Refresh(); foreach (var c in l) if (c && !c.dying) c.Place(false); yield return new WaitForSeconds(.6f);
        }
        void EndRead() { reading?.Dispose(); reading = null; maybe = null; taken = null; band?.Dispose(); band = null; }
        /// <summary>From the field into the hand. The card or the monster itself stays where it is.</summary>
        void Take(FieldCard c, bool pinch) { Read(c.rec.id, rig.RightPinchPos + rig.Cam.transform.up * (HandWidth * .8f * CardObj.Ratio), HandWidth * .7f, false); byPinch = pinch; taken = c; tookAt = Clock.Now; wasRead = c.rec.uid; band = new Tether(Look.Mint); bandAt = c.Ground; bandWide = c.Span; Sfx.Play("magic", c.Ground); }
        /// <summary>Pointing at an open card or a monster and gripping: its card appears in the hand. Opened, the hand lets it go again.</summary>
        void Reading(Transform cam)
        {
            var target = aim ? aim : !rig.Beam.HasValue && lastAim && Clock.Now - lastAimAt < .4f ? lastAim : null;      // a bare hand that closes does not point any more
            if (rig.RightGrabDown && reading == null && held == null && pulled == null && !AtPull && !pile.Open && hand.hover == null && target && !target.dying)
            {
                maybe = null; if (target.rec.id == 0) Tell("read.no"); else if (Fights(target)) Tell("by.disk"); else Take(target, false);
            }
            // bare hands: a pinch may be the beginning of a grip, so it waits for a blink
            if (maybe && Clock.Now - maybeAt > .12f) { var m = maybe; maybe = null; if (reading == null && held == null && !rig.RightGrab) { Press(m); } }
            if (reading == null) return; if (Reads && taken) { lastRead = taken; lastReadAt = Clock.Now; } if (over && !ended_) { EndRead(); return; } if (!readHome && (readStays ? !rig.RightTracked || Vector3.Distance(rig.RightTip, touched) > .06f : !rig.RightGrab && !(byPinch && rig.RightPinch))) { readHome = true; reading.Rim(null); Tether.Waves(reading.root.position, cam.position, Look.Mint, HandWidth); Sfx.Play("draw", reading.root.position); }
            readIn = Mathf.MoveTowards(readIn, readHome ? 0 : 1, Clock.Delta / .28f); float e = Fx.Ease(readIn); var turn = rig.Hand * readGrip; var p = Carry(reading, rig.RightPinchPos, cam.position, turn); float glue = readIn >= 1 ? Glue : 1;
            reading.root.SetPositionAndRotation(Vector3.Lerp(reading.root.position, p, glue), Quaternion.Slerp(reading.root.rotation, turn, glue)); reading.root.localScale = Vector3.one * Mathf.Lerp(readSize, HandWidth * grown, e); reading.Dissolve = 1 - e; if (readIn >= 1) reading.Rim(taken || band != null ? Look.Mint : (Color?)null); if (band != null) { if (taken && !taken.dying) { bandAt = taken.Ground; bandWide = taken.Span; } band.Tick(bandAt, reading.root.position - reading.root.up * (HandWidth * grown * CardObj.Ratio * .5f), bandWide, e, cam.position); } if (readHome && readIn <= 0) EndRead();
        }

        // ------------------------------------------------------------------ hands
        int optUid = -1, opt, place = -1; List<int> opts = new List<int>(); TextMeshPro optText; bool stuck, over_, hadLocal; float lowFor; Vector3 lastLocal; HandView.Item laid; float laidAt; (Zone z, int i) spot; float ringAt;
        static int Rank(Act a) => a switch { Act.Summon => 0, Act.Attack => 0, Act.SpecialSummon => 1, Act.Activate => 2, Act.Flip => 3, Act.ToAtk => 4, Act.ToDef => 4, Act.SetMonster => 5, Act.SetSpell => 5, _ => 3 };
        /// <summary>
        /// What the card can do. A card in the hand comes up open and stays that way until the player turns it over, even if it can only be set: nothing is decided for them. So there is always an open side
        /// and a face-down one; a side with which nothing is possible has the option -1.
        /// Laid down just like that a monster is Normal Summoned; sweeping it over own monsters makes them its tributes. A monster that can Special Summon itself without an activation does that by being laid down, in attack or, held across, in defence. Can it be Normal Summoned or Set as well, that comes first, and A with the card in the hand switches to the Special Summon and back (byA): only the player sees that, the opponent learns of it when the card lies on the disk. An effect that has to be activated is never started by laying the monster down (UseHeld).
        /// </summary>
        void Means(int uid)
        {
            bool same = uid == optUid, side = same && opt < sides.Count && sides[opt], down = same && opt < downs.Count && downs[opt]; Act? was = same ? meant : null; optUid = uid; var l = For(uid).OrderBy(i => Rank(ask.options[i].act)).ToList(); var all = new List<(int o, bool side, bool down)>(); Reset(); int rare = Free ? l.FindIndex(i => ask.options[i].act == Act.SpecialSummon) : -1; bool mine_ = held != null && held.uid == uid; if (ask != null) called = mine_ && rare >= 0 && (Draws || byA || !l.Any(i => ask.options[i].act == Act.SetMonster || ask.options[i].act == Act.Summon));
            if (mine_ && Brings) { int n = ask.options[l[0]].n; called = n == 0; if (called) { all.Add((l[0], false, false)); all.Add((l[0], true, false)); } else all.Add((l[0], n == 2, n == 4)); }
            else if (called && rare >= 0) { all.Add((l[rare], false, false)); all.Add((l[rare], true, false)); }
            else if (Draws && held.uid == uid) all.Add((-1, false, false));
            else if (held != null && held.uid == uid && (ask == null || ask.kind != Ask.Cards))
            {
                foreach (int i in l) { var o = ask.options[i]; if (!(Free && (o.act == Act.SpecialSummon || o.act == Act.Activate && HeldDef?.IsMonster == true))) all.Add((i, false, o.act == Act.SetMonster || o.act == Act.SetSpell)); }
                if (!all.Any(x => !x.down) && HeldDef?.IsTrap != true) all.Insert(0, (-1, false, false)); if (!all.Any(x => x.down)) all.Add((-1, false, true)); var ups = all.Where(x => !x.down).ToList(); var backs = all.Where(x => x.down); bool lies = backs.Any(x => x.o >= 0) || Free && l.Any(i => ask.options[i].act == Act.SetMonster && Pays(ask.options[i]));
                all = (lies ? ups.Take(1).Concat(backs).Concat(ups.Skip(1)) : ups.Concat(backs)).ToList();      // turned once: face-down, if that is possible at all
            }
            else all.AddRange(l.Select(i => (i, false, false)));
            opts = all.Select(x => x.o).ToList(); sides.Clear(); sides.AddRange(all.Select(x => x.side)); downs.Clear(); downs.AddRange(all.Select(x => x.down));
            opt = Mathf.Max(0, Enumerable.Range(0, all.Count).Where(k => all[k].down == down).OrderBy(k => (was.HasValue && all[k].o >= 0 && ask.options[all[k].o].act == was ? 0 : 2) + (all[k].side == side ? 0 : 1)).DefaultIfEmpty(0).First()); Meant();
        }
        readonly List<bool> downs = new List<bool>(); /// <summary>called: laid down now it is a Special Summon, so it is always open, turned over or across it comes in defence. byA: the player has switched to that with A, although it could be Normal Summoned too. settled: over the disk the hand has come to rest, from then on the card lies as it lies.</summary>
        bool called, tipped, byA, settled; float calm, overAt; Quaternion lastTurn;
        Act? meant; void Meant() => meant = ask != null && opt < opts.Count && opts[opt] >= 0 ? ask.options[opts[opt]].act : (Act?)null;
        /// <summary>
        /// The card is free in the hand like a real one: whatever the hand does, the card does the same, by the same angle and round the same axis. Nothing turns it to the eyes again.
        /// </summary>
        Quaternion InHand() => rig.Hand * grip;
        /// <summary>
        /// How the card is held when it comes over the disk decides how it lies there: with its back up it is set, across it is a Special Summon in defence. A hand that is still turning when it arrives may finish its turn, a third of a second at most. From then on only the place can be chosen; turning the hand changes nothing until the card
        /// has been lifted off again. Away from the disk it is open as long as the player sees its face, close to the disk as long as its back is the side that lies on it: a card carried over from the side without turning the wrist stays what it was. Across is only a turn of the card in its own plane. If a card can do several things open, turning it over and back brings the next one.
        /// </summary>
        void Twist(Quaternion h, Vector3 tip, Vector3 eye)
        {
            if (opts.Count < 2) return;      // it can only lie one way, a trap face-down: that is how it snaps onto the disk
            int back = downs.IndexOf(true); bool lone = Lone(back); if (late.HasValue || over_ && settled && (!lone || Down)) return; var disk = arm.Rot(Zone.Grave); Vector3 look = (tip - eye).normalized, into = disk * Vector3.forward; float near = Vector3.Dot(look, into) > 0 ? Mathf.InverseLerp(.5f, .2f, Vector3.Distance(tip, arm.Point(Zone.Monster, 2))) : 0; var face = h * Vector3.forward; float open = Mathf.Lerp(Vector3.Dot(face, look), Vector3.Dot(face, into), near);
            bool down = back >= 0 && open < (Down ? .15f : -.1f);
            if (called)
            {
                // it cannot be set, so it is always open: turned over or held across it comes in defence
                if (opts.Count != 2 || !sides[1]) return; tipped = open < (tipped ? .15f : -.1f); int lies_ = tipped || Crossed(h, look, face) ? 1 : 0; if (lies_ != opt) { opt = lies_; Turned(); } return;
            }
            if (lone)
            {
                // nothing to choose between: turned is turned, seen from the player or from the disk or against how it was refused, and it stays that until the face is clearly shown again
                // or until it is held again about as it was taken: whoever grips flat never shows it clearly, but turned back is turned back
                float seen = Vector3.Dot(face, look); var lies = Quaternion.Inverse(disk) * face; if (shownAs == null) shownAs = lies; bool again = seen > .1f && (Vector3.Angle(lies, shownAs.Value) < 35 || refusedAs is Vector3 r0 && Vector3.Angle(lies, r0) < 45); if (over_ && refusedAs == null) refusedAs = lies; float off = refusedAs is Vector3 was0 ? Vector3.Angle(lies, was0) : 0;
                down = Mathf.Min(seen, open) < -.1f || off > 70 && seen < .6f || Down && !(again || seen > .35f && open > .35f);
            }
            if (down != Down)
            {
                if (down) { openAct = meant; opt = back; } else { var l = Opens(); int was = l.FindIndex(k => ActOf(k) == openAct); if (l.Count > 0) opt = l[unseen ? Mathf.Max(0, was) : (was + 1) % l.Count]; } Turned(unseen); if (!down) unseen = false;
            }
            int mate = Down || opt >= opts.Count ? -1 : Enumerable.Range(0, opts.Count).Where(k => !downs[k] && sides[k] && opts[k] == opts[opt]).DefaultIfEmpty(-1).First(); if (mate < 0) return; bool across = Crossed(h, look, face);
            int to = across ? mate : Enumerable.Range(0, opts.Count).First(n => !downs[n] && !sides[n] && opts[n] == opts[mate]); if (to != opt) { opt = to; Turned(); }
        }
        /// <summary>The card is held across: half way between upright and lying.</summary>
        bool Crossed(Quaternion h, Vector3 look, Vector3 face) { var straight = Vector3.ProjectOnPlane(Vector3.up + Vector3.ProjectOnPlane(look, Vector3.up).normalized * .35f, face); float a = Vector3.Angle(h * Vector3.up, straight); return Mathf.Min(a, 180 - a) > (sides[opt] ? 38 : 48); }
        /// <summary>A spell or trap that can only be set right now. Then turning it over is no choice between two things, so it also counts over the disk.</summary>
        bool Lone(int back) => back >= 0 && HeldDef is CardDef d && !d.IsMonster && (ask == null ? d.IsTrap : opts[back] >= 0 && !Enumerable.Range(0, opts.Count).Any(k => !downs[k] && opts[k] >= 0)); Vector3? refusedAs, shownAs;
        Quaternion grip; float snap; Pose snapAt, takenAt; float snapWide; bool lands, round; Act? openAct; Act? ActOf(int k) => ask != null && opts[k] >= 0 ? ask.options[opts[k]].act : (Act?)null;
        /// <summary>What the card can do open, upright.</summary>
        List<int> Opens() => Enumerable.Range(0, opts.Count).Where(k => !downs[k] && !sides[k]).ToList();
        void Turned(bool quiet = false) { Meant(); if (PayOption < 0) Reset(); else at = -1; refused = ""; if (held == null) Marks(); if (quiet) return; Sfx.Play("place", held != null ? rig.RightTip : (Vector3?)null); rig.Buzz(.4f, .04f); }
        CardDef HeldDef => held == null ? null : Library.Get(board.cards.TryGetValue(held.uid, out var r) && r.id != 0 ? r.id : held == lifted ? liftedId : 0);
        Act Mode => ask != null && opt < opts.Count && opts[opt] >= 0 ? ask.options[opts[opt]].act : Act.Pass; Act Chosen => ask != null && Now >= 0 && Now < ask.options.Count ? ask.options[Now].act : Act.Pass; bool Down => held != null && opt < downs.Count && downs[opt]; bool Side => held != null && (Down ? HeldDef?.IsMonster == true : opt < sides.Count && sides[opt]);
        /// <summary>Only when somebody tries to lay a card on the disk and it does not work: why.</summary>
        string refused = ""; float refusedUntil; void Refuse(string why = null) { refused = why ?? Reason(); refusedUntil = Clock.Now + 2.4f; if (refused != "") Fx.Note(refused, Look.Coral, 2.4f); Sfx.Play("negate", rig.RightTip); rig.Buzz(.6f, .12f); }
        string Reason()
        {
            if (ask == null) return Txt.Of(!MyTurn ? "no.turn" : serious ? "foe.acts" : Draws ? "cant" : "no.turned"); int pay = PayOption; if (Draws) return Txt.Of(pay >= 0 ? "no.material" : !MyTurn ? "no.turn" : ask.kind == Ask.Battle ? "no.main" : "cant");
            if (pay >= 0 || opt < opts.Count && opts[opt] >= 0) return Txt.Of(fits.Count == 0 ? "no.place" : fits.All(f => f.pay >= 0) ? "no.pay" : "cant"); var l = For(held.uid); if (!Free && l.Count == 0) return Txt.Of(ask.kind == Ask.Chain ? "no.act" : MyTurn ? "cant" : "no.turn");
            if (Free && l.Count > 0 && HeldDef?.IsMonster == true && l.All(i => ask.options[i].act == Act.Activate)) return Txt.Of("use.first"); if (l.Any(i => (ask.options[i].act == Act.SetMonster || ask.options[i].act == Act.SetSpell) != Down)) return Txt.Of("no.turned"); if (ask.kind == Ask.Battle) return Txt.Of("no.main"); if (ask.kind != Ask.Idle || !(HeldDef is CardDef d)) return Txt.Of("cant");
            if (d.IsMonster && normalTurn == board.turn) return Txt.Of("no.second"); if (d.IsMonster && d.level > 4 && !d.Is(Sub.Ritual)) return Txt.Of("no.tribute"); var row = Row; return Txt.Of((row == Zone.Monster || row == Zone.Spell) && Enumerable.Range(0, 5).All(i => Taken(row, i)) ? "no.place" : "cant");
        }
        int normalTurn = -1;

        // ------------------------------------------------------------------ where the held card may go
        /// <summary>One place: o = the option of the question, pay = the own monster there would be tributed, otherwise -1.</summary>
        struct Fit { public Zone z; public int i, o, pay; }
        readonly List<Fit> fits = new List<Fit>(); readonly List<int> paid = new List<int>(); readonly List<bool> sides = new List<bool>(); int at = -1;
        static bool Pays(AskOption o) => (o.act == Act.Summon || o.act == Act.SetMonster) && o.text.IndexOf('|') > 0;
        static (int full, int most, Dictionary<int, int> worth) Offer(string s) { var a = s.Split('|'); var n = a[0].Split(','); return (int.Parse(n[0]), int.Parse(n[1]), a[1].Split(',').Select(x => x.Split(':')).ToDictionary(x => int.Parse(x[0]), x => int.Parse(x[1]))); }
        void Reset() { bool some = paid.Count > 0; paid.Clear(); at = -1; if (some) Marks(); }
        /// <summary>The option that tributes belong to: summon, or set if the card is turned.</summary>
        int PayOption { get { if (held == null || !Free || opt >= opts.Count) return -1; if (Draws) return For(held.uid).Where(i => ask.options[i].act == Act.SpecialSummon && ask.options[i].text.StartsWith("=")).DefaultIfEmpty(-1).First(); var a = Mode; if (sides[opt] || called) return -1; var want = a == Act.Pass || a == Act.SpecialSummon ? Down ? Act.SetMonster : Act.Summon : a; return For(held.uid).Where(i => ask.options[i].act == want && Pays(ask.options[i])).DefaultIfEmpty(-1).First(); } }
        /// <summary>What would happen if the card were laid down now.</summary>
        int Now => opt >= opts.Count ? -1 : held == null ? opts[opt] : over_ && at >= 0 && at < fits.Count ? fits[at].o : paid.Count > 0 && PayOption is int p && p >= 0 ? p : opts[opt];
        bool Taken(Zone z, int i) { var l = z == Zone.Monster ? Loc.Mon : Loc.Sp; if (z == Zone.Field) i = 5; return board.cards.Values.Any(r => r.ctrl == me && r.loc == l && r.seq == i && !field.Paid.Contains(r.uid)) || z == Zone.Monster && comes.Any(c => c.Value.seat == i && c.Key != held?.uid); }
        bool Enough { get { int p = PayOption; if (p < 0 || paid.Count == 0) return false; if (Draws) return Sets(p).Any(Same_); var (full, _, worth) = Offer(ask.options[p].text); return paid.Sum(u => worth.TryGetValue(u, out int w) ? w : 0) >= full; } }
        /// <summary>
        /// The tributes after the card has touched one more monster, null if that changes nothing. The first monster the card was laid on is locked until the card is lifted off the disk: with one tribute every other one is passed over,
        /// with two every further one becomes the second, with three the third. So every combination can be reached in one stroke, by where it begins and which way it goes, and every free place too (decided by the user, 2026-12-31).
        /// </summary>
        List<int> With(int uid)
        {
            int p = PayOption; if (p < 0 || paid.Contains(uid)) return null; if (Draws) return Touch(p, uid); var (full, most, worth) = Offer(ask.options[p].text); if (!worth.ContainsKey(uid)) return null; int Sum(List<int> l) => l.Sum(u => worth.TryGetValue(u, out int w) ? w : 0);
            var next = paid.ToList(); while (next.Count > 1 && Sum(next) >= most) next.RemoveAt(next.Count - 1); if (Sum(next) >= most) return null; next.Add(uid); return Sum(paid) >= full && Sum(next) < full ? null : next;
        }
        // ------------------------------------------------------------------ a monster of the extra deck in the hand
        /// <summary>
        /// A card taken out of the own extra deck is held like one of the hand: the extra deck closes, and swept over the own monsters it takes them as its material. Which ones belong together the rules have said before (Sets). Only what was touched counts,
        /// what does not fit is passed over (Touch). Laid down it comes the way it is held. Let go anywhere else, or if it does not work, the extra deck is open again at the same card.
        /// </summary>
        HandView.Item lifted, rests; Loc liftedFrom, restsFrom; int liftedId; bool brought; bool Draws => held != null && held == lifted && !brought;
        bool Lifted(int uid, Pose from)
        {
            if (over || held != null || pulled != null || waitDraw || !board.cards.TryGetValue(uid, out var r)) return false; var l = For(uid); bool bring = Summons(ask) && l.Count > 0 && !PickedUid(uid); int id = r.id != 0 ? r.id : bring ? ask.options[l[0]].id : 0;
            bool extra = pile.Kind == Loc.Extra && pile.Player == me, own = Free && !r.OnField && l.Any(i => ask.options[i].act == Act.SpecialSummon); if (id == 0 || !bring && (choosing || ask != null && ask.kind == Ask.Cards || !extra && !own)) return false;
            ClosePile(!bring); brought = bring; liftedFrom = r.loc; liftedId = id; lifted = new HandView.Item { uid = uid, card = new CardObj(null, HandWidth, id), pos = from.position, rot = from.rotation }; lifted.card.root.SetPositionAndRotation(from.position, from.rotation); Hold(lifted); Hurry(); return true;
        }
        // ------------------------------------------------------------------ a monster that an effect summons
        /// <summary>
        /// The chosen card is going to be summoned. Then there is nothing to confirm: wherever it lies, graveyard, deck, extra deck, banished or in the hand, it is taken into the hand, the pile disappears and it can be read; let go it is back and another one can be taken;
        /// laid on an own monster zone it is chosen, with its place and the way it lies. The same with controllers and bare hands. Keys and the palm only confirm cards that go elsewhere, like into the hand.
        /// </summary>
        bool Summons(AskMsg q) => q != null && q.kind == Ask.Cards && (q.key == "doSummon" || q.key == "target" && q.arg == "Summon") && q.options.Count > 0 && q.options.All(o => o.uid >= 0 && board.cards.TryGetValue(o.uid, out var r) && !r.OnField);
        /// <summary>Such a card is in the hand right now.</summary>
        bool Brings => held != null && Summons(ask) && For(held.uid).Count > 0;
        /// <summary>What was laid for that since the last free moment: the place, and across or not; unknown where the text of the card says how it comes.</summary>
        readonly Dictionary<int, (int seat, bool? def)> comes = new Dictionary<int, (int, bool?)>();
        /// <summary>The cards themselves. They lie on the disk and move with it until the rules have them on the field, or until it is clear that they do not come.</summary>
        class Lying { public HandView.Item item; public Loc from; public int seat; public bool down, side, round, own; } readonly List<Lying> lying = new List<Lying>();
        void Bring(int seat, int k)
        {
            var i = held; bool own = i != lifted; var x = new Lying { item = i, own = own, from = own ? Loc.Hand : liftedFrom, seat = seat, down = Down, side = Side, round = round }; comes[i.uid] = (seat, ask.options[k].n == 0 ? Side : (bool?)null); if (!own) lifted = null; PutBack(); i.held = true; lying.Add(x); Lie(x); Sfx.Play("place", i.card.root.position); rig.Buzz(.8f, .06f); Give(k);
        }
        void Lie(Lying x) { var p = arm.Rest(Zone.Monster, x.seat, x.down, x.side, out float wide); if (x.round) p.rotation *= Quaternion.Euler(0, 0, 180); x.item.card.root.localScale = Vector3.one * wide; x.item.card.root.SetPositionAndRotation(p.position, p.rotation); }
        void Up(Lying x) { if (!x.own) x.item.card.Dispose(); else if (hand.items.Contains(x.item)) { x.item.pos = x.item.card.root.position; x.item.rot = x.item.card.root.rotation; x.item.held = false; } }
        void Lyings() { for (int n = lying.Count - 1; n >= 0; n--) { var x = lying[n]; if (over || ask != null && Free || x.own && !hand.items.Contains(x.item) || !board.cards.TryGetValue(x.item.uid, out var r) || r.loc != x.from) { lying.RemoveAt(n); Up(x); } else Lie(x); } }
        /// <summary>All of them are taken up again.</summary>
        void Unlay(bool all = true) { foreach (var x in lying.Where(x => all || For(x.item.uid).Count > 0).ToList()) { Up(x); lying.Remove(x); comes.Remove(x.item.uid); } if (all) comes.Clear(); }
        // ------------------------------------------------------------------ a card that goes into the hand
        class InTheHand { public int uid; public CardObj card; public bool grab, open, sure; public Vector3 at; public Quaternion rot; public float since; } InTheHand fetched;
        /// <summary>The card that is held out of the pile is confirmed. If it goes into the hand, it simply stays between the fingers: no way back to the pile and then over to the other cards.</summary>
        void Fetch(int k)
        {
            var q = ask; var c = pile.Hold; var o = q.options[k]; if (c == null || o.id == 0 || !(q.key == "doToHand" || q.key == "target" && q.arg == "ToHand")) { Give(k); return; }
            var p = c.root.position; var r = c.root.rotation; float w = c.root.lossyScale.x; bool grab = pile.HoldGrab; Give(k); if (ReferenceEquals(ask, q)) return;
            fetched?.card.Dispose(); var back = Quaternion.Inverse(rig.Hand); fetched = new InTheHand { uid = o.uid, card = new CardObj(null, w, o.id, true), grab = grab, sure = q.key == "doToHand", at = back * (p - rig.RightPinchPos), rot = back * r, since = Clock.Now }; fetched.card.root.SetPositionAndRotation(p, r);
        }
        void Fetching()
        {
            var f = fetched; if (f == null) return; var t = f.card.root; if (!(f.grab ? rig.RightGrab : rig.RightPinch) || !rig.RightTracked) f.open = true; if (!f.open) t.SetPositionAndRotation(rig.RightPinchPos + rig.Hand * f.at, rig.Hand * f.rot); void Gone() { f.card.Dispose(); fetched = null; }
            if (hand.items.Find(i => i.uid == f.uid) is HandView.Item it)
            {
                it.pos = t.position; it.rot = t.rotation; it.card.root.SetPositionAndRotation(t.position, t.rotation); float w = t.lossyScale.x; Gone(); if (f.open || over || hidden || held != null || pulled != null || waitDraw || pile.Open || log.Open || reading != null) return;
                it.card.root.localScale = Vector3.one * w; Hold(it); byGrab = f.grab; grip = f.rot; grown = w / HandWidth; return;
            }
            if (over || waitDraw || hidden || ask != null && Free || f.open && (!f.sure || Clock.Now - f.since > 6)) Gone();
        }
        int[][] Sets(int p) => ask.options[p].text.Substring(1).Split(';').Select(s => s.Split(',').Select(int.Parse).ToArray()).ToArray();
        bool Same_(int[] s) => s.Length == paid.Count && s.All(paid.Contains);
        /// <summary>
        /// The material after the card has touched one more monster, null if that changes nothing. As with tributes what came first stays: a monster that can belong to what is already chosen is taken along, one that cannot is passed over.
        /// Is the material complete, the last one gives way to the monster touched now, if it is complete again with it: from the tuner outwards the last level 4 counts, from outside in the first one.
        /// </summary>
        List<int> Touch(int p, int uid)
        {
            var sets = Sets(p); var t = paid.Append(uid).ToList(); if (paid.Contains(uid)) return null; if (sets.Any(s => t.All(s.Contains))) return t; if (!Enough || paid.Count < 2) return null; var rest = paid.ToList();      // the first one stays here too
            do { rest.RemoveAt(rest.Count - 1); t = rest.Append(uid).ToList(); if (sets.Any(s => s.Length == t.Count && t.All(s.Contains))) return t; } while (rest.Count > 1); return null;
        }
        /// <summary>It was let go before the pictures were through: over a monster that one counts, and if there is only one group at all, it is that.</summary>
        void Early_(int seat)
        {
            int p = PayOption; if (p < 0) return; var sets = Sets(p); int u = board.cards.Values.Where(r => r.ctrl == me && r.loc == Loc.Mon && r.seq == seat).Select(r => r.uid).DefaultIfEmpty(-1).First(); if (With(u) is List<int> l) { paid.Clear(); paid.AddRange(l); }
            if (!Enough && sets.Length == 1) { paid.Clear(); paid.AddRange(sets[0]); } Marks(); Places_();
        }
        /// <summary>Laid on the disk it stays there until the rules have it on the field, or until it does not come after all.</summary>
        void Resting() { Lyings(); if (rests != null && (over || ask != null && Free || !board.cards.TryGetValue(rests.uid, out var r) || r.loc != restsFrom)) { rests.card.Dispose(); rests = null; } }
        /// <summary>The card can also come without any tribute, laid straight on a free place.</summary>
        bool Direct { get { int m = opt < opts.Count ? opts[opt] : -1; if (m < 0 || ask == null) return false; var x = ask.options[m]; if (Draws && PayOption >= 0) return false; return x.act == Act.SpecialSummon || !Pays(x) || x.n == 0; } }
        void Places_()
        {
            fits.Clear(); if (held == null) return; var row = Row; void Add(Zone z, int i, int o, int pay = -1) => fits.Add(new Fit { z = z, i = i, o = o, pay = pay }); void Empty(Zone z, int o) { for (int i = 0; i < 5; i++) if (!Taken(z, i)) Add(z, i, o); }
            int mode = opt < opts.Count ? opts[opt] : -1, p = PayOption; bool enough = false; if (ask == null) { if (HeldDef is CardDef d && !d.IsMonster && !d.IsSpell && !Down) return; if (Draws) for (int i = 0; i < 5; i++) Add(row, i, -1); else if (row == Zone.Monster || row == Zone.Spell) Empty(row, -1); else Add(row, 0, -1); return; }
            if (mode < 0 && p < 0) return; if (row != Zone.Monster && row != Zone.Spell) { Add(row, 0, mode); return; } if (row == Zone.Spell) { Empty(row, mode); return; }
                        if (p >= 0)
            {
                enough = Enough; foreach (int u in Draws ? Sets(p).SelectMany(s => s).Distinct() : Offer(ask.options[p].text).worth.Keys) if (With(u) != null && board.cards.TryGetValue(u, out var r) && r.ctrl == me && r.loc == Loc.Mon) Add(Zone.Monster, r.seq, p, u);
                if (enough) { foreach (int u in paid) if (board.cards.TryGetValue(u, out var r)) Add(Zone.Monster, r.seq, p); Empty(Zone.Monster, p); }      // on one of the tributes or on a free place
            }
            if (!enough && Direct) { Empty(Zone.Monster, mode); if (fits.Count == 0) for (int i = 0; i < 5; i++) Add(Zone.Monster, i, mode); }      // no room yet: its own cost makes some
        }
        /// <summary>Tributes are chosen, and the card is over an own monster that is none and cannot become one: no place for it, neither there nor on the next free one.</summary>
        bool Passed(Vector3 q)
        {
            if (paid.Count == 0 || PayOption < 0) return false; int seat = Enumerable.Range(0, 5).OrderBy(i => Mathf.Abs(arm.Local(arm.Point(Zone.Monster, i)).x - q.x)).First();
            return Taken(Zone.Monster, seat) && !fits.Any(f => f.z == Zone.Monster && f.i == seat);
        }
        /// <summary>The place nearest to the hand. A monster is only tributed if the card is really over it.</summary>
        int Near(Vector3 q)
        {
            if (Passed(q)) return -1; int best = -1; float least = 99; for (int k = 0; k < fits.Count; k++)
            {
                var f = fits[k]; bool row = f.z == Zone.Monster || f.z == Zone.Spell; float x = arm.Local(arm.Point(f.z, f.i)).x, d = !row ? 0 : Mathf.Abs(x - q.x); if (f.pay >= 0 && d > .024f) continue; if (d < least) { least = d; best = k; }
            }
            return best;
        }
        /// <summary>A place for a card that is not laid down by hand: near the wanted seat, otherwise near the middle.</summary>
        int Free1(int seat = -1) { int s = seat < 0 ? 2 : seat; return Enumerable.Range(0, fits.Count).Where(k => fits[k].pay < 0).OrderBy(k => Mathf.Abs(fits[k].i - s)).DefaultIfEmpty(-1).First(); }
        /// <summary>The held card touches an own monster: it is noted as a tribute, at once and as long as the card stays over the disk. q: where the card is, on the disk.</summary>
        void Pay(int uid, Vector3 q) { var l = With(uid); if (l == null) return; paid.Clear(); paid.AddRange(l); Sfx.Play("target", rig.RightTip); rig.Buzz(.7f, .07f); Marks(); Places_(); at = Near(q); if (at >= 0) spot = (fits[at].z, fits[at].i); ringAt = 0; }
        /// <summary>The card has left the air over the disk: nothing is given any more. It is still in the hand and may try again.</summary>
        void Off() { over_ = false; at = -1; if (paid.Count == 0) return; Reset(); Places_(); Sfx.Play("tap", rig.RightTip); rig.Buzz(.3f, .04f); }
        /// <summary>Laid down on the disk. False: a tribute is missing, or it does not work like this.</summary>
        bool Drop()
        {
            if (at < 0 || at >= fits.Count) { Refuse(over_ && Enough ? Txt.Of("no.here") : null); return false; }
            var f = fits[at]; if (f.pay >= 0) { Pay(f.pay, arm.Local(rig.RightPinchPos)); if (!Enough) { Refuse(); return false; } } spot = (f.z, f.i); Lay(f.i, f.o); return true;
        }

        /// <summary>What the hand has already decided: the questions of the rules that follow are answered by it, no window opens.</summary>
        class Plan { public int uid; public bool def, extra; public List<int> paid; } Plan plan;
        bool Planned(AskMsg q)
        {
            if (q.kind == Ask.Idle || q.kind == Ask.Battle) comes.Clear();
            if (q.kind == Ask.YesNo && (q.key == "defense" || q.key == "faceup") && comes.TryGetValue(q.source, out var way) && way.def is bool across) { ask = q; Send(across == (q.key == "defense") ? 0 : 1); return true; }
            if (plan == null) return false; if (q.kind == Ask.Idle || q.kind == Ask.Battle) { plan = null; return false; } if (q.source != plan.uid) return false; int a = -1;
            if (q.key == "defense") a = plan.def ? 0 : 1; else if (q.key == "tributes") a = q.options.FindIndex(o => o.text == plan.paid.Count.ToString());
            else if (plan.extra && q.kind == Ask.Cards)
            {
                // its material, in whatever order the rules want it; anything beyond that is asked
                int n = plan.paid.FindIndex(u => q.options.Any(o => o.uid == u)); if (n >= 0) { int u = plan.paid[n]; plan.paid.RemoveAt(n); a = q.options.FindIndex(o => o.uid == u); }
            }
            else if (q.key == "tribute" && plan.paid.Count > 0) { int u = plan.paid[0]; plan.paid.RemoveAt(0); a = q.options.FindIndex(o => o.uid == u); }
            if (a < 0) return false; ask = q; Send(a); return true;
        }
        /// <summary>The card lies on the field in the same moment in which it is laid on the disk. The real one takes its place as soon as the rules have it there.</summary>
        CardObj early; int earlyUid = -1; void EndEarly() { early?.Dispose(); early = null; earlyUid = -1; }
        void Early(int uid, int id, Zone z, int i, bool down, bool side)
        {
            EndEarly(); if (z != Zone.Monster && z != Zone.Spell && z != Zone.Field || i < 0 || Taken(z, i)) return; bool mon = z == Zone.Monster; var turn = field.root.rotation * Quaternion.Euler(0, me == 0 ? 0 : 180, 0);
            early = new CardObj(null, .3f * field.unit, down ? 0 : id); earlyUid = uid; early.root.SetPositionAndRotation(field.root.TransformPoint(field.Spot(me, mon ? Loc.Mon : Loc.Sp, z == Zone.Field ? 5 : i)) + field.root.up * .015f, turn * (down ? Quaternion.LookRotation(Vector3.up, mon ? Vector3.right : Vector3.forward) : Quaternion.LookRotation(Vector3.down, side ? Vector3.right : Vector3.forward))); Sfx.Play("place", early.root.position);
        }
        public void LogKey() { if (!over || log.Open) { if (!log.Open && pile.Open) ClosePile(false); log.Toggle(rig.Cam.transform); Sfx.Play("draw"); Hide(false); } }
        /// <summary>A or X on the controllers: yes, or use the card that is in the hand or pointed at.</summary>
        public void YesKey() { if (over) { if (ended_ && rig.TapBegan >= pressFrom) Settle(true); return; } if (stage_ != Pick_.None) { Choose_(); return; } if ((sure != null || ask != null && ask.kind == Ask.Cards && ask.key != "attack") && rig.TapBegan < pressFrom || Reacts && rig.TapBegan < pressFrom) return; if (held != null && (sure == null || For(held.uid).Count > 0)) UseHeld(); else if (waitDraw) return; else if (ask == null && !pile.Open && !Subject(false)) Hurry(); else TakeKey(); }
        /// <summary>B closes what is only looked at: the log, graveyards, banished cards, the extra deck. A pile that belongs to a question stays, there B is the answer (NoKey).</summary>
        public bool Shut()
        {
            if (log.Open) { LogKey(); rig.Buzz(.3f, .04f); return true; } if (!pile.Open || choosing) return false; ClosePile(); Sfx.Play("draw"); rig.Buzz(.3f, .04f); return true;
        }
        /// <summary>B or Y on the controllers, thumb on middle finger for a moment with bare hands: no, or the next line, to what the open slip asks; cards that were only marked are let go again first.</summary>
        public void NoKey()
        {
            if (over) { if (ended_ && rig.TapBegan >= pressFrom) Settle(false); return; } if (stage_ != Pick_.None) { Unchoose(true); return; } if (waitDraw || log.Open) return; if (nope != null) { if (rig.TapBegan < pressFrom) return; var n = nope; nope = null; rig.Buzz(.3f, .04f); n(); return; }
            if (ask == null || ask.kind != Ask.Cards || ask.key == "attack" || rig.TapBegan < pressFrom) return; if (picked.Count > 0) { picked.Clear(); if (Summons(ask)) Unlay(false); Marks(); ShowAsk(); } else if (ask.cancel) { rig.Buzz(.3f, .04f); Send(); }
        }

        /// <summary>The card sticks to the hand, held or not, until it is laid down or put back.</summary>
        void PutBack() { late = null; if (held == null) return; var i = held; held = null; bool gone = i == lifted; lifted = null; stuck = called = byA = false; i.held = false; i.card.Sharp(false); i.pos = i.card.root.position; i.rot = i.card.root.rotation; Means(-1); arm.Light(null); over_ = false; Marks(); if (gone) i.card.Dispose();      // the outline belongs to the card in the hand, back in the row all look alike
            Runner.After(.25f, () => { if (held == null && !pulling) PokeButton.Blocked = false; }); }
        /// <summary>The held card is laid down here.</summary>
        void Lay(int seat, int o = -1)
        {
            if (serious && ask == null) { Refuse(Txt.Of("foe.acts")); return; } if (ask == null && MyTurn && !over && !MayWait) { PutBack(); return; }      // only looked at: the duel has not begun, or the next card is still to be drawn
            if (MayWait) { late = seat; Hurry(); Sfx.Play("tap", rig.RightTip); rig.Buzz(.4f); return; }      // the pictures are not through yet: it is laid as soon as they are
            int k = o >= 0 || opt >= opts.Count ? o : opts[opt]; if (k < 0 || ask == null) { Refuse(); return; } if (Brings) { Bring(seat, k); return; } var i = held; var act = ask.options[k].act; bool down = act == Act.SetMonster || act == Act.SetSpell, side = act == Act.SetMonster || act == Act.SpecialSummon && sides[opt]; var z = spot.z; int n = spot.i, id = board.cards.TryGetValue(i.uid, out var rec) ? rec.id : 0; bool pays = k == PayOption, extra = Draws; if (extra) lifted = null;
            plan = act == Act.Summon || act == Act.SetMonster || act == Act.SpecialSummon ? new Plan { uid = i.uid, def = side, extra = extra, paid = pays ? paid.ToList() : new List<int>() } : null; PutBack(); if (pays && plan != null && !extra) foreach (int u in plan.paid) { field.Paid.Add(u); if (field.Of(u) is FieldCard t && t) StartCoroutine(t.Leave(false)); } if (ask.kind != Ask.Cards && !extra) Early(i.uid, id, z, seat, down, side); Sfx.Play("place", i.pos); rig.Buzz(.8f, .06f); 
            if (ask.kind == Ask.Cards) { Give(k); return; } if (act == Act.Summon || act == Act.SetMonster) normalTurn = board.turn; if (extra) { rests?.card.Dispose(); rests = i; restsFrom = liftedFrom; } else { laid = i; laidAt = Time.time; } i.held = true; { var lies = arm.Rest(z == Zone.None ? Zone.Monster : z, n, down, side, out float wide); if (round) lies.rotation *= Quaternion.Euler(0, 0, 180); i.card.root.localScale = Vector3.one * wide; i.card.root.SetPositionAndRotation(lies.position, lies.rotation); } place = seat; Send(k);
        }
        Zone Row { get { if (Brings) return Zone.Monster; var d = HeldDef; if ((ask == null || opt >= opts.Count || opts[opt] < 0) && d != null) return d.IsMonster ? Zone.Monster : d.Is(Sub.Field) ? Zone.Field : Zone.Spell; switch (Mode) { case Act.Summon: case Act.SpecialSummon: case Act.SetMonster: return Zone.Monster; case Act.SetSpell: case Act.Activate: return d == null || d.IsMonster ? Zone.Grave : d.Is(Sub.Field) ? Zone.Field : Zone.Spell; default: return Zone.Grave; } } }
        /// <summary>Over the disk the card shows its place, left and right change it. Nothing is laid here, only letting go does that. True: the card is gone.</summary>
        bool OverDisk()
        {
            Places_(); if (at >= fits.Count) at = -1; var now = arm.Local(rig.RightPinchPos); if (!ArmDevice.Above(now)) wentOff = true; if (Leaving) { hadLocal = false; return false; } if (!hadLocal || Vector3.Distance(now, lastLocal) > .4f) { lastLocal = now; hadLocal = true; Off(); } var from = lastLocal; lastLocal = now; int steps = Mathf.Max(8, Mathf.CeilToInt(Vector3.Distance(from, now) / .01f));      // however fast it is swept, no monster is skipped
            for (int s = 1; s <= steps; s++)
            {
                var q = Vector3.Lerp(from, now, s / (float)steps); if (ArmDevice.Above(q, over_ ? .025f : 0)) { if (!over_) { over_ = true; at = -1; }
                    int n = Near(q); if (n != at) { at = n; if (n >= 0) { spot = (fits[n].z, fits[n].i); rig.Buzz(.2f); ringAt = 0; } } if (at >= 0 && fits[at].pay >= 0) Pay(fits[at].pay, q); continue;
                }
                if (over_) Off();
            }
            return false;
        }
        void Holding(Vector3 eye)
        {
            arm.Reach(held != null && Row == Zone.Field || laid != null && spot.z == Zone.Field);
            if (laid != null && (!hand.items.Contains(laid) || Time.time - laidAt > 1.5f && ask != null && Free)) { if (hand.items.Contains(laid)) { laid.pos = laid.card.root.position; laid.rot = laid.card.root.rotation; laid.held = false; Marks(); } laid = null; } Resting(); if (held != null && held == lifted && (!board.cards.TryGetValue(held.uid, out var mine_) || mine_.loc != liftedFrom || over || brought && !Brings)) PutBack();
            if (held == null) { hadLocal = false; OptionText(eye); return; } if (held != lifted && !hand.items.Contains(held)) { held = null; stuck = false; Means(-1); arm.Light(null); PokeButton.Blocked = false; return; }
            var i = held; var tip = rig.RightPinchPos; float dt = Time.deltaTime; var to = InHand(); calm = over_ && Quaternion.Angle(lastTurn, rig.Hand) < 60 * dt ? calm + dt : 0; lastTurn = rig.Hand; if (!over_) overAt = Clock.Now; settled = over_ && (settled || calm > .1f || Clock.Now - overAt > .3f); Twist(to, tip, eye); var pos = Carry(i.card, tip, eye, to);      // in the hand every card is turned the way the hand is; one that can only come open is turned up as it snaps onto the disk (Rest)
            // over a free place it lies there the way it was held. It goes there the shortest way: a card that lies across or on its face has no wrong end
            // as long as tributes are missing it cannot stay there, but it already lies on the disk the way it would come, and slides along it from monster to monster
            bool was = lands; var lie = spot; lands = over_ && at >= 0 && at < fits.Count && fits[at].pay < 0; if (!lands && over_ && ask != null && PayOption >= 0) { var on = arm.Local(tip); lie = (Zone.Monster, Enumerable.Range(0, 5).OrderBy(n => Mathf.Abs(arm.Local(arm.Point(Zone.Monster, n)).x - on.x)).First()); lands = true; }
            if (lands) { var old = snapAt; snapAt = arm.Rest(lie.Item1, lie.Item2, Down, Side, out snapWide); var other = snapAt.rotation * Quaternion.Euler(0, 0, 180); if (!was) round = (Down || Side) && Quaternion.Angle(to, other) < Quaternion.Angle(to, snapAt.rotation); if (round) snapAt.rotation = other; if (was) { float k = 1 - Mathf.Exp(-dt * 30); snapAt = new Pose(Vector3.Lerp(old.position, snapAt.position, k), Quaternion.Slerp(old.rotation, snapAt.rotation, k)); } }
            snap = Mathf.MoveTowards(snap, lands ? 1 : 0, dt * 7); if (snap > 0) { float s = Fx.Ease(snap); pos = Vector3.Lerp(pos, snapAt.position, s); to = Quaternion.Slerp(to, snapAt.rotation, s); i.card.root.localScale = Vector3.one * Mathf.Lerp(i.card.root.localScale.x, snapWide, s); }
            // out of the row it flies into the hand, then it is there
            float come = Fx.Ease(Mathf.Clamp01((Clock.Now - heldAt) / .16f)); if (come < 1) { pos = Vector3.Lerp(takenAt.position, pos, come); to = Quaternion.Slerp(takenAt.rotation, to, come); }
            float g = come < 1 ? 1 : Glue; i.card.root.SetPositionAndRotation(Vector3.Lerp(i.card.root.position, pos, g), Quaternion.Slerp(i.card.root.rotation, to, g)); if (OverDisk()) return; Shine(i); OptionText(eye);
            if (over_ && at >= 0 && at < fits.Count && fits[at].pay < 0 && Time.time > ringAt && (spot.z == Zone.Monster || spot.z == Zone.Spell)) { ringAt = Time.time + .7f; Fx.Ring(field.root.TransformPoint(field.Spot(me, spot.z == Zone.Monster ? Loc.Mon : Loc.Sp, spot.i)) + Vector3.up * .03f, .5f * field.unit, Look.Mint * 1.3f, .7f); }
            lowFor = !rig.Beam.HasValue && tip.y < eye.y - .8f ? lowFor + Time.deltaTime : 0; if (lowFor > .8f) { SlipBack(); return; }      // the hand hangs down: the card goes back
            if (late.HasValue && ask == null) return;
            // as long as the trigger is held the card is carried. Let go over the disk it is laid there, anywhere else it slips back. Only a card that was laid a little early stays in the hand
            if (!stuck)
            {
                if (byGrab ? rig.RightGrab : rig.RightPinch) return; bool far = Vector3.Distance(tip, grabbed) > .05f;
                if (over_ && far) LetGo(); else if (ask != null && ask.kind == Ask.Cards && !Brings && !byGrab && !offDeck && Clock.Now - heldAt < .3f && For(i.uid).Count > 0) { int n = For(i.uid)[0]; PutBack(); Toggle(n); } else SlipBack(); return;
            }
            if ((rig.RightPinchDown || byGrab && rig.RightGrabDown) && Clock.Now - heldAt > .15f) { if (over_) LetGo(); else SlipBack(); }
        }
        /// <summary>Laid on the disk. If that does not work the card slips back and the reason stays in the air for a moment, all tributes are free again; laid a little early, it waits.</summary>
        void LetGo() { bool sticks = stuck && !rig.Beam.HasValue; Drop(); if (held == null || sticks) return; if (late.HasValue) { stuck = true; return; } SlipBack(); }
        void SlipBack() { int u = Draws ? held.uid : -1; if (held != null && held == lifted && brought) { u = held.uid; PutBack(); if (over || hidden || log.Open) return; flat = false; ShowAsk(); if (pile.Open) pile.Seek(u); return; } bool pileOf = liftedFrom != Loc.Extra; PutBack(); if (u < 0 || over || hidden || log.Open || ask != null && ask.kind == Ask.Cards) return; Pile(pileOf ? liftedFrom : Loc.Extra, me); pile.Seek(u); }
        /// <summary>A with a card in the hand: its effect. A quick-play that answers the opponent goes to the field by itself then, or it is laid on the disk by hand: both ways are wanted. Every summon, and a spell or trap of the own turn, is laid on the disk.</summary>
        void UseHeld()
        {
            if (ask == null) { if (MyTurn && !serious) { Hurry(); Sfx.Play("tap", rig.RightTip); rig.Buzz(.3f); } else Refuse(Txt.Of("no.act")); return; } if (Brings) { Refuse(Txt.Of("lay.disk")); return; } if (Confirms && For(held.uid) is var asked && asked.Count > 0) { PutBack(); Give(asked[0]); return; } var can = For(held.uid).Where(k => ask.options[k].act == Act.Activate).ToList(); int i = can.Count > 0 ? can[0] : -1; bool chain = ask.kind == Ask.Chain; if (Both) { Switch_(!byA); return; } if (Free && i < 0 && !Draws && !called && HeldDef is CardDef own_ && Library.Calls(own_.id)) { Refuse(Txt.Of("no.special")); return; }
            if (i >= 0 && (chain || HeldDef?.IsMonster == true)) { int u = held.uid; PutBack(); if (can.Count > 1) Use(u); else Go(i); } else if (ask.kind != Ask.Cards) Refuse(Txt.Of(chain ? "no.act" : "lay.disk"));
        }
        /// <summary>This monster can be summoned either way right now.</summary>
        bool Both => held != null && Free && !Draws && For(held.uid) is var l && l.Any(k => ask.options[k].act == Act.SpecialSummon) && l.Any(k => ask.options[k].act == Act.Summon || ask.options[k].act == Act.SetMonster);
        /// <summary>From the Normal Summon to the Special Summon, or back. Nothing is sent, the opponent sees nothing of it.</summary>
        void Switch_(bool on) { byA = on; settled = tipped = false; Means(held.uid); Sfx.Play(on ? "target" : "tap", rig.RightTip); rig.Buzz(.5f, .06f); }
        static readonly Color Lamp = new Color(.14f, .50f, 1.15f), Offer_ = new Color(.95f, .40f, .06f), Taken_ = new Color(1.35f, .66f, .16f);
        /// <summary>Only now, with the card in the hand, the disk shows where it may go, by light alone; the card itself has no frame, except golden once the player has switched to the Special Summon. A monster of the extra deck is like any other, but only once it has been taken out.</summary>
        void Shine(HandView.Item i)
        {
            i.card.Rim(byA && called && !over_ ? Color.Lerp(Look.Gold, Color.white, Mathf.PingPong(Clock.Now * 1.6f, .6f)) : (Color?)null); if (ask == null || ask.kind == Ask.Cards && !Brings) { arm.Light(null); return; }
            // where it may be laid. As long as tributes or material are missing, orange around the monsters that can be taken, brighter around those that already carry the seal; then blue as for any other monster
            var free = fits.Where(f => f.pay < 0).ToList(); var l = (free.Count > 0 ? free : fits).Select(f => (f.z, f.i)).Distinct().Select(f => (f.z, f.i, f.z == Zone.Spell ? Look.Mint : free.Count > 0 ? Lamp : Offer_)).ToList();
            if (free.Count == 0) foreach (int u in paid) if (board.cards.TryGetValue(u, out var r)) { l.RemoveAll(x => x.z == Zone.Monster && x.i == r.seq); l.Add((Zone.Monster, r.seq, Taken_)); } arm.Light(l);
        }
        /// <summary>What will happen, floating above the card.</summary>
        void OptionText(Vector3 eye)
        {
            if (!optText) { optText = Look.Text(transform, Vector3.zero, new Vector2(.3f, .05f), .02f, "", Look.Mint); optText.fontStyle = FontStyles.Bold; optText.outlineWidth = .2f; optText.outlineColor = Color.black; } var c = held == null && optUid >= 0 ? field.Of(optUid) : null; bool on = held != null && !pile.Open && ask != null || c && !pile.Open && ask != null; optText.gameObject.SetActive(on); if (!on) return;
            int what = opt >= opts.Count ? -1 : held != null && Now >= 0 ? Now : opts[opt];
            // one word, no more. A monster in the hand says at once whether it can be summoned, also one of the extra deck, but only once it has been taken. A spell says over the disk what laying it down does, a trap nothing: it is always set
            bool say = held == null || over_ || Opens().Count > 1, idle = ask.kind == Ask.Idle, not = false; var d = HeldDef; string s = "";
            if (Brings) s = Txt.Of(Side ? "defense.0" : "a.Summon");
            else if (ask.kind == Ask.Cards || d != null && d.IsTrap) { }
            else if (held != null && Draws) { not = !For(held.uid).Any(i => ask.options[i].act == Act.SpecialSummon); s = !not ? Txt.Of("a.Summon") : idle ? Txt.Of("no.summon") : ""; }
            else if (held != null && d?.IsMonster == true)
            {
                int pay = PayOption; if (what < 0) what = pay; if (what < 0) what = For(held.uid).Where(i => ask.options[i].act == Act.Activate).DefaultIfEmpty(-1).First();
                if (what < 0) { not = true; s = !idle ? "" : Txt.Of(Down && For(held.uid).Any(i => ask.options[i].act == Act.Summon) ? "no.set" : "no.summon"); }
                else if (pay >= 0 && what == pay && (over_ || paid.Count > 0)) { var (full, _, worth) = Offer(ask.options[pay].text); s = Txt.Of("pay", paid.Sum(u => worth.TryGetValue(u, out int w) ? w : 0), full); }
                else if (pay >= 0 && what == pay && !Down && ask.options[pay].n > 0) s = Txt.Of("tribute.up");
                else s = Side && ask.options[what].act == Act.SpecialSummon ? Txt.Of("defense.0") : Label(ask.options[what]);
            }
            else if (what >= 0 && say) s = Label(ask.options[what]);
            if (optText.text != s) optText.text = s; optText.color = not ? Look.Coral : Down ? Look.Gold : Look.Mint; var at = held != null ? held.card.root.position + Vector3.up * (HandWidth * grown * CardObj.Ratio / 2 + .031f) : c.Aim + Vector3.up * .42f * field.unit; optText.transform.position = at; optText.transform.rotation = Quaternion.LookRotation(at - eye); optText.transform.localScale = Vector3.one * .01f * (held != null ? 1 : Mathf.Max(1, Vector3.Distance(at, eye) * 1.9f));
        }
        HandView.Item hovered; float hoveredAt, heldAt, emptyAt = -9; bool byGrab; Vector3 grabbed; void Hold(HandView.Item i) { held = i; offDeck = wentOff = unseen = called = tipped = byA = settled = false; lastTurn = rig.Hand; calm = 0; pin = refusedAs = shownAs = null; heldAt = Clock.Now; grabbed = rig.RightPinchPos; stuck = lands = round = false; snap = 0; grip = Gripped(); takenAt = new Pose(i.card.root.position, i.card.root.rotation); openAct = null; lowFor = 0; hadLocal = false; over_ = false; byGrab = rig.RightGrab && !rig.RightPinch; grown = 1; refused = ""; i.card.Sharp(true); Means(i.uid); if (Reacts && i != lifted && For(i.uid).Count == 0) Refuse(Txt.Of("no.act")); Sfx.Play("draw", i.pos); rig.Buzz(.4f, .03f); i.held = true; PokeButton.Blocked = true; }
        /// <summary>The finger is on the disk, not at the cards behind it.</summary>
        bool Touching { get { var p = arm.Local(rig.RightTip); return ArmDevice.Above(p) && p.z > -.05f && p.z < .02f && !hand.items.Any(i => Vector3.Distance(i.seat, rig.RightTip) < .04f); } }
        /// <summary>The room that the open disk takes, with a little air.</summary>
        bool FoeDisk => foeArm != null && foeArm.root.gameObject.activeInHierarchy; bool InFoeDisk(Vector3 at) => InDisk(foeArm, at); bool InDisk(Vector3 at) => InDisk(arm, at); static bool InDisk(ArmDevice a, Vector3 at) { var p = a.Local(at); return Mathf.Abs(p.x) < .3f && p.y > -.13f && p.y < .22f && Mathf.Abs(p.z) < .09f; }
        /// <summary>Only when something was tried or has to be done. Nothing is written on the disk.</summary>
        void Hint(string key, Color? c = null, float time = 2) => Fx.Note(Txt.Of(key), c ?? Look.Coral, time);

        void Zoned(Zone z, int i)
        {
            if (z == Zone.Deck || waitDraw && AtDeck) return;      // cards are pulled from the deck, see DrawByHand; what lies behind it is not meant then
            if (z == Zone.Grave || z == Zone.Extra) { PileKey(z == Zone.Grave ? Loc.Grave : Loc.Extra, me); return; }
            Press(OnDisk(z, i), true);      // the same card as on the field: it comes into the hand to be read
        }
        // ------------------------------------------------------------------ looking through graveyards, banished cards, the own extra deck
        readonly Hud hud = new Hud(); string FoeName => foeName == "" ? Txt.Of("foe") : foeName;
        /// <summary>The hand of the other player: what is known of it first, so that nobody can tell from the order where a card came from.</summary>
        List<Rec> FoeCards => board.In(Loc.Hand, 1 - me).OrderBy(c => c.id == 0).ThenBy(c => c.id).ToList();
        /// <summary>Allowed at any time: both graveyards and the banished cards are open to both players.</summary>
        void Pile(Loc loc, int player)
        {
            if (over || held != null) return; choosing = false; bool mine = player == me; int foe = 1 - me; List<Rec> All(Loc l) => board.In(l, player).OrderByDescending(c => c.seq).ToList(); Color? Can(int uid) => ask != null && ask.kind == Ask.Cards && For(uid).Count > 0 ? Look.Mint : (Color?)null;
            var from = mine ? arm.Point(loc == Loc.Extra ? Zone.Extra : Zone.Grave) : foeArm != null && foeArm.root.gameObject.activeInHierarchy ? foeArm.Point(Zone.Grave) : foeHead().position + Vector3.down * .3f; EndRead(); hand.pale = true;
            if (loc == Loc.Extra) { var all = All(loc); pile.Show(loc, player, all, Txt.Of("extra") + " (" + all.Count + ")", all.Count == 0 ? Txt.Of("pile.empty") : "", from, Can, null, (Keyed(Txt.Of("pile.close"), false), Look.Slate, () => ClosePile())); }
            else pile.Look_(player, All(Loc.Grave), All(Loc.Banish), mine ? null : FoeCards, board.Count(Loc.Deck, player), board.Count(Loc.Extra, player), mine ? Txt.Of("you") : FoeName, "", from, Can, loc, Keyed(Txt.Of("pile.close"), false), () => ClosePile()); Hide(false);
        }
        void PileTapped(int uid) { var l = For(uid); if (l.Count == 0 || ask.kind != Ask.Cards) return; if (choosing) { Toggle(l[0]); return; } ClosePile(); Choose(uid); }
        void ClosePile(bool back = true) { choosing = false; pile.Close(); hand.pale = false; if (back) Hide(false); }
        void PileKey(Loc loc, int player) { if (pile.Open && !choosing && pile.Player == player && (loc == Loc.Extra ? pile.Kind == loc : pile.Two)) ClosePile(); else Pile(loc, player); }
        /// <summary>The key for the opponent: hand, graveyard, what is banished, and how many cards their decks have.</summary>
        public void FoeKey() => PileKey(Loc.None, 1 - me);
        /// <summary>The key for: this one, yes, take it.</summary>
        void TakeKey()
        {
            if (ask != null && ask.kind == Ask.Cards && held == null && !pile.Open && aim != null && picked.Count == 0 && ask.options.Any(o => o.uid < 0)) { Pick(aim, false); return; }      // what is pointed at goes before the answer without a card
            if (sure != null && (sureUse || !Straight(Subject(false), false))) { var s = sure; sure = null; s(); return; } if (held != null) return;
            if (pile.Open)
            {
                if (choosing && Summons(ask)) { if (Filled) Send(picked.ToArray()); else Tell("lay.disk"); }
                else if (choosing && Confirms) { int m = pile.MiddleUid; if (pile.HoldUid >= 0 && For(pile.HoldUid) is var mine && mine.Count > 0) Fetch(mine[0]); else if (Settles) Send(picked.ToArray()); else if (m >= 0 && !PickedUid(m)) PileTapped(m); }
                else if (ask != null && ask.kind == Ask.Cards) { if (pile.MiddleUid >= 0) PileTapped(pile.MiddleUid); }
                else { int u = pile.HoldUid >= 0 ? pile.HoldUid : pile.MiddleUid; if (u >= 0 && pile.Kind != Loc.Extra) Use(u); } return;      // a monster of the extra deck is taken and laid down
            }
            if (Hunts) return; if (ask != null && ask.kind == Ask.Cards) { if (picked.Count > 0 && picked.Count >= ask.min) Send(picked.ToArray()); else if (aim != null) Pick(aim, false); return; } var c = Subject(false); if (c && !(Reads && taken == c) && Fights(c)) Tell("by.disk"); else if (c) { Use(c.rec.uid); } else if (arm.AimedAt(out var z, out int n) && OnDisk(z, n)) Tell("take.first");
        }

        /// <summary>The far end of the field as this player sees it. It stands still in the room, and with it everything that is set out by it.</summary>
        Vector3 Beyond(int player) => field.Half(player).position + field.Half(player).rotation * new Vector3(0, 0, player == 0 ? 2 : -2);
        void Update()
        {
            if (rig == null || cleared) return; Letters(); var w = SharedSpace.ToWorld(arenaShared); if (field.Split) { field.Calm = Freely; field.Rests = over; field.Carry(); } else field.root.SetPositionAndRotation(new Vector3(w.position.x, w.position.y > .3f ? w.position.y : 0, w.position.z), w.rotation);
            Cockpit.Tick(rig.Cam.transform, field.Split); log.Low(); hand.other = log.Open || Reads; hand.Width = HandWidth; foeHand.Width = ArmDevice.CardSize.x * foeArm.Scale; var cam = rig.Cam.transform; Vector3? finger = rig.RightTracked ? rig.RightTip : (Vector3?)null; bool idle = held == null && !pulling && soon < 0 && reading == null && laid == null && PokeButton.Aimed == null && !AtPull, free = idle && !Near(panel, rig.RightTip) && !(log.Open && Near(log.Panel, rig.RightTip)) && !Touching; hand.Tick(cam.position, cam.rotation, free ? finger : null, idle && !pile.Open && !log.Open && rig.Beam is Ray far && !(Near(panel, rig.RightTip) && panel.Hit(far) < 3) && !(Touching && arm.ZoneAt(rig.RightTip, out _, .035f) != Zone.None) ? far : (Ray?)null, Settings.Now.leftHanded ? -1 : 1, rig.LeftTracked ? arm.hold.position : (Vector3?)null, Beyond(me), InDisk); var fh = foeHead(); bool worn = FoeDisk; foeHand.Tick(fh.position, fh.rotation, null, null, foeArm != null && foeArm.Flipped ? -1 : 1, worn ? foeArm.hold.position : (Vector3?)null, Beyond(1 - me), worn ? InFoeDisk : (Func<Vector3, bool>)null);
            if (ask != null && queue.Count == 0 && Clock.Now > holdAt) { holdAt = Clock.Now + .4f; Holds(); } Sticking(); Aim(cam.position); arm.Peeks(); Pulling(); if (Stopped && !wasUp && board.turn > 0) { rig.Buzz(.6f, .08f); if (rig.Calling) Fx.Burst(rig.RightTip, Look.Mint, 5, .05f, .006f, .01f, 0); } wasUp = Stopped; if (rig.Refusing && !wasNo && board.turn > 0 && !over) { rig.Buzz(.3f, .08f); Fx.Burst(rig.RightTip, Look.Coral, 5, .05f, .006f, .01f, 0); } wasNo = rig.Refusing; if (Refuses(ask)) Send(ask.options.FindIndex(o => o.act == Act.Pass)); if (ask != null && ask.key == "hold" && !Stopped) Send(ask.options.FindIndex(o => o.act == Act.Pass));
            if (reading == null) side.Away = -1; side.Tick(hand, cam.position, Settings.Now.leftHanded ? -1 : 1, panel != null && panel.root ? Vector3.Distance(panel.root.position, cam.position) : (float?)null, ask != null || wait || Waits, free && hand.hover == null && !pile.Open && !log.Open && !(rig.Beam is Ray at && panel != null && panel.Hit(at) < 3), finger, rig.Beam);
            if (side.Aimed >= 0 && reading == null && (rig.RightGrabDown || rig.RightPinchDown)) { int uid = side.Aimed; Read(side.IdOf(uid), side.At(uid), HandWidth * .7f, false); byPinch = rig.RightPinchDown; side.Away = uid; }
            Reading(cam); TellHold(); { if (Clock.Now >= foeHoldsUntil && foeReads.Uid >= 0) FoeHolds(false); foeReads.Tick(foeReads.Uid >= 0 ? field.Of(foeReads.Uid) : null, foeTip?.Invoke() ?? new Pose(fh.position + fh.rotation * new Vector3(.12f, -.3f, .35f), fh.rotation), cam.position, fh.position); } if (frame != null) { if (!Framed) Unframe(); else frame.Tick(hand, held == null && !pile.Open && !log.Open && !hand.hidden); } if (rig.Beam.HasValue && rig.RightGrabDown && hand.hover != null && held == null && reading == null && pulled == null) { Hold(hand.hover); Hurry(); }
            // a hand card is only taken by the trigger, or by thumb and finger; while these two close the fingertip may leave the card for a moment, and so may the ray while the trigger is squeezed
            if (hand.hover != null) { hovered = hand.hover; hoveredAt = Clock.Now; } var meant = hand.hover ?? ((rig.Beam.HasValue ? idle : free) && Clock.Now - hoveredAt < .15f && hand.items.Contains(hovered) ? hovered : null);
            if (rig.RightPinchDown && reading == null) { if (pulled != null || waitDraw && AtDeck) { } else if (meant != null && held == null) { Hold(meant); Hurry(); } else if (over && ended_ && won && aim != null) Admire(aim); else if (aim != null && held == null) { if (rig.Beam.HasValue) Press(aim); else { maybe = aim; maybeAt = Clock.Now; } } else if ((atFoe || onFoe) && held == null) PressFoe(); else if (Hunts && aimFree) Recall(); else emptyAt = Clock.Now; }
            else if (rig.Beam.HasValue && rig.RightPinch && Clock.Now - emptyAt < .25f && hand.hover != null && held == null && reading == null) { emptyAt = -9; Hold(hand.hover); Hurry(); }      // pressed a blink too early, on the way to the card
            if (pile.Open && pile.HoldUid >= 0) { lastPile = pile.HoldUid; lastPileAt = Clock.Now; } if (!rig.Beam.HasValue && rig.PalmTurned) { if (held == null) PalmUse(); else PalmHeld(); } Fetching(); Holding(cam.position);
            field.Tick(); for (int p = 0; p < 2; p++) { int u = over ? -1 : field.JailOf(p); if (u >= 0 && !field.Of(u).Settled && !jails[p].Closed) u = -1; jails[p].Tick(u, p == me ? cam.position : fh.position); int o = field.TowerOf(p); if (o >= 0 && !field.Of(o).Settled && !towers[p].Here) o = -1; towers[p].Tick(o, p == me ? cam.position : fh.position, o >= 0 && field.Of(o).rec.defPos); } swallowed.Tick(); pile.Tick(); { bool his = Cockpit.On && pile.Open && pile.Two && pile.Player != me; hud.Tick(his, cam, FoeName, his ? FoeCards : null, board.Count(Loc.Deck, 1 - me), board.Count(Loc.Extra, 1 - me)); } if (choosing && marked && pile.Open) pile.Say(0, Settles ? Keyed(Txt.Of("confirm"), true) : Txt.Of("confirm"));
            Points(fh, cam.position); if (over && ended_) Admiring(cam.position);
            Lost(); Afar();
            Follow();
            if (log.Open) { if (rig.Stick(0) != 0) log.Turn(rig.Stick(0)); if (Vector3.Distance(log.Panel.root.position, cam.position) > 1.2f) log.Panel.Place(cam, -4, .5f, .05f); } else if (logWas) Hide(false); logWas = log.Open;
        }
        /// <summary>
        /// The card whose place on the ground is pointed at: from the controller, or from the eye over the fingertip. Monsters are no obstacle, so what lies behind a large one is reached through it. Only the other player, and a card that stands up because they have just activated it, are meant with their whole body.
        /// </summary>
        void Aim(Vector3 eye)
        {
            FieldCard best = null; var tip = rig.RightTip; float reach = Vector3.Distance(eye, tip); var way = (tip - eye).normalized; var on = arm.ZoneAt(tip, out _, ArmDevice.NearBy); bool blocked = NearPanel(tip) || on != Zone.None && !(Hunts && (on == Zone.Monster || on == Zone.Spell));      // the disk held up high is no obstacle while a target is looked for
            if (rig.Beam is Ray ray) { eye = ray.origin; way = ray.direction; reach = 1; blocked = PokeButton.Aimed != null || panel != null && panel.Hit(ray) < 3 || log.Open && log.Panel.Hit(ray) < 3; }      // the controller points by itself, the bare finger as seen from the eye
            bool was = atFoe || onFoe, early = soon >= 0 && !over, hunts = Hunts || early; atFoe = onFoe = aimFree = false; var chest = foeHead().position + Vector3.down * .3f * foeSize; var body = AimBody.Of(eye, foeHead().position, field.Under(1 - me), foeSize, field.Upright(1 - me)); var goals = early ? new HashSet<int>() : hunts ? Goals() : null; var hunter = hunts ? field.Of(early ? soon : Strikes ? optUid : ask.source) : null;      // held already although the question is not there yet: the arc is there, it holds on to nothing
            if (hunter != faded) { if (faded && faded.monster) faded.monster.Through = false; faded = hunter; if (hunter) aimSpot = hunter.Ground; } if (faded && faded.monster) faded.monster.Through = true;      // one looks through the attacker at what stands behind it
            if (rig.RightTracked && !pile.Open && held == null && reading == null && hand.hover == null && reach > .3f && !blocked)
            {
                aimFree = true; var d = way; float least = hunts ? 1.8f : 1.3f;
                // the spot on the ground that is pointed at; the nearest place catches it and holds it a little. While a target is looked for only what can be attacked does that, from a little further, spells, traps and the own cards never
                float mineY = field.root.position.y, foeY = field.Split ? field.Base(1 - me) : mineY, y = hunts ? foeY : mineY; bool level = Mathf.Abs(foeY - mineY) < .05f, steep = !level && foeY > eye.y - 1;
                Vector3? On(float h) { float k = Mathf.Abs(d.y) < .02f ? -1 : (h - eye.y) / d.y; return k > 0 && (level ? d.y < 0 : true) ? new Vector3(eye.x + d.x * k, h, eye.z + d.z * k) : (Vector3?)null; }
                var ownSpot = On(mineY); var foeSpot = level ? ownSpot : On(foeY); var hit = hunts ? foeSpot : ownSpot; var to = hit.HasValue ? hit.Value - eye : d * 99; to.y = 0;
                foreach (var c in field.cards.Values) { if (!c || c.dying || hunts && !goals.Contains(c.rec.uid)) continue; var spot = c.rec.ctrl == me ? ownSpot : foeSpot; float s = spot.HasValue ? c.Within(spot.Value) : 99; if (steep && c.rec.ctrl != me) s = Mathf.Min(s, c.Beside(new Ray(eye, d))); s *= c == aim ? .8f : 1; if (s < least) { least = s; best = c; } }
                if (!hunts)
                {
                    // what the opponent has just activated stands upright there: it is taken where one sees it
                    float close = 99; foreach (var c in field.cards.Values) if (c && c.Meets(new Ray(eye, d)) is float k && k < close) { close = k; best = c; }
                }
                if (hunts)
                {
                    // the arc reaches a good way past the opponent, wherever they stand: no fixed number of metres, the field may be of any size
                    float away = Vector3.ProjectOnPlane(body.feet - eye, Vector3.up).magnitude; aimSpot = Vector3.ClampMagnitude(to, Mathf.Max(9, away * 1.4f)); if (!level) y = Mathf.Clamp(eye.y + d.y * aimSpot.magnitude / Mathf.Max(.05f, new Vector2(d.x, d.z).magnitude), Mathf.Min(mineY, foeY), Mathf.Max(mineY, foeY)); aimSpot = new Vector3(eye.x + aimSpot.x, y, eye.z + aimSpot.z);
                }
                // the opponent. A card that is pointed at always comes first, even if they stand on it or lean over it; only a card further away than they are is hidden by their body, as in real life. Where there is no card, pointing near them is enough.
                // For an attack the whole room around them counts, to look into their graveyard only what is close to the body: a trigger pressed past them shall not open it
                if (board.turn > 0 && !over && (hunts ? goals.Contains(Player) : body.far > .5f))
                {
                    bool solid = body.Solid(eye, d, out float at); if (best != null && solid && Vector3.ProjectOnPlane(best.Ground - eye, Vector3.up).magnitude > at + .4f * foeSize) best = null;
                    if (best == null && (solid || body.Near(eye, d, (hunts ? 1 : .4f) * (was ? 1.15f : 1)))) { if (hunts) atFoe = true; else onFoe = true; }
                }
            }
            if (stage_ != Pick_.None) { best = stage_ == Pick_.Mine ? field.Of(chosen) : goal == Player ? null : field.Of(goal); atFoe = stage_ == Pick_.Foe && goal == Player; onFoe = false; }      // the stick chooses, wherever the controller points
            if (best != aim) { if (best != null) rig.Buzz(.15f); if (best != null && !(best == lastAim && (Clock.Now - lastAimAt < .5f || lastRead == best && Clock.Now - lastReadAt < .8f))) aimSince = Clock.Now; aim = best; field.hover = best; } if (aim != null) { lastAim = aim; lastAimAt = Clock.Now; if (Clock.Now - aimSince > .25f && rig.Palm > -.2f) { steady = aim; steadyAt = Clock.Now; steadySince = aimSince; } } if ((atFoe || onFoe) && !was) rig.Buzz(.15f);
            bool prey = hunts && aim != null, foe = atFoe; if (hunter) arc ??= new AimArc(transform);
            if (!hunter && Ahead is FieldCard goes && goes) { bool him = ahead.Value.at == Player; var goal_ = him ? null : field.Of(ahead.Value.at); arc ??= new AimArc(transform); arc.Tick(goes, goes.Ground, him ? chest : goal_.Ground, him ? body.feet : goal_.Ground, him ? Mathf.Max(.8f * foeSize, .36f * field.unit) : goal_.Span, true, Look.Coral * 1.4f); }
            else arc?.Tick(hunter, hunter ? hunter.Ground : default, prey ? aim.Ground : foe ? chest : aimSpot, prey ? aim.Ground : foe ? body.feet : aimSpot, prey ? aim.Span : foe ? Mathf.Max(.8f * foeSize, .36f * field.unit) : .26f, prey || foe, prey || foe ? Look.Coral * 1.4f : Look.Mint);
            pointed ??= new AimFrame(transform); pointed.Tick(prey ? null : aim, ask != null && ask.kind == Ask.Cards && aim != null && For(aim.rec.uid).Count > 0 || stage_ == Pick_.Mine ? Look.Mint : Look.Paper, eye, aim != null && Behind(aim), onFoe ? body.feet : (Vector3?)null, Mathf.Max(.8f * foeSize, .36f * field.unit), aim != null && aim.rec.ctrl == me); bonds.Tick(field, aim ? aim : Reads ? taken : null, rig.Cam.transform.position);
            if (!line) { line = new GameObject("Zeiger").AddComponent<LineRenderer>(); line.transform.SetParent(transform, false); line.sharedMaterial = Look.Mat(Look.Mint); line.startWidth = .001f; line.endWidth = .004f; line.positionCount = 2; }
            line.enabled = !hunts && stage_ == Pick_.None && (aim != null || onFoe); if (line.enabled) { line.SetPosition(0, tip); line.SetPosition(1, onFoe ? chest : aim.Meets(new Ray(eye, way)).HasValue ? aim.card.root.position : aim.Ground + Vector3.up * .03f); }
            if (!foeHint) { foeHint = Look.Text(transform, Vector3.zero, new Vector2(1.2f, .1f), .06f, "", Look.Coral); foeHint.fontStyle = FontStyles.Bold; hintSize = foeHint.transform.localScale.x; }
            foeHint.gameObject.SetActive(atFoe); if (atFoe) { foeHint.text = Txt.Of("a.Direct"); float off = Mathf.Max(1, Vector3.Distance(chest, rig.Cam.transform.position) / 4); foeHint.transform.localScale = Vector3.one * hintSize * off; foeHint.transform.position = plate.Top + Vector3.up * .05f * off; foeHint.transform.rotation = Quaternion.LookRotation(foeHint.transform.position - rig.Cam.transform.position); }
        }
        /// <summary>A monster stands between the eyes and the place of this card.</summary>
        bool Behind(FieldCard c)
        {
            var e = rig.Cam.transform.position; var g = c.Ground; var way = Vector3.ProjectOnPlane(g - e, Vector3.up); float far = way.magnitude; if (far < .1f) return false; way /= far;
            foreach (var o in field.cards.Values)
            {
                if (!o || o == c || o.dying || !o.Figure) continue; var p = Vector3.ProjectOnPlane(o.Ground - e, Vector3.up); float t = Vector3.Dot(p, way); if (t <= 0 || t >= far) continue;
                if ((p - way * t).magnitude < Mathf.Max(o.Radius, .24f * field.unit) && Mathf.Lerp(e.y, g.y, t / far) < o.Ground.y + o.monster.Height * 1.1f) return true;
            }
            return false;
        }
        readonly Bonds bonds = new Bonds(); AimFrame pointed; AimArc arc; float hintSize = 1; FieldCard faded; Vector3 aimSpot; /// <summary>The hand points into the room, not at a key, a panel or the own cards.</summary>
        bool aimFree;
        bool NearPanel(Vector3 tip) => Near(panel, tip) || log.Open && Near(log.Panel, tip); static bool Near(Panel p, Vector3 tip) { if (p == null || !p.root) return false; var l = p.root.InverseTransformPoint(tip); return Mathf.Abs(l.x) < p.size.x / 2 + .03f && Mathf.Abs(l.y) < p.size.y / 2 + .03f && l.z > -.14f && l.z < .1f; }

        // ------------------------------------------------------------------ the end
        /// <summary>
        /// The one who lost: everything virtual that was theirs burns away, first the monsters, then the hand, then the device on the arm. Only then the ground opens where they stand, and it stays open until the next duel; a fog lies over it all for a while. The one who won: the sky opens,
        /// their monsters stay and may be looked at for as long as they like.
        /// </summary>
        /// <summary>For the opponent the game plays itself: the ground under it begins to open in so many seconds, and how slowly that goes.</summary>
        public System.Action<float, float> sinks; /// <summary>Where its feet are: the head is somewhere else as soon as it kneels.</summary>
        public System.Func<Vector3> foeFeet; public void Bound(int player) => field.bound = player; public void Stands(int player, float eye) => field.Stands(player, eye);
        IEnumerator End(int winner, string why)
        {
            if (winner > 1) { Think(false); Calm(); ClosePile(); PutBack(); EndRead(); log.Close(); sign.Off(); Marks(); drawn?.Invoke(); Finish(Txt.Of("draw"), Txt.Of("why.draw")); yield break; }      // both at once: nobody falls
            over = true; ended_ = false; ask = null; side.EndAll(); Think(false); Calm(); ClosePile(); ClosePanel(); PutBack(); EndRead(); log.Close(); won = winner == me; string tally = decided?.Invoke(won) ?? ""; int loser = 1 - winner; sign.Off(); Marks(); bool shorter = Settings.Now.shortShows;
            foreach (var u in stays.Keys.ToList()) if (stays[u] && stays[u].cast.player == loser) { StartCoroutine(Safe(stays[u].Close())); stays.Remove(u); }
            var hero = lastHitter >= 0 && why == "lp" && board.cards.TryGetValue(lastHitter, out var h) && h.id > 0 && Library.Get(h.id)?.IsMonster == true && (Library.ModelIds.Contains(h.id) || Library.HoloIds.Contains(h.id)) ? h.id : 0;
            ending = Stage.Make(this, field, new Cast { player = winner, uid = -1, def = null }, new Show(), shorter ? 1.5f : 1); ending.holds = true; var s = ending;
            // what decided it
            if (why == "hand") { var at = winner == me ? rig.Cam.transform.position + rig.Cam.transform.forward * .35f + Vector3.down * .3f : foeHand.Middle; hand.hidden |= won; foeHand.hidden |= !won; yield return Safe(Shows.Exodia(s, at)); }
            else if (why == "deckout") yield return Safe(Shows.Empty(s, loser, PilePoint(loser, Zone.Deck)));
            else if (why == "countdown") yield return Safe(Shows.Countdown(s, 0));
            else if (why == "giveup") yield return Safe(Shows.Flag(s, loser));
            // the real room takes the colour of the end
            painted = true; rig.Shade = won ? new Color(.72f, .52f, .2f) : new Color(.012f, .01f, .012f); if (won) s.Dim(.12f); else if (!field.Split) Gloom.Make(rig, field.Floor); fallen = false; StartCoroutine(Fall(s, loser));      // for the one who falls it takes its time; seen from the other side it goes quickly, as the reward for the victory
            // on the move nothing opens in the ground and nothing comes down from the sky: what was theirs burns, their motorbike breaks out and rolls over, then the word
            if (field.Split) { } else if (won) StartCoroutine(Long(Shows.Triumph(s, winner, true, why == "hand"))); else StartCoroutine(Long(Shows.BloodRain(s))); string reason = Txt.Has("why." + why) ? Txt.Of("why." + why) : Txt.Of("why.card");
            rig.Buzz(1, won ? .2f : .5f); if (!won) { for (float w = 0; !fallen && w < 60; w += Time.deltaTime) yield return null; if (!field.Split) yield return new WaitForSeconds((Abyss.Island + 1) / s.speed); }
            var says = field.Split && winner != me ? Stage.Make(this, field, new Cast { player = me, uid = -1, def = null }, new Show(), s.speed) : s; says.holds = true; StartCoroutine(Safe(Shows.Verdict(says, Txt.Of(won ? "win" : "lose"), tally, won))); yield return new WaitForSeconds((won ? 3.6f : 4.2f) / s.speed); ended_ = true;
            if (won) { hand.hidden = true; arm.Ended(); yield return new WaitForSeconds(4 / s.speed); if (s) s.Dim(0); }      // no words: what stands there and the fireworks say it
            else Finish(Txt.Of("lose"), reason + Again);
        }
        static IEnumerator Long(IEnumerator e) { yield return Safe(e); }
        /// <summary>The ground shakes in both hands.</summary>
        public void Rumble(float strength, float time) => rig.Buzz(strength, time);
        bool fallen; IEnumerator Fall(Stage s, int loser)
        {
            yield return Safe(Falling(loser, (won ? 1.75f : 1) * s.speed)); if (field.Split) { field.Crash(loser == me, board.turn * 31 + board.cards.Count * 3 + loser); for (float w = 0; w < 9 && !field.Down(loser == me); w += Time.deltaTime) yield return null; fallen = true; yield break; } var pit = s; if (won && s) { pit = Stage.Make(this, field, s.cast, new Show(), s.speed * 1.75f); pit.holds = true; } if (!won) { Gloom.Rise(); Sfx.Play("wind"); yield return new WaitForSeconds(3 / s.speed); } fallen = true; if (!pit) yield break; if (won) sinks?.Invoke(0, 1 / pit.speed); yield return Safe(Shows.Downfall(pit, loser, !won));
        }
        /// <summary>One after the other: the monsters, the other cards on the field, the hand, the device.</summary>
        IEnumerator Falling(int loser, float pace)
        {
            if (loser != me) StartCoroutine(hand.Vanish(Look.Gold * 1.5f, .7f, .05f)); var l = field.cards.Values.Where(c => c && !c.dying && c.rec.ctrl == loser).OrderBy(c => c.rec.seq).ToList(); var mons = l.Where(c => c.IsMonster).ToList();
            void Burn(FieldCard c) { field.cards.Remove(c.rec.uid); StartCoroutine(c.Leave(k => Shows.Ash(k, field.unit, 1.7f / pace))); Destroy(c.gameObject, 6); }
            foreach (var c in mons) { Burn(c); yield return new WaitForSeconds(.3f / pace); } if (mons.Count > 0) yield return new WaitForSeconds(1.2f / pace); var rest = l.Where(c => c && !c.IsMonster).ToList(); foreach (var c in rest) { Burn(c); yield return new WaitForSeconds(.1f / pace); } if (rest.Count > 0) yield return new WaitForSeconds(.9f / pace);
            var cards = loser == me ? hand : foeHand; if (cards.items.Count > 0) { Sfx.Play("fire", cards.items[0].card.root ? cards.items[0].card.root.position : (Vector3?)null); yield return cards.Vanish(new Color(2f, .5f, .2f), .8f / pace, .14f / pace); }
            var a = loser == me ? arm : foeArm; if (loser != me) StartCoroutine(Fx.Over(2 / pace, t => plate.Gone = t)); if (a != null && a.root.gameObject.activeInHierarchy) yield return a.Crumble(1.9f / pace); yield return new WaitForSeconds(.35f / pace);
        }
        /// <summary>Between two people a handshake is enough for the next duel.</summary>
        string Again => foeHead == null || !shake ? "" : "\n" + Txt.Of("shake.again"); public bool shake; public bool Ended => over && ended_;
        /// <summary>A or B after the end. While the window is open: rematch or finish. The winner's window opens only with the first press, and what they point at comes before it.</summary>
        void Settle(bool yes)
        {
            if (log.Open || pile.Open) return; if (panel != null) { var s = yes ? sure : nope; if (s == null) return; sure = nope = null; rig.Buzz(.3f, .04f); s(); } else if (yes && won && aim != null) Admire(aim); else Asking();
        }
        void Asking() { ClosePanel(); Finish(Txt.Of(won ? "win" : "lose"), ""); }
        // ------------------------------------------------------------------ after the victory: walk around, look at the own monsters
        void Admire(FieldCard c)
        {
            if (!c || !c.IsMonster || !c.Settled) return; admired = admired == c ? null : c; Sfx.Play(admired ? "summon" : "poof", c.transform.position); rig.Buzz(.5f); Fx.Ring(c.transform.position + Vector3.up * .02f, 1.4f * field.unit, Look.Gold * 1.5f, .7f); if (admired && c.monster) StartCoroutine(Showing(c.monster));
        }
        IEnumerator Showing(Monster m) { yield return new WaitForSeconds(.5f); if (m) yield return Safe(m.Draw(Look.Gold)); if (m) yield return Safe(m.Rest(Look.Gold)); if (m) m.Calm(); }
        void Admiring(Vector3 eye)
        {
            foreach (var c in field.cards.Values) { if (!c || c.dying || !c.IsMonster || !c.rec.faceUp) continue; var d = eye - c.transform.position; d.y = 0; bool near = c == admired || d.magnitude < 1.5f; var home = field.Half(c.rec.ctrl).rotation * Quaternion.Euler(0, c.rec.ctrl == 0 ? 0 : 180, 0); var to = near && d.sqrMagnitude > .04f ? Quaternion.LookRotation(d) : home; c.transform.rotation = Quaternion.Slerp(c.transform.rotation, to, 1 - Mathf.Exp(-Time.deltaTime * 2.5f)); c.transform.localScale = Vector3.Lerp(c.transform.localScale, Vector3.one * (c == admired ? 2f : 1), 1 - Mathf.Exp(-Time.deltaTime * 4)); }
        }
        // ------------------------------------------------------------------ life points, the first moment, the last blow
        float piles;      // while a pile is looked at, the bar over the opponent makes room
        void Points(Pose foe, Vector3 eye)
        {
            for (int p = 0; p < 2; p++) { float want = lpOn ? board.lp[p] : 0; if (lpGoal[p] != want) { if (lpGoal[p] > 0) lpFrom[p] = Time.time + .5f; lpGoal[p] = want; }      // first it is told what is lost, then the number runs
                if (lpNow[p] != want && Time.time >= lpFrom[p]) lpNow[p] = Mathf.MoveTowards(lpNow[p], want, Time.deltaTime * Mathf.Max(2200, Mathf.Abs(lpNow[p] - want) * 3)); }
            void Disk(ArmDevice a, int p) { if (a == null) return; a.Life(lpNow[p], lpOn ? board.lp[p] : -1, !over && board.turn > 0 && board.active == p); } Disk(arm, me); Disk(foeArm, 1 - me);
            if (!over) plate.Gone = piles = Mathf.MoveTowards(piles, pile.Open ? 1 : 0, Time.deltaTime * 4); Embers(me, eye); Embers(1 - me, foe.position); Mood(); plate.Tick(foe, eye, lpNow[1 - me], !over && board.turn > 0 && board.active != me, FoeStops, FoeOn);
        }
        IEnumerator Opening()
        {
            if (Library.Ride) Shut(false);      // on the move the disk unfolds while the bike comes
            if (foeArm != null) StartCoroutine(foeArm.Shuffle()); StartCoroutine(arm.Shuffle()); var s = Stage.Make(this, field, new Cast { player = me, uid = -1, def = null }, new Show(), Settings.Now.shortShows ? 1.6f : 1); s.holds = true;
            // both have confirmed, "Duel" stands in the middle: now the blades shoot forward, slam together and turn to their place (ArmDevice.Fold), and the life points count up on the screen
            yield return Safe(Shows.Begin(s, me, Txt.Of("duel"), () => { Shut(false); rig.Buzz(.8f, .2f); StartCoroutine(Fx.Over(1.6f, k => { if (k >= 1) { lpOn = true; Sfx.Play("charge"); } })); })); Shut(false); for (float t = 0; t < 2.5f && !arm.Ready && arm.root.gameObject.activeInHierarchy; t += Time.deltaTime) yield return null; lpOn = true; if (score != "") Banner(score, Look.Gold); StartCoroutine(Safe(s.Close()));
        }
        /// <summary>A blow that a player feels: the room flashes and the hand shakes.</summary>
        public void Blow(int p) { if (p != me) { Struck(foeHead()); return; } rig.Buzz(1, .25f); StartCoroutine(Flash(new Color(.7f, .05f, .03f), .55f)); }
        /// <summary>The friend over there is hit: the blow runs around the real body, from the feet to the head.</summary>
        void Struck(Pose head)
        {
            var feet = field.root.position; feet = new Vector3(head.position.x, field.Base(1 - me), head.position.z); float tall = Mathf.Max(.8f, head.position.y - feet.y); var hot = new Color(2f, .55f, .25f); Fx.Ring(feet + Vector3.up * .03f, 2.4f, hot, .8f);
            StartCoroutine(Fx.Over(.5f, t => { var at = feet + Vector3.up * tall * t; for (int i = 0; i < 5; i++) { float a = UnityEngine.Random.value * 6.283f; Fx.Burst(at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * .3f, hot, 1, .7f, .05f, .03f, .6f); } })); for (int i = 0; i < 3; i++) { float h = .3f + i * .3f; Runner.After(.08f + i * .12f, () => Fx.Ring(feet + Vector3.up * tall * h, 1.1f, hot, .45f)); }
        }
        /// <summary>Little life left: embers rise around the player, at both headsets.</summary>
        void Embers(int p, Vector3 head) { if (over || !lpOn || board.turn == 0 || lpNow[p] > 2000 || lpNow[p] <= 0 || UnityEngine.Random.value > Time.deltaTime * (lpNow[p] <= 1000 ? 16 : 7)) return; float a = UnityEngine.Random.value * 6.283f; Fx.Burst(new Vector3(head.x + Mathf.Cos(a) * .38f, field.Base(p) + .06f, head.z + Mathf.Sin(a) * .38f), new Color(1.8f, .42f, .15f), 1, .25f, .03f, .05f, 2.2f); }
        void Mood()
        {
            if (!Settings.Now.song && !music) return; if (!music) music = gameObject.AddComponent<Music>(); int low = Mathf.Min(board.lp[0], board.lp[1]);
            music.mood = over ? -1 : board.turn == 0 || !lpOn ? 0 : low <= 1000 ? 3 : low <= 2500 ? 2 : board.phase == Phase.Battle ? 1 : 0;
        }
        /// <summary>A really strong monster has arrived: the ground gives way under its weight, both players feel it.</summary>
        void Weight(FieldCard s, CardDef d)
        {
            if (!s || d == null || !d.IsMonster || !s.rec.faceUp || d.atk < 2500) return; var at = s.transform.position + Vector3.up * .03f; float u = field.unit; string race = (d.type ?? "").ToLowerInvariant(); Sfx.Play("boom", at); if (race.Contains("dragon") || race.Contains("beast") || race.Contains("dinosaur") || race.Contains("serpent")) Sfx.Play("roar", at);
            rig.Buzz(Mathf.Clamp01(d.atk / 3500f), .3f);
        }
        bool painted; IEnumerator Flash(Color c, float a) { rig.Shade = c; for (float t = 0; t < 1; t += Clock.Delta / .5f) { if (painted) yield break; rig.Dim(a * (1 - t)); yield return null; } if (over) yield break; rig.Shade = Color.black; rig.Dim(0); }
        /// <summary>The blow that ends the duel: time stretches, the heart beats, at the hit the world stands still for a moment.</summary>
        IEnumerator SlowMotion(Func<bool> struck)
        {
            Calm(); slow = true; slowBase = Time.timeScale; float t = 0, beat = 0; Banner(Txt.Of("last"), Look.Gold);
            while (slow && !struck() && t < 7) { float d = Clock.Delta * Mathf.Max(1, slowBase); t += d; Time.timeScale = slowBase * Mathf.Lerp(1, .32f, Mathf.Clamp01((t - .15f) * 3)); if ((beat -= d) <= 0) { beat = Mathf.Lerp(.75f, .42f, t / 3); Sfx.Play("heart"); rig.Buzz(.5f, .06f); } if (!pile.Open) rig.Dim(Mathf.Min(.78f, t * 1.6f)); yield return null; }
            if (!slow) yield break; Sfx.Play("boom"); Time.timeScale = slowBase * .04f; float hold = .22f / Mathf.Max(1, slowBase); while (slow && (hold -= Clock.Delta) > 0) yield return null;
            for (t = 0; slow && t < 1; t += Clock.Delta * Mathf.Max(1, slowBase) / .9f) { Time.timeScale = slowBase * Mathf.Lerp(.28f, 1, t * t); rig.Dim(.78f * (1 - t)); yield return null; } if (!slow) yield break; Time.timeScale = slowBase; slow = false; rig.Dim(0);
        }
        /// <summary>It ends here and now, whatever still plays or waits.</summary>
        public void Break(string title, string text) { Cut(); Finish(title, text); }
        public void Finish(string title, string text)
        {
            over = ended_ = true; ask = null; ClosePile(); bool bare = text == ""; float y = bare ? -.022f : -.055f; var p = NewPanel(title, new Vector2(.36f, bare ? .125f : .19f)); if (!bare) p.Text(-.16f, .002f, .32f, .06f, .016f, text, Look.Paper); var keys = new List<(string text, Color color, Action act)> { (Txt.Of("again"), Look.Green, () => again()), (Txt.Of("finish"), Look.Slate, () => finished()) }; ByKeys(keys.Select((k, i) => p.Key(i == 0 ? -.085f : .085f, y, .15f, .05f, k.text, k.color, k.act)).ToList(), keys); pressFrom = Clock.Now + .4f;
        }
        bool logWas;
        public void Hide(bool on)
        {
            hidden = on; if (on && pile.Open) ClosePile(false); else if (!on && !log.Open && !pile.Open && !flat && held == null && panel == null && InPiles(ask)) ShowAsk();      // back from the menu or from another pile: the question is still there
            if (panel != null && panel.root) panel.root.gameObject.SetActive(!on && !pile.Open && !log.Open); if (on && log.Open) log.Close();
        }
        void OnDestroy() => Clear(false);
        bool cleared;
        /// <summary>Puts everything away at once, not only at the end of the picture: the next duel may begin in the same moment and must not be cleared as well. again: the next one follows right away, the disks stay open.</summary>
        public void Clear(bool again)
        {
            if (cleared) return; cleared = true; StopAllCoroutines(); arm.Settle(); foeArm?.Settle(); Calm();
            PokeButton.Blocked = false; if (afar) Destroy(afar.gameObject); arm.Touched -= Zoned; arm.FoeTouched -= FoeKey; arm.LogTouched -= LogKey; log.Close(); if (pulled != null) pulled.Dispose(); lifted?.card.Dispose(); rests?.card.Dispose(); lifted = rests = null; Unlay(); fetched?.card.Dispose(); fetched = null; pile.Dispose(); hud.Dispose(); Cockpit.Tick(null, false); side.Clear(); plate.Dispose(); foreach (var j in jails) j.Dispose(); foreach (var t in towers) t.Dispose(); sign.Off(); rig.Shade = Color.black; rig.Dim(0); ClosePanel(); Unframe(); EndEarly(); Unpoint(); arc?.Dispose(); pointed?.Dispose(); bonds.Dispose(); arm.Light(null); EndRead(); foeReads.Dispose(); hand.Dispose(); foeHand.Dispose(); field.Dispose(); if (!again) { arm.Idle(true); foeArm?.Idle(true); }
        }
    }
}
