using System;
using System.Collections.Generic;
using System.Linq;

namespace Duell.Rules
{
    /// <summary>
    /// The virtual opponent. It weighs what a card would do right now: whose cards go, how much damage it makes, what it costs. It only uses what a player at its place could see;
    /// face-down cards and the other hand are unknown to it. random = true plays anything legal (used to test the engine).
    /// </summary>
    public partial class Bot
    {
        readonly Random rng; readonly bool random; public Duel duel; int acts, lastTurn; readonly HashSet<(int, int)> tried = new HashSet<(int, int)>(); readonly Dictionary<int, int> started = new Dictionary<int, int>();
        public Bot(int seed, bool random) { rng = new Random(seed); this.random = random; }
        /// <summary>The same player in a duel it only imagines.</summary>
        public Bot(Bot b, Duel d) { rng = new Random(b.lastTurn); duel = d; acts = b.acts; lastTurn = b.lastTurn; tried = new HashSet<(int, int)>(b.tried); started = new Dictionary<int, int>(b.started); }
        public int[] Decide(Question q) { var a = Choose(q); Remember(q, a); return a; }
        public void Remember(Question q, int[] a)
        {
            if (random || a.Length == 0 || a[0] >= q.options.Count) return; var o = q.options[a[0]];
            if (q.kind == Ask.Idle) { acts++; if (o.act == Act.Activate || o.act == Act.SpecialSummon) tried.Add((o.uid, o.n)); } else if (q.kind == Ask.Chain && o.uid >= 0) { started.TryGetValue(o.uid, out int k); started[o.uid] = k + 1; }
        }
        /// <summary>Cards for nothing: nobody has to think about that.</summary>
        public bool Plain(Question q, int[] a) => q.kind == Ask.Idle && a.Length == 1 && q.options[a[0]].act == Act.Activate && Fuel(duel.cards[q.options[a[0]].uid], q.options[a[0]].n, q.player);
        public int[] Choose(Question q)
        {
            int n = q.options.Count; if (n == 0) return new int[0];
            if (duel.turn != lastTurn) { lastTurn = duel.turn; acts = 0; tried.Clear(); started.Clear(); }
            if (random)
            {
                if (q.kind == Ask.Idle && ++acts > 25) return new[] { n - 1 };
                if (q.cancel && rng.Next(12) == 0) return new int[0]; int k = rng.Next(q.min, q.max + 1);
                return Enumerable.Range(0, n).OrderBy(_ => rng.Next()).Take(Math.Max(q.kind == Ask.Idle ? 1 : k, 1)).ToArray();
            }
            int me = q.player; CardInst C(Choice o) => o.uid >= 0 ? duel.cards[o.uid] : null;
            int Best(Func<Choice, int> v, out int value) { int b = 0; value = int.MinValue; for (int i = 0; i < n; i++) { int x = v(q.options[i]); if (x > value) { value = x; b = i; } } return b; }
            switch (q.kind)
            {
                case Ask.Idle:
                    if (acts >= 30) return new[] { q.options.FindIndex(o => o.act == Act.EndTurn) is int e && e >= 0 ? e : n - 1 };
                    return new[] { Best(o => Idle(o, C(o), me), out _) };
                case Ask.Battle: return new[] { Best(o => { var c = C(o); if (o.act == Act.Attack) return Prey(c, out var t) ? 100 + (t == null ? 5000 : 0) + c.atk : -1; return o.act == Act.ToMain2 ? 0 : -2; }, out _) };
                case Ask.Chain:
                    {
                        bool free = q.key == "trigger" && q.arg != "later"; int c = Best(o => o.act == Act.Pass || o.uid < 0 ? (free ? -1000000 : 280) : Gain(C(o), o.n, me) + (free ? 400 : 0), out int v); if (free && v < 0) return new int[0];
                        // an effect that is negated again and again and may start again each time: enough is enough
                        if (q.options[c].uid >= 0) { started.TryGetValue(q.options[c].uid, out int k); if (k >= 5) return new int[0]; } return new[] { c };
                    }
                case Ask.YesNo:
                    if (q.key == "defense") return new[] { q.source >= 0 && Math.Max(0, duel.cards[q.source].def.atk) < Top(1 - me) && !Lethal(me) ? 0 : 1 };
                    return new[] { 0 };
                case Ask.Cards: return Cards(q, me, C);
                default:
                    if (q.key == "effect" && duel.choosing != null && duel.choosing.Count == n && q.source >= 0) { var c = duel.cards[q.source]; return new[] { Enumerable.Range(0, n).OrderByDescending(i => Gain(c, duel.choosing[i], me)).First() }; }
                    return new[] { q.key == "attribute" || q.key == "coin" ? rng.Next(n) : q.key == "zone" ? Math.Max(0, q.options.FindIndex(o => o.text.StartsWith("zone:1:0"))) : 0 };
            }
        }

