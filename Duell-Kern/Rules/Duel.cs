using System;
using System.Collections.Generic;
using System.Linq;

namespace Duell.Rules
{
    public enum Phase : byte { Draw, Standby, Main1, Battle, Main2, End }
    public enum Act : byte { None, Summon, SetMonster, SpecialSummon, Flip, ToAtk, ToDef, Activate, SetSpell, Attack, ToBattle, ToMain2, EndTurn, Pass, Pick, Yes, No, Direct }
    public enum Ask : byte { Idle, Battle, Chain, YesNo, Cards, Option, Number }

    public class Choice { public int uid = -1; public Act act; public string text = ""; public int n; }
    /// <summary>One decision of one player. The answer is a list of indices into options (empty = cancelled).</summary>
    public class Question
    {
        public int player; public Ask kind; public string key = "", arg = ""; public int min = 1, max = 1, source = -1; public bool cancel;
        public List<Choice> options = new List<Choice>(); /// <summary>Comes with the answer: for each chosen card the own monster zone it was laid on, 255 = none.</summary>
        public int[] seats;
    }
    public enum NoteKind : byte
    {
        Start, Turn, Phase, Draw, Summon, Set, SpecialSummon, Flip, Position, Activate, Resolve, Negated, Attack, Destroyed, Move, Damage, Heal, Target, Equip, Counter, Coin, Die, Shuffle, Win, Info, Reveal, BattleHit, Control, Pay, Done, Sign,
        /// <summary>What a player has decided or named (text: see Tells); a card whose effect works on without being activated; one that came too late for its effect.</summary>
        Chosen, Works, Missed
    }
    /// <summary>Something both players should see happen. a and b are card uids.</summary>
    public class Note { public NoteKind kind; public int player, a = -1, b = -1, n; public string text = ""; /// <summary>Shown to this player alone; -1 = to both.</summary>
        public int only = -1; }
    public interface ITable { int[] Decide(Question q); void Show(Note n); }
    public class DuelStopped : Exception { }

    public class CardInst
    {
        /// <summary>stamp changes whenever the card becomes a new one for the rules (another place, turned face-down). code: the card in the rules core.</summary>
        public int uid, owner, ctrl, seq, stamp, turnPlaced = -1, turnSummoned = -1, attackedTurn = -1; public uint code;
        /// <summary>trueDef: what it is while def shows something else (a trap that became a monster).</summary>
        public CardDef def, trueDef; public Script script; public Loc loc; public bool faceUp, defPos, special, negated;
        public readonly Dictionary<string, int> counters = new Dictionary<string, int>(); public CardInst equipTo, link;
        /// <summary>How many turns it has counted for itself, as cards do that stay for a number of turns.</summary>
        public int turns;
        /// <summary>It lies hidden, but the other player knows what it is.</summary>
        public bool seen;
        public int atk, dfs, level; public string attr = "", race = ""; public ulong flags; public readonly HashSet<int> ever = new HashSet<int>();
        public bool Has(SOp op) => (int)op < 64 && (flags >> (int)op & 1) != 0;
        public bool OnField => (loc & Loc.Field) != 0;
        public CT Kind => loc == Loc.Sp && def.IsMonster ? CT.Spell : def.Kind;
        public int Counter(string k) => counters.TryGetValue(k, out var n) ? n : 0;
        public override string ToString() => def.name;
    }

    public class Link { public CardInst card; public Effect e; public int player, stamp; public List<CardInst> targets = new List<CardInst>(); public bool negated; }

    public class Side
    {
        public int lp = 8000;
        public List<CardInst> deck = new List<CardInst>(), hand = new List<CardInst>(), grave = new List<CardInst>(), banish = new List<CardInst>(), extra = new List<CardInst>();
        public CardInst[] mon = new CardInst[5], sp = new CardInst[6];         // sp[5] = field spell
        public List<CardInst> List(Loc l) => l == Loc.Deck ? deck : l == Loc.Hand ? hand : l == Loc.Grave ? grave : l == Loc.Banish ? banish : extra;
        public IEnumerable<CardInst> Mons => mon.Where(c => c != null);
        public IEnumerable<CardInst> Sps => sp.Where(c => c != null);
    }

    /// <summary>goat: the rules and cards of 2005 instead of those of April 2010. stacked: the decks stay as they are, the first card is the top one.</summary>
    public class DuelSetup { public bool goat, stacked; /// <summary>5D's: both are on the move, a field spell can neither be activated nor set from the hand.</summary>
        public bool ride; public int seed, first, lp = 8000, hand = 5; public List<int>[] main = new List<int>[2], extra = new List<int>[2]; }

