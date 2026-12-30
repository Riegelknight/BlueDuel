using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace Duell.Rules
{
    /// <summary>
    /// The virtual opponent that thinks ahead. Bot says what looks good at first sight; here the best of it is tried: the duel is played again in a second core up to now, the hidden cards are guessed,
    /// one possibility is chosen, and both sides go on as Bot would for about two turns. What leads to the best table on average, over several guesses, is played.
    /// </summary>
    public class Mind
    {
        readonly Bot bot; readonly Duel duel; readonly Random rng;
        /// <summary>Time for one decision of the own turn in milliseconds (answers to the other player get less, so that the game does not falter), how many threads try at once, and how often everything is tried at most.</summary>
        public int time = 1500, workers = 1, most = 90, few = 3, turns = 2; public float sure = .02f; const double Doubt = 1;
        public int asked, thought, changed, tries, strayed; public long spent, longest;
        public Mind(Duel d, int seed) { duel = d; bot = new Bot(seed, false) { duel = d }; rng = new Random(seed); }

        public int[] Decide(Question q)
        {
            asked++; var a = bot.Choose(q); if (Duel.Cheap && !bot.Plain(q, a)) { var l = bot.Ways(q, a); if (l.Count > 1) a = Think(q, l, q.kind == Ask.Idle ? time : q.kind == Ask.Battle ? time * 3 / 4 : time / 2); }
            bot.Remember(q, a); return a;
        }

        class Way { public readonly Dictionary<int, double> by = new Dictionary<int, double>(); public int[] a; public double sum, sq; public int n; public double Mean => n == 0 ? -1 : sum / n; }
        int[] Think(Question q, List<int[]> ways, int time)
        {
            var w = Stopwatch.StartNew(); thought++; var l = ways.Select(a => new Way { a = a }).ToList(); int seed = rng.Next(1 << 28), round = 0, total = 0; bool lost = false;
            var left = l.ToList(); int reps = few;
            while (left.Count > 1 && !lost && total < most && w.ElapsedMilliseconds < time)
            {
                // everybody gets the same guesses, otherwise luck decides
                var jobs = new List<(Way way, int guess)>(); for (int r = 0; r < reps; r++) foreach (var x in left) jobs.Add((x, round + r)); int next = -1;
                void Work() { while (!lost && !duel.stop) { int i = Interlocked.Increment(ref next); if (i >= jobs.Count || w.ElapsedMilliseconds > time * 6 / 5) return; var v = Try(q, jobs[i].way.a, seed + jobs[i].guess * 7919); if (v == null) { lost = true; return; } var y = jobs[i].way; lock (y) { y.by[jobs[i].guess] = v.Value; y.sum += v.Value; y.sq += v.Value * v.Value; y.n++; } } }
                var help = new List<Thread>(); for (int i = 1; i < Math.Min(workers, jobs.Count); i++) { var t = new Thread(Work, 8 << 20) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.Start(); help.Add(t); }
                Work(); foreach (var t in help) t.Join(); if (duel.stop) throw new DuelStopped(); total += jobs.Count; round += reps; reps = Math.Min(reps * 2, 12);
                // the better half goes on; the first sight stays in it until the end
                var keep = left.OrderByDescending(x => x.Mean).Take(Math.Max(2, (left.Count + 1) / 2)).ToList(); if (left.Contains(l[0]) && !keep.Contains(l[0])) keep.Add(l[0]); if (keep.Count == left.Count && total >= most / 2) break; left = keep;
            }
            tries += total; spent += w.ElapsedMilliseconds; longest = Math.Max(longest, w.ElapsedMilliseconds); if (lost) { strayed++; return ways[0]; }
            // the highest of many shaky numbers is often only luck: what is played instead of the first sight has to be better in the same guesses, and by more than chance explains
            double Lead(Way x) { var d = x.by.Where(k => l[0].by.ContainsKey(k.Key)).Select(k => k.Value - l[0].by[k.Key]).ToList(); if (d.Count < 2) return -1; double m = d.Average(); return m - Doubt * Math.Sqrt(d.Sum(k => (k - m) * (k - m)) / (d.Count - 1) / d.Count); }
            var best = left.OrderByDescending(x => x == l[0] ? 0 : Lead(x)).First(); if (best != l[0] && Lead(best) > sure) { changed++; return best.a; } return ways[0];
        }

        /// <summary>One possibility with one guess: how good is the table for this player afterwards (0 to 1)? null = that went wrong; then the first sight has to do. Nothing may get out of here: it runs in threads of its own.</summary>
        double? Try(Question q, int[] a, int seed)
        {
            var t = new Dream { me = q.player, first = a, left = turns, limit = Math.Min(400, Math.Max(100, time / 4)) }; var r = new Random(seed); var d = new Duel(duel, t, x => { var g = new Guess(x, q.player, r); x.Forget(q.player, r, g.What, q.options.Any(o => o.uid >= 0 && x.cards[o.uid].loc == Loc.Deck && x.cards[o.uid].owner == q.player)); }); t.duel = d;
            t.bots = new[] { new Bot(bot, d), new Bot(bot, d) }; t.bots[1 - q.player] = new Bot(seed, false) { duel = d }; try { d.Run(); } catch (Exception e) { Duel.Log("Gedanke: " + e.GetType().Name + " " + e.Message); return null; } if (d.Strayed || !t.awake) return null; return t.value ?? (d.winner < 0 ? Score.Of(d, q.player) : d.winner > 1 ? .5 : d.winner == q.player ? 1 : 0);
        }
        class Dream : ITable
        {
            public Duel duel; public Bot[] bots; public int me, left; public int[] first; public bool awake; public double? value; public int limit; int asks; readonly Stopwatch since = new Stopwatch();
            public int[] Decide(Question q)
            {
                if (!awake) { awake = true; since.Start(); bots[me].Remember(q, first); return first; } if (++asks > 300 || since.ElapsedMilliseconds > limit) End();      // some searches of the core take seconds: then this has to be enough
                return bots[q.player].Decide(q);
            }
            public void Show(Note n) { if (awake && n.kind == NoteKind.Turn && --left <= 0) End(); }
            void End() { value = Score.Of(duel, me); throw new DuelStopped(); }
        }
    }

    /// <summary>How likely a player is to win from this table. The weights come from many thousand duels of the virtual opponent against itself ("RegelTest lernen").</summary>
    public static class Score
    {
        public static readonly string[] Names = { "turn", "lp", "lplog", "hand", "mons", "atk", "top", "hidden", "set", "lasting", "effects", "reach", "extra" };
        public static readonly double[] Edison = { .540, .119, .446, .209, .212, .033, .227, .431, .260, -.128, .210, .746, .670 }, Goat = { .441, .179, .590, .223, .043, -.215, .333, .459, .278, .489, .356, .519, 3.340 };
        /// <summary>Every number is the difference between both sides.</summary>
        public static double[] Look(Duel d, int me)
        {
            double[] S(int p)
            {
                var s = d.P[p]; var o = d.P[1 - p]; var up = s.Mons.Where(m => m.faceUp).ToList(); double hit = up.Where(m => !m.Has(SOp.CannotAttack)).Sum(m => m.atk), wall = o.Mons.Sum(m => m.faceUp ? m.defPos ? m.dfs : m.atk : 1400);
                return new[] { d.active == p ? 1 : 0, s.lp / 1000.0, Math.Log((s.lp + 400) / 1000.0), Math.Min(8, s.hand.Count), s.Mons.Count(), up.Sum(m => Math.Max(m.atk, m.defPos ? m.dfs * .6 : 0)) / 1000, up.Select(m => m.atk).DefaultIfEmpty(0).Max() / 1000.0, s.Mons.Count(m => !m.faceUp), s.Sps.Count(m => !m.faceUp), s.Sps.Count(m => m.faceUp), up.Count(m => m.def.Is(Sub.Effect) && !m.negated), Math.Min(1.5, Math.Max(0, hit - wall) / Math.Max(100, o.lp)), Math.Min(1, s.deck.Count / 10.0) };
            }
            var a = S(me); var b = S(1 - me); for (int i = 0; i < a.Length; i++) a[i] -= b[i]; return a;
        }
        public static double Of(Duel d, int me) { var f = Look(d, me); var w = d.Old ? Goat : Edison; double x = 0; for (int i = 0; i < f.Length; i++) x += f[i] * w[i]; return 1 / (1 + Math.Exp(-x)); }
    }
}