        // ------------------------------------------------------------------ the table as this player sees it
        /// <summary>The strongest monster of a player that could attack or stand in the way.</summary>
        int Top(int p) => duel.P[p].Mons.Select(m => m.faceUp ? m.defPos ? m.dfs : m.atk : m.ctrl == p ? 1400 : 0).DefaultIfEmpty(0).Max();
        int Reach(int p) => duel.P[p].Mons.Where(m => m.faceUp).Select(m => m.atk).DefaultIfEmpty(0).Max();
        bool Lethal(int me) => !duel.P[1 - me].Mons.Any() && duel.P[me].Mons.Where(m => m.faceUp && !m.defPos).Sum(m => m.atk) >= duel.P[1 - me].lp;
        int Worth(CardInst c, int me)
        {
            if (c.OnField && !c.faceUp && c.ctrl != me) return c.loc == Loc.Mon ? 1350 : 1150; bool lasts = c.def.Is(Sub.Continuous) || c.def.Is(Sub.Equip) || c.def.Is(Sub.Field);
            if (!c.def.IsMonster) return !c.OnField ? 900 : !c.faceUp ? 1000 : lasts || c.loc == Loc.Sp && c.def.IsMonster ? 1200 : 60;
            return c.def.Is(Sub.Token) ? 250 + c.atk / 2 : 450 + (c.OnField ? Math.Max(c.atk, c.defPos ? c.dfs * 3 / 4 : 0) : Math.Max(0, c.def.atk)) + (c.def.Is(Sub.Effect) && !c.negated ? 200 : 0);
        }
        int Taken(CardInst c, int me) => (c.OnField ? c.ctrl : c.owner) == me ? -Worth(c, me) : Worth(c, me);
        static bool Harms(Op op, CardInst c) => op == Op.Destroy || op == Op.Control || op == Op.FaceDown || op == Op.PosChange || op == Op.ToDef || op == Op.HalfAtk || op == Op.NegateCardEffects || op == Op.NegateEffect || op == Op.Swap || op == Op.NoAttackThisTurn
            || (op == Op.Banish || op == Op.ToGrave || op == Op.ToHand || op == Op.ToDeck || op == Op.ToDeckTop || op == Op.ToDeckBottom) && (c == null || c.OnField || op == Op.Banish && c.loc == Loc.Grave);
        bool Harms(Step s, Ctx x, CardInst c) => Harms(s.op, c) || (s.op == Op.Atk || s.op == Op.Def || s.op == Op.SetAtk) && Num(s.n, x) < (s.op == Op.SetAtk ? 500 : 0);
        int Num(Num n, Ctx x) { try { return n.of == NumOf.Atk || n.of == NumOf.OrigAtk ? Math.Max(Reach(1 - x.player), 0) : duel.Value(n, x); } catch (Exception) { return 0; } }

