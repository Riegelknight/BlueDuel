using System;
using System.Collections.Generic;
using System.Linq;

namespace Duell.Rules
{
    /// <summary>A simple opponent for practice. random = true plays anything legal (used to test the engine).</summary>
    public class OldBot
    {
        readonly Random rng; readonly bool random; public Duel duel; int acts, lastTurn;
        public OldBot(int seed, bool random) { rng = new Random(seed); this.random = random; }
        public int[] Decide(Question q)
        {
            int n = q.options.Count; if (n == 0) return new int[0];
            if (duel.turn != lastTurn) { lastTurn = duel.turn; acts = 0; }
            if (random)
            {
                if (q.kind == Ask.Idle && ++acts > 25) return new[] { n - 1 };
                if (q.key == "manual" && rng.Next(3) > 0) return new[] { 0 };
                if (q.cancel && rng.Next(12) == 0) return new int[0]; int k = rng.Next(q.min, q.max + 1);
                return Enumerable.Range(0, n).OrderBy(_ => rng.Next()).Take(Math.Max(q.kind == Ask.Idle ? 1 : k, 1)).ToArray();
            }
            int me = q.player; CardInst C(Choice o) => o.uid >= 0 ? duel.cards[o.uid] : null;
            int Best(Func<Choice, int> v) { int b = 0, bv = int.MinValue; for (int i = 0; i < n; i++) { int x = v(q.options[i]); if (x > bv) { bv = x; b = i; } } return b; }
            int foeTop = duel.P[1 - me].Mons.Select(m => m.faceUp ? m.defPos ? m.dfs : m.atk : 1500).DefaultIfEmpty(0).Max();
            switch (q.kind)
            {
                case Ask.Idle:
                    if (++acts > 20) return new[] { n - 1 };
                    int s = Best(o =>
                    {
                        var c = C(o); switch (o.act)
                        {
                            case Act.SpecialSummon: return 5000 + c.def.atk;
                            case Act.Activate: return c.def.IsMonster ? 3500 : c.def.Is(Sub.Equip) && !duel.P[me].Mons.Any(m => m.faceUp) ? -1 : 3000 + rng.Next(200);
                            case Act.Summon: return c.def.atk >= Math.Min(foeTop, 1400) ? 2000 + c.def.atk / 2 : 400;
                            case Act.SetMonster: return c.def.level <= 4 ? 900 + c.def.def / 10 : 300;
                            case Act.SetSpell: return c.def.IsTrap || c.def.Is(Sub.Quick) ? 1500 : -1;
                            case Act.Flip: return c.def.atk >= foeTop ? 1800 : 100;
                            case Act.ToAtk: return c.atk > foeTop ? 1700 : -1; case Act.ToDef: return c.atk < foeTop && c.dfs > c.atk ? 1600 : -1;
                            case Act.ToBattle: return 350; case Act.EndTurn: return 200; default: return -1;
                        }
                    }); return new[] { s };
                case Ask.Battle:
                    return new[] { Best(o => { var c = C(o); if (o.act == Act.Attack) return Good(c, out _) ? 100 + c.atk : -1; return o.act == Act.ToMain2 ? 0 : -2; }) };
                case Ask.Chain: return new[] { q.key == "trigger" ? 0 : rng.Next(4) == 0 ? n - 1 : 0 };
                case Ask.YesNo: return new[] { q.key == "defense" ? (q.source >= 0 && duel.cards[q.source].def.atk < foeTop ? 0 : 1) : 0 };
                case Ask.Cards:
                    if (q.key == "attack") { var a = duel.cards[q.source]; Good(a, out var t); int i = q.options.FindIndex(o => t == null ? o.act == Act.Direct : o.uid == t.uid); return new[] { Math.Max(0, i) }; }
                    bool give = q.key == "tribute" || q.key == "handlimit" || q.key == "material" || q.key == "doDiscard" || q.key == "doTribute";
                    return Enumerable.Range(0, n).OrderByDescending(i => { var c = C(q.options[i]); if (c == null) return 0; int v = Math.Max(0, c.def.atk) + 500; int side = c.OnField ? c.ctrl : c.owner; return give ? -v : side == me ? v / 10 : v; }).Take(give ? q.min : q.max == 99 ? q.min : q.max).ToArray();
                default: return new[] { 0 };
            }
        }
        bool Good(CardInst a, out CardInst t)
        {
            t = null; var foe = duel.P[1 - a.ctrl].Mons.ToList(); if (foe.Count == 0 || a.Has(SOp.Direct)) return true;
            t = foe.Where(m => m.faceUp ? a.atk > (m.defPos ? m.dfs : m.atk) : a.atk >= 1500).OrderByDescending(m => m.atk).FirstOrDefault(); return t != null;
        }
    }
}