    /// <summary>
    /// A duel. The rules are those of EDOPro: its core (Core/Core.cs) runs the scripts of the cards and decides everything; this class follows it and asks both players through ITable.
    /// It runs in its own thread. This file: the table. Duel.Course.cs: what the core tells. Duel.Ask.cs: what it asks. Duel.Look.cs: what the virtual opponent has to know.
    /// </summary>
    public partial class Duel
    {
        public readonly CardPool pool; public readonly ITable table; readonly DuelSetup set;
        public readonly Side[] P = { new Side(), new Side() };
        public readonly List<CardInst> cards = new List<CardInst>();
        public int turn, active, winner = -1; public Phase phase; public string winReason = "";
        public readonly List<Link> chain = new List<Link>(); public CardInst attacker, target;
        public volatile bool stop;
        /// <summary>Does this player hold a hand up right now? Then the game stops for them at every step, whether they can do something or not.</summary>
        public Func<int, bool> raised = _ => false;
        /// <summary>The place a player chose for the card they are playing now (uid -1 = none).</summary>
        public readonly (int uid, int seq)[] place = { (-1, 0), (-1, 0) };

        /// <summary>How the core is reached: set once at the start (the library itself, or a helper program in the Unity editor).</summary>
        public static Func<RuleData, ICore> Make = d => new NativeCore(d);
        public static Action<string> Log = _ => { };
        readonly ICore core; readonly RuleData data; readonly Random dice;

        public Duel(CardPool pool, ITable table, DuelSetup setup, bool dreamt = false)
        {
            this.pool = pool; this.table = table; set = setup; data = RuleData.Now; core = Make(data); if (dreamt && core is NativeCore k) k.quick = true; dice = new Random(setup.seed);
            for (int p = 0; p < 2; p++)
            {
                P[p].lp = setup.lp; foreach (var id in setup.main[p]) Create(id, p, Loc.Deck); foreach (var id in setup.extra[p] ?? new List<int>()) Create(id, p, Loc.Extra);
                if (!setup.stacked) { var l = P[p].deck; for (int i = l.Count - 1; i > 0; i--) { int j = dice.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); } }
            }
        }
        void Create(int id, int p, Loc l) { var d = pool.Get(id); uint k = d == null ? 0 : data.Code(id, set.goat); if (k == 0) { Log("Karte unbekannt: " + id); return; } var c = new CardInst { uid = cards.Count, def = d, owner = p, ctrl = p, loc = l, script = pool.ScriptOf(d), code = k }; Reset(c); cards.Add(c); P[p].List(l).Add(c); }
        /// <summary>The card is somewhere else now and has forgotten everything.</summary>
        void Reset(CardInst c)
        {
            c.stamp++; if (c.trueDef != null) { c.def = c.trueDef; c.trueDef = null; } c.counters.Clear(); c.turns = 0; c.equipTo = c.link = null; c.seen = false; c.special = c.negated = false; c.turnPlaced = c.turnSummoned = c.attackedTurn = -1; c.flags = 0;
            c.atk = Math.Max(0, c.def.atk); c.dfs = Math.Max(0, c.def.def); c.level = c.def.level; c.attr = c.def.attr; c.race = c.def.type.ToLowerInvariant();
        }

        // ------------------------------------------------------------------ talking to the players
        void Say(NoteKind k, int player, CardInst a = null, CardInst b = null, int n = 0, string text = "", int only = -1) { if (stop) throw new DuelStopped(); if (Asleep) return; Recalc(); table.Show(new Note { only = only, kind = k, player = player, a = a?.uid ?? -1, b = b?.uid ?? -1, n = n, text = text }); }
        int[] Decide(Question q)
        {
            if (stop) throw new DuelStopped(); if (Again(q) is int[] was) return was; Recalc();
            var a = table.Decide(q) ?? new int[0]; if (stop) throw new DuelStopped();
            a = a.Where(i => i >= 0 && i < q.options.Count).Distinct().Take(q.max).ToArray();
            if (a.Length < q.min && !(q.cancel && a.Length == 0)) a = a.Concat(Enumerable.Range(0, q.options.Count).Where(i => !a.Contains(i))).Take(q.min).ToArray();
            Keep(q, a); return a;
        }
        bool YesNo(int p, string key, CardInst src = null, string arg = "")
        {
            var q = new Question { player = p, kind = Ask.YesNo, key = key, arg = arg, source = src?.uid ?? -1 };
            q.options.Add(new Choice { act = Act.Yes }); q.options.Add(new Choice { act = Act.No }); var a = Decide(q); return a.Length > 0 && a[0] == 0;
        }
        /// <summary>What the question "which effect" is about, for the player that is no person.</summary>
        public List<Effect> choosing;
        public Effect Aiming => chain.Count > 0 ? chain[chain.Count - 1].e : null;
        int Option(int p, string key, List<string> labels, CardInst src = null)
        {
            var q = new Question { player = p, kind = Ask.Option, key = key, source = src?.uid ?? -1 }; foreach (var l in labels) q.options.Add(new Choice { act = Act.Pick, text = l });
            var a = Decide(q); return a.Length > 0 ? a[0] : 0;
        }
        class DuelOver : Exception { }
        void Win(int p, string why) { if (winner >= 0) return; winner = p; winReason = why; Say(NoteKind.Win, p, null, null, 0, why); throw new DuelOver(); }
    }
}