        // ------------------------------------------------------------------ what an effect would bring
        int Gain(CardInst c, int index, int me)
        {
            var e = c.script.effects.FirstOrDefault(k => k.index == index); return e == null ? 100 : Gain(c, e, me);
        }
        int Gain(CardInst c, Effect e, int me)
        {
            if (e.modes != null && e.modes.Count > 0) return e.modes.Max(m => Gain(c, m, me)); var x = new Ctx { self = c, player = me }; int v = 0;
            foreach (var s in e.cost) v -= Cost(s, c, x, me); foreach (var s in e.steps) v += Gain(s, e, x, me, 0);
            if (e.steps.Count == 0) v += c.def.Is(Sub.Equip) && c.loc == Loc.Hand ? Equip(c, x, me) : 350;      // a card that stays: its lasting rules are its gain
            return v;
        }
        int Equip(CardInst c, Ctx x, int me)
        {
            int up = c.script.statics.Where(s => s.op == SOp.Atk).Sum(s => Num(s.atk ?? 0, x)); bool control = c.script.statics.Any(s => s.op == SOp.CannotAttack) || c.script.effects.Any(k => k.steps.Any(s => s.op == Op.Control)); return control || up < 0 ? duel.P[1 - me].Mons.Any(m => m.faceUp) ? 900 : -900 : duel.P[me].Mons.Any(m => m.faceUp && !m.defPos) ? 500 + up / 2 : -900;
        }
        int Cost(Step s, CardInst c, Ctx x, int me)
        {
            int n = Math.Max(1, Num(s.n, x)); var P = duel.P[me];
            switch (s.op)
            {
                case Op.PayLp: return n >= P.lp ? 99999 : n / 6 + (P.lp - n < 1000 ? 700 : 0); case Op.PayHalf: return P.lp / 14; case Op.Discard: return 330; case Op.DiscardHand: return P.hand.Count * 300;
                case Op.Tribute: return s.sel.kind == SelKind.Self ? Worth(c, me) * 3 / 4 : 600; case Op.Destroy: case Op.ToGrave: return s.sel.kind == SelKind.Self ? 250 : 450; default: return 60;
            }
        }
        int Gain(Step s, Effect e, Ctx x, int me, int deep)
        {
            if (deep > 2) return 0; var mine = duel.P[me]; var foe = duel.P[1 - me]; int n = Num(s.n, x); bool toMe = s.who == Who.Me || s.who == Who.Turn && duel.active == me, both = s.who == Who.Both || s.both; var last = duel.chain.Count > 0 ? duel.chain[duel.chain.Count - 1] : null;
            switch (s.op)
            {
                case Op.Draw: case Op.GiveDraw: n = Math.Max(1, n); return both ? 60 : toMe ? (mine.deck.Count <= n ? -99999 : 520 * n) : -500 * n;
                case Op.Damage: { int lost = both || toMe ? n : 0, hit = both || !toMe ? n : 0; return (lost >= mine.lp ? -99999 : -lost * 2 / 5) + (hit >= foe.lp ? 50000 : hit * 2 / 5); }
                case Op.Heal: return toMe ? n / 7 : -n / 7; case Op.PayLp: case Op.PayHalf: return -Cost(s, x.self, x, me); case Op.SetLp: return 0;
                case Op.Discard: case Op.DiscardRandom: n = Math.Max(1, n); return both ? 0 : toMe ? -300 * n : foe.hand.Count == 0 ? 0 : 480 * Math.Min(n, foe.hand.Count); case Op.DiscardHand: return ((toMe ? 0 : foe.hand.Count) - (toMe || both ? mine.hand.Count - 1 : 0)) * 350;
                case Op.Summon: case Op.FusionSummon: case Op.RitualSummon: case Op.Token: case Op.PlaceSpell: return s.who == Who.Opp ? -500 : 1100; case Op.ExtraNormal: return 400;
                case Op.NegateActivation: case Op.NegateNext: return last == null ? 700 : last.player == me ? -3000 : 500 + Worth(last.card, me) * 3 / 4; case Op.NegateAttack: case Op.EndBattle: return duel.attacker == null ? 150 : duel.attacker.ctrl == me ? -2000 : 650; case Op.SkipBattle: case Op.ColdWave: case Op.NoDamageThisTurn: case Op.ShieldAll: return 320;
                case Op.LookHand: case Op.Reveal: case Op.Coin: case Op.Die: case Op.Shuffle: case Op.AtEnd: case Op.Later: case Op.Search: return 40; case Op.ChooseOne: return s.branches == null || s.branches.Count == 0 ? 200 : s.branches.Max(b => b.Sum(k => Gain(k, e, x, me, deep + 1)));
            }
            if (s.op == Op.Code) return Special(s.text, x, me, mine, foe);
            // what it works on
            List<CardInst> l; int take = 1; bool every = s.sel.kind == SelKind.Every;
            switch (s.sel.kind)
            {
                case SelKind.Every: l = Seen(s.sel.f, x); break; case SelKind.Choose: l = Seen(s.sel.f, x); take = Math.Max(1, Math.Min(5, s.sel.f.max)); break;
                case SelKind.Targets: if (e.targets.Count == 0) return 200; l = e.targets.SelectMany(f => Seen(f, x)).Distinct().ToList(); take = Math.Max(1, Math.Min(5, e.targets.Sum(f => f.max))); break;
                case SelKind.Self: case SelKind.Link: return s.op == Op.Destroy || s.op == Op.ToGrave || s.op == Op.Banish ? -200 : s.op == Op.ToHand ? 500 : 250;
                case SelKind.Attacker: l = duel.attacker != null ? new List<CardInst> { duel.attacker } : new List<CardInst>(); break; default: return Harms(s.op, null) ? 500 : 250;
            }
            if (l.Count == 0) return -1200;
            if (Harms(s, x, l[0]))
            {
                int part = s.op == Op.Destroy || s.op == Op.Banish || s.op == Op.ToDeck || s.op == Op.ToDeckTop || s.op == Op.ToDeckBottom || s.op == Op.ToGrave ? 100 : s.op == Op.Control ? 130 : s.op == Op.ToHand ? 75 : 45; if (l[0].loc == Loc.Grave) part = 15;
                var v = l.Select(c => Taken(c, me)).OrderByDescending(k => k).ToList(); if (part == 45) { int top = Reach(1 - me); if (l.All(c => c.ctrl == me)) return -400; if (top <= Reach(me) && duel.attacker == null) return 60; }
                return (every ? v.Sum() : v.Take(take).Where((k, i) => k > 0 || i == 0).Sum()) * part / 100;
            }
            if (s.op == Op.ToHand || s.op == Op.Equip && l[0].loc != Loc.Mon) return 750; if (s.op == Op.ToDeck || s.op == Op.ToGrave || s.op == Op.Banish) return 150;
            return l.Any(c => c.OnField && c.ctrl == me && c.faceUp) ? 420 + Math.Min(800, Math.Max(0, n) / 3) : l[0].OnField ? -500 : 250;
        }
        /// <summary>The cards written by hand. What is not named here is worth playing in general.</summary>
        int Special(string k, Ctx x, int me, Side mine, Side foe)
        {
            int Sum(IEnumerable<CardInst> l) => l.Sum(c => Worth(c, me)); int gone(Side s) => s.banish.Count(c => c.def.IsMonster);
            switch (k)
            {
                case "delinquent duo": return 480 * Math.Min(2, foe.hand.Count); case "dimension fusion": return Math.Min(5 - mine.Mons.Count(), gone(mine)) * 1300 - Math.Min(5 - foe.Mons.Count(), gone(foe)) * 1300;
                case "creature swap": return mine.Mons.Any() && foe.Mons.Any() ? foe.Mons.Min(c => Worth(c, me)) - mine.Mons.Min(c => Worth(c, me)) : -900; case "soul exchange": return foe.Mons.Any() && mine.hand.Any(c => c.def.IsMonster && c.def.level > 4) ? 1200 : -900;
                case "cyber jar": return Sum(foe.Mons) - Sum(mine.Mons.Where(c => c != x.self)); case "ceasefire": return foe.Mons.Concat(mine.Mons).Count(c => c.def.Is(Sub.Effect)) * 500 / (foe.lp <= 2000 ? 1 : 2) - 200;
                case "book of life": return mine.grave.Any(c => c.race == "Zombie") ? 1300 : -900; case "metamorphosis": return 1500; case "reload": return mine.hand.Count > 3 && !mine.hand.Any(c => c.def.IsMonster && c.def.level <= 4) ? 300 : -300;
                case "board eraser": case "barrel door": return 900; case "magical hats": return duel.attacker != null && duel.attacker.ctrl != me ? 500 : -300; case "mirage draw": case "magical merchant": return 700; case "mind crush": return foe.hand.Count > 0 ? 330 : -500;
                default: return 600;
            }
        }
        List<CardInst> Seen(Filter f, Ctx x) { try { return duel.Find(f, x).Where(c => c != x.self).ToList(); } catch (Exception) { return new List<CardInst>(); } }

