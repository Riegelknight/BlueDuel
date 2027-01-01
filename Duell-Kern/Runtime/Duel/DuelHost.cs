using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Duell.Rules;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Runs the rules in their own thread on the host's headset and tells each player only what this player may see.
    /// Both players get the same kind of messages, the host's own ones just skip the radio.
    /// </summary>
    public class DuelHost : ITable
    {
        public readonly Rules.Duel duel;
        /// <summary>Messages for player 0 (here) and 1 (other headset or practice opponent).</summary>
        public readonly ConcurrentQueue<(int to, byte[] data)> outbox = new ConcurrentQueue<(int, byte[])>();
        public volatile string error; /// <summary>Only for Probe.Play: what the AI would answer in place of the player here, with the number of the question.</summary>
        public Func<Question, int[]> pilot; public volatile Tuple<int, int[]> hint;
        readonly Mind bot; readonly Thread thread; readonly object gate = new object();
        readonly Dictionary<int, Rec>[] known = { new Dictionary<int, Rec>(), new Dictionary<int, Rec>() };
        readonly Dictionary<int, int>[] seen = { new Dictionary<int, int>(), new Dictionary<int, int>() };     // uid -> stamp of a card that was shown
        readonly HashSet<int>[] tokensSent = { new HashSet<int>(), new HashSet<int>() };
        int nr; int[] answer, laid; byte[] open; int openFor = -1; int sync, seat; bool? played; volatile bool resume, ended;

        public DuelHost(CardPool pool, DuelSetup setup, bool practice)
        {
            duel = new Rules.Duel(pool, this, setup) { raised = Raised };
            if (practice) bot = new Mind(duel, setup.seed) { time = 1600, workers = 2 };
            thread = new Thread(Run, 8 << 20) { IsBackground = true, Name = "Regeln" };
        }
        public void Start() => thread.Start();
        public void Stop() { duel.stop = true; lock (gate) Monitor.PulseAll(gate); }
        void Run()
        {
            try { duel.Run(); }
            catch (DuelStopped) { }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; Debug.LogError("[Duell] Regelwerk: " + e); }
        }

        /// <summary>The other headset is back after a lost connection: it gets everything again.</summary>
        public void Resume() => resume = true;
        public void Answer(int player, int question, int[] picks, int place = 255, int[] seats = null) { lock (gate) { if (question == nr && player == openFor) { answer = picks; seat = place; laid = seats; Monitor.PulseAll(gate); } } }
        /// <summary>A player has seen everything up to this point; hand = they want to step in (thumb on middle finger).</summary>
        public void Played(int player, int number, bool hand) { lock (gate) { if (number == sync && player == openFor) { played = hand; Monitor.PulseAll(gate); } } }
        /// <summary>Asked by the rules at every step where a player may stop the game. They wait until this player has seen what happened, otherwise the sign would come too late.</summary>
        bool Raised(int p)
        {
            if (bot != null && p == 1) return false; var f = State(p, false); if (f.cards.Count > 0) Send(p, f.Bytes());
            lock (gate) { played = null; openFor = p; var m = Proto.Sync(++sync); Send(p, m); while (played == null) Pause(p, m, false); openFor = -1; return played.Value; }
        }
        /// <summary>One moment of waiting for a player, inside the lock. After a lost connection the other headset gets the whole table and the open message again.</summary>
        void Pause(int p, byte[] message, bool asks)
        {
            if (duel.stop) throw new DuelStopped(); if (resume) { resume = false; Send(1, State(1, true).Bytes()); if (p == 1) Send(1, message); else if (asks) Send(1, Proto.Wait()); } Monitor.Wait(gate, 100);
        }
        /// <summary>A player gives up: the other one wins at once.</summary>
        public void GiveUp(int player)
        {
            Stop(); var f = new Frame { hasNote = true, kind = NoteKind.Win, player = 1 - player, text = "giveup" };
            for (int v = 0; v < 2; v++) { f.lp = new[] { duel.P[0].lp, duel.P[1].lp }; f.turn = duel.turn; f.active = duel.active; f.phase = duel.phase; Send(v, f.Bytes()); }
            ended = true;
        }
        void Send(int v, byte[] b) { if (ended) return; if (v == 0 || bot == null) outbox.Enqueue((v, b)); }

        // ------------------------------------------------------------------ what a player may see
        static int IdOf(CardInst c) { var d = c.trueDef ?? c.def; return d.id != 0 ? d.id : TokenId(d, c.uid); }
        /// <summary>The rest by twelve says which of several looks it has: four sheep, four colours. See Library.Face.</summary>
        static int TokenId(CardDef d, int uid) { unchecked { int h = 17; foreach (char x in d.name) h = h * 31 + x; h = h * 31 + d.atk; h = h * 31 + d.def; h = h * 31 + d.by; return -1 - ((h & 0x3ffffff) * 12 + uid % 12); } }
        bool Visible(CardInst c, int v)
        {
            if (c.OnField) return duel.Known(c, v);      // face-down, but both know what lies there: turned down before everybody's eyes, shown, set out of the graveyard. Mixed face-down (Magical Hats) nobody knows it any more
            switch (c.loc) { case Loc.Hand: return duel.Known(c, v);      // added to the hand before everybody's eyes, or played with an open hand
                 case Loc.Grave: return true; case Loc.Banish: return c.faceUp || c.owner == v || Shown(c, v); case Loc.Extra: return c.owner == v; default: return false; }
        }
        bool Shown(CardInst c, int v) => (c.loc != Loc.Hand || duel.Known(c, v)) && seen[v].TryGetValue(c.uid, out int s) && s == c.stamp;
        Frame State(int v, bool full)
        {
            var d = duel; var f = new Frame { full = full, turn = d.turn, active = d.active, phase = d.phase }; f.lp[0] = d.P[0].lp; f.lp[1] = d.P[1].lp; if (full) { known[v].Clear(); tokensSent[v].Clear(); }
            foreach (var c in d.cards)
            {
                var r = new Rec { uid = c.uid, loc = c.loc, owner = (byte)c.owner, ctrl = (byte)c.ctrl, equip = -1 };
                if (c.loc != Loc.None)
                {
                    r.id = Visible(c, v) ? IdOf(c) : 0; r.faceUp = c.faceUp; r.defPos = c.defPos;
                    if (c.OnField) { r.seq = (byte)c.seq; if (r.id != 0) { r.atk = c.atk; r.def = c.dfs; r.level = (byte)Mathf.Clamp(c.level, 0, 99); r.negated = c.negated; } foreach (var k in c.counters.Values) r.counters += (byte)k; r.turns = (byte)Mathf.Clamp(c.turns, 0, 7); r.equip = (c.equipTo ?? c.link)?.uid ?? -1; }
                    else if (c.loc == Loc.Hand || c.loc == Loc.Grave || c.loc == Loc.Banish) r.seq = (byte)Mathf.Min(255, d.P[c.owner].List(c.loc).IndexOf(c));
                    if (r.id < 0 && tokensSent[v].Add(r.id)) { var t = c.trueDef ?? c.def; f.tokens.Add(new CardDef { id = r.id, by = t.by, name = t.name, type = t.type, attr = t.attr, level = t.level, atk = t.atk, def = t.def, frame = "token" }); }
                }
                if (known[v].TryGetValue(c.uid, out var old) ? old.Equals(r) : c.loc == Loc.None) continue;
                known[v][c.uid] = r; f.cards.Add(r);
            }
            return f;
        }

        // ------------------------------------------------------------------ ITable, called by the rules thread
        public void Show(Note n)
        {
            var a = n.a >= 0 ? duel.cards[n.a] : null; var b = n.b >= 0 ? duel.cards[n.b] : null;
            if (n.kind == NoteKind.Reveal && a != null) for (int v = 0; v < 2; v++) if (n.only < 0 || n.only == v) seen[v][a.uid] = a.stamp;
            bool open = n.kind == NoteKind.Reveal || n.kind == NoteKind.Activate || n.kind == NoteKind.Resolve || n.kind == NoteKind.Negated || n.kind == NoteKind.Destroyed || n.kind == NoteKind.Flip || n.kind == NoteKind.Damage;
            for (int v = 0; v < 2; v++)
            {
                if (v == 1 && bot != null) break; if (n.only >= 0 && n.only != v) continue;      // the other one does not even learn which card it was
                var f = State(v, false); f.hasNote = true; f.kind = n.kind; f.player = n.player; f.a = n.a; f.b = n.b; f.n = n.n; f.text = n.text;
                if (a != null && (open || Visible(a, v))) f.aId = IdOf(a); if (b != null && Visible(b, v)) f.bId = IdOf(b);
                Send(v, f.Bytes());
            }
        }

        /// <summary>An error while the computer thinks must not end the duel: then it does the plainest thing, nothing or the first that is allowed.</summary>
        int[] Thinks(Question q)
        {
            try { return bot.Decide(q); } catch (DuelStopped) { throw; } catch (Exception e) { Debug.LogError("[Duell] KI: " + e); return Plainest(q); }
        }
        public static int[] Plainest(Question q)
        {
            int n = q.options.Count; if (n == 0) return new int[0]; if (q.kind == Ask.Idle || q.kind == Ask.Battle || q.kind == Ask.Chain) return new[] { n - 1 }; if (q.cancel) return new int[0]; var a = new int[Mathf.Clamp(q.min, 1, n)]; for (int i = 0; i < a.Length; i++) a[i] = i; return a;
        }
        public int[] Decide(Question q)
        {
            int p = q.player; if (bot != null && p == 1) return Thinks(q);
            for (int v = 0; v < 2; v++) { var f = State(v, false); if (f.cards.Count > 0) Send(v, f.Bytes()); }
            var m = new AskMsg { kind = q.kind, key = q.key, arg = q.arg, min = q.min, max = Mathf.Min(q.max, 255), cancel = q.cancel, source = q.source, sourceId = q.source >= 0 && (Visible(duel.cards[q.source], p) || Shown(duel.cards[q.source], p)) ? IdOf(duel.cards[q.source]) : 0 };
            foreach (var o in q.options)
            {
                var c = o.uid >= 0 ? duel.cards[o.uid] : null;
                m.options.Add(new AskOption { uid = o.uid, act = o.act, text = o.text, n = o.n, id = c != null && (Visible(c, p) || Shown(c, p) || c.loc == Loc.Deck) ? IdOf(c) : 0 });
            }
            int[] said = null; if (pilot != null && p == 0) try { said = pilot(q); } catch (Exception e) { Debug.LogError("[Duell] KI: " + e); said = Plainest(q); }
            lock (gate)
            {
                m.nr = ++nr; if (said != null) hint = Tuple.Create(nr, said); answer = laid = null; openFor = p; open = m.Bytes(); Send(p, open); Send(1 - p, Proto.Wait());
                while (answer == null) Pause(p, open, true);
                openFor = -1; q.seats = laid; if (seat < 5 && answer.Length == 1 && answer[0] < q.options.Count) duel.place[p] = (q.options[answer[0]].uid, seat); return answer;
            }
        }
    }
}
