using System;
using System.Collections.Generic;
using System.Linq;

namespace Duell.Rules
{
    /// <summary>Who looks: the card and its player. For filters and numbers out of a card text.</summary>
    public class Ctx { public CardInst self; public int player; }

    /// <summary>The table as the reader of the card texts describes it. Nothing here decides anything: the virtual opponent weighs its cards with it.</summary>
    public partial class Duel
    {
        public List<CardInst> Find(Filter f, Ctx x) => cards.Where(c => (c.loc & (f.loc == 0 ? Loc.Field : f.loc)) != 0 && Match(f, c, x)).ToList();
        public bool Named(CardInst c, string n) => string.Equals(c.def.name, n, StringComparison.OrdinalIgnoreCase) || c.script.alsoNamed.Any(a => string.Equals(a, n, StringComparison.OrdinalIgnoreCase));
        public bool InGroup(CardInst c, string g) => c.def.name.IndexOf(g, StringComparison.OrdinalIgnoreCase) >= 0 || c.script.alsoNamed.Any(a => a.IndexOf(g, StringComparison.OrdinalIgnoreCase) >= 0);
        public bool Match(Filter f, CardInst c, Ctx x)
        {
            if (f == null) return true;
            if (f.loc != 0 && (c.loc & f.loc) == 0) return false;
            if (f.kind != 0 && (c.Kind & f.kind) == 0) return false;
            int side = c.OnField ? c.ctrl : c.owner;
            if (f.who == Who.Me && side != x.player || f.who == Who.Opp && side == x.player) return false;
            if (f.other && c == x.self || f.ownHand && c.loc == Loc.Hand && side != x.player) return false;
            if (c.OnField)
            {
                if (f.faceUp.HasValue && c.faceUp != f.faceUp.Value) return false;
                if (f.def.HasValue && (c.loc != Loc.Mon || c.defPos != f.def.Value)) return false;
                bool ident = f.need != 0 || f.attrs.Count + f.races.Count + f.names.Count + f.groups.Count + f.notAttrs.Count + f.notRaces.Count > 0 || f.lvMin > 0 || f.lvMax < 99 || f.atkMin >= 0 || f.atkMax < int.MaxValue || f.defMin >= 0 || f.defMax < int.MaxValue;
                if (ident && !c.faceUp && (f.need & (Sub.Field | Sub.Token)) == 0) return false;
            }
            var subs = c.def.Subs; if (f.need != 0 && (subs & f.need) != f.need) { if (!(f.need == Sub.Normal && c.def.Is(Sub.Gemini) && (c.loc & (Loc.Field | Loc.Grave)) != 0)) return false; }
            if ((f.not & subs) != 0) return false;
            if (f.attrs.Count > 0 && !f.attrs.Contains(c.attr) || f.notAttrs.Contains(c.attr)) return false;
            if (f.races.Count > 0 && !f.races.Contains(c.race) || f.notRaces.Contains(c.race)) return false;
            if (f.names.Count > 0 && !f.names.Any(n => Named(c, n))) return false;
            if (f.groups.Count > 0 && !f.groups.Any(g => InGroup(c, g))) return false;
            if (f.except.Any(n => Named(c, n))) return false;
            if ((f.lvMin > 0 || f.lvMax < 99) && (!c.def.IsMonster || c.level < f.lvMin || c.level > f.lvMax)) return false;
            if ((f.atkMin >= 0 || f.atkMax < int.MaxValue) && (!c.def.IsMonster || c.atk < f.atkMin || c.atk > f.atkMax)) return false;
            if ((f.defMin >= 0 || f.defMax < int.MaxValue) && (!c.def.IsMonster || c.dfs < f.defMin || c.dfs > f.defMax)) return false;
            if (f.attacking && c != attacker || f.isEvent) return false; if (f.equippedToSelf && c.equipTo != x.self) return false;
            if (f.specialSummoned && !c.special || f.normalSummoned && (c.special || c.turnSummoned < 0)) return false;
            if (f.counter != null && c.Counter(f.counter) == 0 || f.attackedNow && c.attackedTurn != turn) return false;
            return true;
        }

        /// <summary>What is looked for, short enough to be sent along with the question: "kind;types;level from;to;ATK from;to;attributes;races". Empty where these words would not tell the whole truth.</summary>
        public static string Wanted(Filter f)
        {
            if (f.names.Count > 0 || f.groups.Count > 0 || f.except.Count > 0 || f.not != 0 || f.notAttrs.Count > 0 || f.notRaces.Count > 0 || f.lvPlus >= 0 || f.levelAsPrev || f.ofRace || f.belowEvent || f.belowSelf || f.belowStake || f.atkIs != null || f.counter != null || f.holds != null || f.defMin >= 0 || f.defMax != int.MaxValue || f.kind == CT.SpellTrap && f.need != 0) return "";
            return $"{(int)f.kind};{(int)f.need};{f.lvMin};{f.lvMax};{f.atkMin};{f.atkMax};{string.Join(",", f.attrs)};{string.Join(",", f.races)}";
        }
        /// <summary>The core only says "discard"; the text of the card says what. Empty if its wording does not fit what the core offers.</summary>
        string Told(CardInst src, string key, List<CardInst> l, int min, int max)
        {
            var e = chain.Count > 0 ? chain[Math.Max(0, solving > 0 ? solving - 1 : chain.Count - 1)].e : null; if (e == null || src == null) return ""; var x = new Ctx { self = src, player = src.OnField ? src.ctrl : src.owner };
            if (key == "target") return e.steps.FirstOrDefault(s => s.sel.kind == SelKind.Targets)?.op.ToString() ?? "";
            var f = e.cost.Concat(e.steps).FirstOrDefault(s => "do" + s.op == key && s.sel.kind == SelKind.Choose && s.sel.f != null)?.sel.f; return f != null && f.min == min && l.All(c => c != null && Match(f, c, x)) ? Wanted(f) : "";
        }
        /// <summary>A number of a card text as it stands right now; 0 for what only shows while the effect resolves.</summary>
        public int Value(Num n, Ctx x)
        {
            if (n == null) return 0; int v; var c = n.sel == null || n.sel.kind == SelKind.Self ? x.self : n.sel.kind == SelKind.Equipped ? x.self?.equipTo : n.sel.kind == SelKind.Attacker ? attacker : n.sel.kind == SelKind.Targets && chain.Count > 0 ? chain[chain.Count - 1].targets.FirstOrDefault() : null;
            switch (n.of)
            {
                case NumOf.Const: return n.k; case NumOf.UpTo: v = 1; break; case NumOf.Lp: v = P[x.player].lp; break; case NumOf.OppLp: v = P[1 - x.player].lp; break; case NumOf.LpDiff: v = P[x.player].lp - P[1 - x.player].lp; break;
                case NumOf.Count: v = Find(n.f, x).Count + (n.f2 != null ? Find(n.f2, x).Count : 0); break; case NumOf.SumAtk: v = Find(n.f, x).Sum(k => k.atk); break; case NumOf.Counters: v = c?.Counter(n.counter) ?? 0; break;
                case NumOf.Atk: v = c?.atk ?? 0; break; case NumOf.Def: v = c?.dfs ?? 0; break; case NumOf.Level: v = c?.level ?? 0; break; case NumOf.OrigAtk: v = Math.Max(0, c?.def.atk ?? 0); break; case NumOf.OrigDef: v = Math.Max(0, c?.def.def ?? 0); break; default: v = 0; break;
            }
            return v * (n.k == 0 ? 1 : n.k) / Math.Max(1, n.div);
        }
    }
}