        // ------------------------------------------------------------------ the own turn
        int Idle(Choice o, CardInst c, int me)
        {
            int foe = Top(1 - me), danger = Reach(1 - me); var mine = duel.P[me]; bool second = duel.phase == Phase.Main2; switch (o.act)
            {
                case Act.SpecialSummon: return tried.Contains((o.uid, o.n)) ? -1 : 5000 + Math.Max(0, c.def.atk);
                case Act.Activate:
                    {
                        if (tried.Contains((o.uid, o.n)) && c.OnField) return -1; int g = Gain(c, o.n, me); bool waits = !c.def.IsMonster && (c.def.IsTrap || c.def.Is(Sub.Quick)); if (g < (waits ? 900 : 180)) return -1;
                        if (Fuel(c, o.n, me)) return 9000 + Math.Min(900, g / 2); if (!waits && Clears(c, o.n, me)) return 7000 + Math.Min(1900, g);
                        return c.def.Is(Sub.Equip) ? 2050 : 2900 + Math.Min(1900, g);
                    }
                case Act.Summon:
                    {
                        if (c.OnField) return 1500; int a = Math.Max(0, c.def.atk), need = c.def.level <= 4 || c.script.freeTribute ? 0 : c.def.level <= 6 ? 1 : 2; if (c.def.Is(Sub.Flip)) return 300;
                        if (need > 0) { var pay = mine.Mons.OrderBy(m => Worth(m, me)).Take(need).ToList(); int lost = pay.Sum(m => m.def.Is(Sub.Token) ? 100 : m.atk); return a > lost && a >= foe || a > lost + 700 ? 2300 + a / 4 : -1; }
                        bool comes = c.script.effects.Any(e => e.kind == EKind.Trigger && e.trig != null && e.trig.self && e.trig.on.Any(t => t == Evt.NormalSummon || t == Evt.Summoned)); return a >= Math.Min(danger == 0 ? 0 : danger, 9999) || comes ? 2000 + a / 3 : mine.Mons.Any(m => m.faceUp && m.atk > danger) && a >= 1400 ? 1500 : 200;
                    }
                case Act.SetMonster:
                    {
                        if (c.def.level > 4 && !c.script.freeTribute) return -1; bool flips = c.def.Is(Sub.Flip); return flips ? 2250 : danger > c.def.atk ? 900 + Math.Max(0, c.def.def) / 10 : mine.Mons.Any() ? -1 : 250;
                    }
                case Act.SetSpell: return c.def.IsTrap || c.def.Is(Sub.Quick) ? mine.Sps.Count(k => !k.faceUp) >= 4 ? -1 : 1200 : -1;
                case Act.Flip: return c.def.Is(Sub.Flip) ? 2700 : c.def.atk >= foe && c.def.atk >= 1000 ? 1800 : -1;
                case Act.ToAtk: return c.atk > foe && c.atk > 0 && !second ? 1700 : -1; case Act.ToDef: return c.atk < danger && (second || !Prey(c, out _)) && (c.dfs >= c.atk || c.atk < danger) ? 1600 : -1;
                case Act.ToBattle: return mine.Mons.Any(m => m.faceUp && !m.defPos && Prey(m, out _)) ? 350 : 150; case Act.EndTurn: return 200; default: return -1;
            }
        }
        /// <summary>New cards for nothing: drawing or searching without a cost comes before everything else, whatever is drawn may change the rest of the turn.</summary>
        bool Fuel(CardInst c, int index, int me)
        {
            var e = c.script.effects.FirstOrDefault(k => k.index == index); if (e == null || e.cost.Count > 0 || e.modes != null && e.modes.Count > 0 || e.steps.Count == 0 || c.def.IsTrap || c.def.Is(Sub.Quick)) return false; var x = new Ctx { self = c, player = me }; int more = 0;
            foreach (var s in e.steps)
            {
                bool toMe = s.who == Who.Me || s.who == Who.Turn && duel.active == me; if (s.who == Who.Both || s.both) return false; int n = Math.Max(1, Num(s.n, x));
                switch (s.op)
                {
                    case Op.Draw: if (!toMe || duel.P[me].deck.Count < n + 3) return false; more += n; break; case Op.Discard: if (toMe) more -= n; break; case Op.Heal: case Op.Shuffle: case Op.Reveal: case Op.Search: break;
                    case Op.ToHand: { var l = s.sel.kind == SelKind.Choose ? Seen(s.sel.f, x) : null; if (l == null || l.Count == 0 || l.Any(k => k.loc != Loc.Deck || k.owner != me)) return false; more++; break; }
                    default: return false;
                }
            }
            return more > 0;
        }
        /// <summary>Takes cards of the other one off the field and none of the own: that clears the way for what is summoned afterwards.</summary>
        bool Clears(CardInst c, int index, int me)
        {
            var e = c.script.effects.FirstOrDefault(k => k.index == index); if (e == null || e.modes != null && e.modes.Count > 0) return false; var x = new Ctx { self = c, player = me };
            return e.steps.Any(s => (s.op == Op.Destroy || s.op == Op.Banish || s.op == Op.ToHand || s.op == Op.Control || s.op == Op.ToDeck) && (s.sel.kind == SelKind.Every ? Seen(s.sel.f, x) : s.sel.kind == SelKind.Targets ? e.targets.SelectMany(f => Seen(f, x)).ToList() : s.sel.kind == SelKind.Choose ? Seen(s.sel.f, x) : new List<CardInst>()).Any(k => k.OnField && k.ctrl != me));
        }
        /// <summary>Is there something this monster should attack? null = the player directly.</summary>
        bool Prey(CardInst a, out CardInst t)
        {
            t = null; int me = a.ctrl; var foe = duel.P[1 - me].Mons.ToList(); if (foe.Count == 0 || a.Has(SOp.Direct)) return a.atk > 0; bool wins = false; int best = 0;
            foreach (var m in foe)
            {
                int v; if (!m.faceUp) v = a.atk >= 1500 ? 700 : a.atk >= 1000 && a.def.Is(Sub.Token) ? 200 : 0; else { int wall = m.defPos ? m.dfs : m.atk; v = a.atk > wall ? 300 + Worth(m, me) : !m.defPos && a.atk == wall && a.atk > 0 && Worth(m, me) > Worth(a, me) ? 150 : 0; if (v > 0 && m.Has(SOp.NoBattleDestroy) && m.defPos) v = a.Has(SOp.Pierce) ? 100 : 0; if (!m.defPos && a.atk > m.atk && a.atk - m.atk >= duel.P[1 - me].lp) v = 99999; }
                if (v > best) { best = v; t = m; wins = true; }
            }
            return wins;
        }

