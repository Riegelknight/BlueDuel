using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Duell.Rules
{
    /// <summary>
    /// Playing a duel again. The core cannot be copied, but the same decks and the same answers lead to the same table: that is how the virtual opponent gets a second one to try things out on.
    /// What it must not know is replaced there by guesses before anything is tried.
    /// </summary>
    public partial class Duel
    {
        struct Said { public int sign; public int[] a, seats; public (int, int) s0, s1; }
        readonly List<Said> past = new List<Said>(); List<Said> script; int at, until; bool woken;
        /// <summary>The question at which a repeated duel wakes up and goes its own way.</summary>
        Action<Duel> waking;
        /// <summary>False where a second core is too expensive (the Unity editor asks a helper program): then nobody dreams.</summary>
        public static bool Cheap = true;
        public bool Strayed { get; private set; }
        public bool Old => set.goat;

        /// <summary>The duel d once more up to the question it is asking right now.</summary>
        public Duel(Duel d, ITable table, Action<Duel> waking) : this(d.pool, table, d.set, true) { script = d.past; until = d.past.Count; this.waking = waking; }
        bool Asleep => script != null && !woken; bool Skips => script != null && at < until;
        static int Sign(Question q) => ((int)q.kind * 1000 + q.options.Count) * 2 + q.player + (q.key.Length << 20);

        int[] Again(Question q)
        {
            if (script == null || woken) return null; if (at >= until) { woken = true; Lists(0); Lists(1); fresh = true; Recalc(); waking(this); return null; }
            var s = script[at++]; if (s.sign != Sign(q)) { Strayed = true; throw new DuelStopped(); } place[0] = s.s0; place[1] = s.s1; q.seats = s.seats; return s.a;
        }
        void Keep(Question q, int[] a) { if (script == null) past.Add(new Said { sign = Sign(q), a = a, seats = q.seats, s0 = place[0], s1 = place[1] }); }
        bool Raised(int p)
        {
            if (script != null) { if (woken) return false; if (at >= until) return false; var s = script[at++]; if (s.sign != -1 - p) { Strayed = true; throw new DuelStopped(); } place[0] = s.s0; place[1] = s.s1; return s.a.Length > 0; }
            bool b = raised(p); past.Add(new Said { sign = -1 - p, a = b ? new int[1] : new int[0], s0 = place[0], s1 = place[1] }); return b;
        }

        /// <summary>Can this player know which card it is?</summary>
        public bool Known(CardInst c, int p)
        {
            if (c.OnField) return c.faceUp || c.ctrl == p || c.owner == p || c.seen; return c.loc == Loc.Grave || c.owner == p || c.seen || c.loc == Loc.Banish && c.faceUp || c.loc == Loc.None;
        }
        /// <summary>Everything player p cannot know becomes something else: the hidden cards of the other one are guessed, the own deck is shuffled, and chance starts somewhere else.</summary>
        public void Forget(int p, Random rng, Func<CardInst, CardDef> guess, bool searching = false)
        {
            int o = 1 - p; foreach (var l in new[] { Loc.Deck, Loc.Hand, Loc.Extra }) Reorder(o, l);
            var s = new StringBuilder("local function r(p,l,s,c) local x=Duel.GetFieldCard(p,l,s) if x then x:Recreate(c,nil,nil,nil,nil,nil,nil,nil,nil,nil,nil,nil,true) end end\n");
            void Become(CardInst c, CardDef d, uint code)
            {
                int side = c.OnField ? c.ctrl : c.owner, seq = c.OnField ? c.seq : Pile(side, c.loc).IndexOf(c); if (seq < 0) return; s.Append("r(").Append(Pl(side)).Append(',').Append((int)c.loc).Append(',').Append(seq).Append(',').Append(code).Append(")\n");
                c.trueDef = null; c.def = d; c.script = pool.ScriptOf(d); c.code = code; c.negated = false; c.atk = Math.Max(0, d.atk); c.dfs = Math.Max(0, d.def); c.level = d.level; c.attr = d.attr; c.race = d.type.ToLowerInvariant();
            }
            foreach (var c in cards) { if (Known(c, p)) continue; var d = guess(c); uint code = d == null ? 0 : data.Code(d.id, set.goat); if (code != 0 && code != c.code) Become(c, d, code); }
            // the cards of the own deck change places. Not while the player picks from it: they see it then, and the script that asks would find other cards under its hands and might search for ever
            if (!searching) { Reorder(p, Loc.Deck); var own = Pile(p, Loc.Deck); var mix = own.Select(c => (c.def, c.code)).ToList(); for (int i = mix.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (mix[i], mix[k]) = (mix[k], mix[i]); } for (int i = 0; i < own.Count; i++) if (own[i].code != mix[i].code) Become(own[i], mix[i].def, mix[i].code); }
            s.Append("for i=1,").Append(1 + rng.Next(40)).Append(" do Duel.GetRandomNumber(1,6) end\n"); core.Run(s.ToString()); fresh = true; Recalc();
        }
    }
}