        // ------------------------------------------------------------------ what is worth a second thought
        /// <summary>The possibilities that Mind should try, the first sight before all others. One alone: nothing to think about.</summary>
        public List<int[]> Ways(Question q, int[] first)
        {
            var l = new List<int[]> { first }; int me = q.player, n = q.options.Count; CardInst C(Choice o) => o.uid >= 0 ? duel.cards[o.uid] : null; if (n < 2 || random) return l;
            void Add(IEnumerable<int> some, int most) { var had = new HashSet<string>(l.Where(a => a.Length == 1).Select(a => Same(q.options[a[0]]))); foreach (int i in some) { if (l.Count >= most) return; if (had.Add(Same(q.options[i]))) l.Add(new[] { i }); } }
            string Same(Choice o) { var c = C(o); return o.act + "|" + o.n + "|" + o.text + "|" + (c == null ? "" : !duel.Known(c, me) ? "?" + c.uid : c.OnField ? "f" + c.uid : c.code + "|" + c.loc + "|" + c.owner); }
            var all = Enumerable.Range(0, n);
            switch (q.kind)
            {
                case Ask.Idle: if (acts >= 30) return l; Add(all.Where(i => q.options[i].act == Act.ToBattle || q.options[i].act == Act.EndTurn), 3); Add(all.Where(i => !(tried.Contains((q.options[i].uid, q.options[i].n)) && (q.options[i].act == Act.SpecialSummon || q.options[i].act == Act.Activate && C(q.options[i]).OnField))).OrderByDescending(i => Idle(q.options[i], C(q.options[i]), me)), 11); break;
                case Ask.Battle: Add(all.Where(i => q.options[i].act == Act.ToMain2 || q.options[i].act == Act.Activate || q.options[i].act == Act.Attack && Prey(C(q.options[i]), out _)), 8); break;
                case Ask.Chain: Add(all.Where(i => q.options[i].uid < 0 || !started.TryGetValue(q.options[i].uid, out int k) || k < 5), 7); break;
                case Ask.YesNo: Add(all, 2); break;
                case Ask.Cards:
                    if (q.arg == "done" || q.key == "decktop" || q.key == "counter" || q.key == "handlimit") break; if (first.Length <= 1 && q.max <= 1) { Add(all.OrderByDescending(i => C(q.options[i]) is CardInst c ? Math.Abs(Worth(c, me)) : 0), q.key == "material" || q.key == "tribute" || q.key == "doTribute" ? 4 : 8); break; }
                    // several at once: the first choice, and that with one card changed
                    foreach (int i in all.Where(i => !first.Contains(i)).Take(5)) if (first.Length > 0) { var b = first.ToArray(); b[b.Length - 1] = i; l.Add(b); } if (q.min < first.Length) l.Add(first.Take(q.min).ToArray()); break;
                case Ask.Option: if (q.key != "coin" && q.key != "zone" && q.key != "race" && q.key != "attribute" && q.key != "first") Add(all, 6); break;
            }
            return l;
        }

        // ------------------------------------------------------------------ choosing cards
        int[] Cards(Question q, int me, Func<Choice, CardInst> C)
        {
            int n = q.options.Count; var src = q.source >= 0 ? duel.cards[q.source] : null;
            if (q.key == "attack") { Prey(src, out var t); int i = q.options.FindIndex(o => t == null ? o.act == Act.Direct : o.uid == t.uid); return new[] { Math.Max(0, i) }; }
            if (q.arg == "done" && (q.key == "material" || q.key == "tribute" || q.key == "doTribute" || q.key == "doDiscard")) return new int[0];      // enough is paid
            bool give = q.key == "tribute" || q.key == "handlimit" || q.key == "material" || q.key == "doDiscard" || q.key == "doTribute" || q.key == "doToGrave" && q.options.All(o => C(o) is CardInst c && c.loc == Loc.Hand), harm = false;
            if (!give)
            {
                if (q.key == "target" && src != null) { var x = new Ctx { self = src, player = me }; var now = duel.Aiming; var first = (now != null ? new List<Effect> { now } : src.script.effects).Where(e => e.targets.Count > 0).SelectMany(e => e.steps).FirstOrDefault(s => s.sel.kind == SelKind.Targets || s.sel.kind == SelKind.None); harm = first != null ? Harms(first, x, C(q.options[0])) : src.def.Is(Sub.Equip) && Equip(src, x, me) is int _ && src.script.statics.Any(s => s.op == SOp.CannotAttack || s.op == SOp.Atk && Num(s.atk ?? 0, x) < 0); }
                else if (q.key.StartsWith("do") && Enum.TryParse(q.key.Substring(2), out Op op)) harm = Harms(op, C(q.options[0]));
                else if (q.key == "equip" && src != null) harm = src.script.statics.Any(s => s.op == SOp.CannotAttack) || src.script.effects.Any(e => e.steps.Any(s => s.op == Op.Control));
            }
            int Value(Choice o) { var c = C(o); if (c == null) return 0; int side = c.OnField ? c.ctrl : c.owner; if (give) return -Worth(c, me) + (side != me ? 5000 : 0); if (harm) return Taken(c, me); int w = Worth(c, me); return c.OnField && side != me ? -w : w; }
            var l = Enumerable.Range(0, n).OrderByDescending(i => Value(q.options[i])).ToList(); int k = give ? q.min : q.max >= 99 ? q.min : q.max; if (harm && k > q.min) k = Math.Max(q.min, l.Take(k).Count(i => Value(q.options[i]) > 0)); if (harm && q.min == 0 && k == 0) return new int[0];
            return l.Take(Math.Min(n, Math.Max(k, q.min))).ToArray();
        }
    }
}
