using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Duell.Rules;

static class Program
{
    class CardFile { public List<CardDef> cards; }
    static int Main(string[] a) { try { return Main_(a); } finally { Kern.Report(); } }
    static int Main_(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        string root = a.Length > 0 ? a[0] : "."; string mode = a.Length > 1 ? a[1] : "read"; Kern.Ready(root); if (mode == "probe") { Kern.Probe(); return 0; } if (mode == "kern") return Kern.Serve();
        var file = JsonSerializer.Deserialize<CardFile>(File.ReadAllText(Path.Combine(root, "Resources/Karten.json")), new JsonSerializerOptions { IncludeFields = true });
        var pool = new CardPool(file.cards);
        string own = Path.Combine(root, "Resources/Lesarten.txt"); if (File.Exists(own)) pool.AddReadings(File.ReadAllText(own));
        // "goat" as last word: only the cards of the Goat Format, with its older texts
        bool goat = a.Length > 0 && a[a.Length - 1] == "goat"; HashSet<int> legal = null;
        if (goat) { a = a.Take(a.Length - 1).ToArray(); legal = new HashSet<int>(File.ReadAllLines(Path.Combine(root, "Resources/Karten-Goat.txt")).Where(l => int.TryParse(l, out _)).Select(int.Parse)); pool = new CardPool(file.cards); pool.AddReadings(File.ReadAllText(own)); var g2 = Path.Combine(root, "Resources/Lesarten-Goat.txt"); if (File.Exists(g2)) pool.AddReadings(File.ReadAllText(g2)); Legal = legal; }
        Forbidden = new HashSet<string>(File.ReadAllLines(Path.Combine(root, "Resources/Limits-" + (goat ? "Goat" : "Edison") + ".txt")).Where(l => l.StartsWith("0 ")).Select(l => l.Substring(2).Trim()));
        if (mode == "offen") { foreach (var d in pool.byId.Values.Where(d => (legal == null || legal.Contains(d.id)) && !d.Is(Sub.Token)).OrderBy(d => d.name, StringComparer.Ordinal)) { var s = pool.ScriptOf(d); if (s.Auto < 2) Console.WriteLine(s.Auto + " | " + d.name + " | " + string.Join(" // ", s.rest)); } return 0; }
        if (mode == "read") Read(pool, a.Length > 2 ? int.Parse(a[2]) : 100);
        else if (mode == "show") foreach (var n in a.Skip(2)) Show(pool, pool.Named(n));
        else if (mode == "list") { int full = 0, all = 0; foreach (var l in File.ReadAllLines(a[2])) { if (l.Trim() == "") continue; var d = pool.Named(l.Trim()); all++; if (d == null) { Console.WriteLine("nicht im Bestand: " + l); continue; } var s = pool.ScriptOf(d); if (s.Auto == 2) { full++; continue; } Console.WriteLine($"[{s.Auto}] {d.name}: " + string.Join(" // ", s.rest)); } Console.WriteLine($"{full} von {all} voll"); }
        else if (mode == "dump")
        {
            // every script as one line: compare before and after a change of the reader
            var opt = new JsonSerializerOptions { IncludeFields = true, ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault };
            using (var w = new StreamWriter(a[2])) foreach (var d in pool.byId.Values.OrderBy(x => x.name, StringComparer.Ordinal)) { var s = pool.ScriptOf(d); s.card = null; foreach (var e in s.effects) { e.text = ""; if (e.modes != null) foreach (var m in e.modes) m.text = ""; } w.WriteLine(d.name + " | " + JsonSerializer.Serialize(s, opt)); }
        }
        else if (mode == "ziele")
        {
            // how many targets the text names, and how many the script takes when the card is activated
            foreach (var d in pool.byId.Values.Where(d => (legal == null || legal.Contains(d.id)) && !d.Is(Sub.Token) && d.frame != "normal").OrderBy(d => d.name, StringComparer.Ordinal))
            {
                var s = pool.ScriptOf(d); string t = (s.raw != "" ? s.raw : d.desc) ?? ""; int say = System.Text.RegularExpressions.Regex.Matches(System.Text.RegularExpressions.Regex.Replace(t, "\"[^\"]*\"", "N"), @"(?i)\b(?:target|targets|select)\b (?=(?:up to |exactly |any |the same |both |all |an? |\d|another|\w+ of |that|this|face|set))").Count;
                int has = s.effects.Sum(e => e.modes != null ? e.modes.Sum(m => m.targets.Count) : e.targets.Count), late = s.effects.Sum(e => Late(e.steps)); if (say != has || late > 0) Console.WriteLine($"{s.Auto} | {d.name} | Text {say} Aktivierung {has} spaeter {late} | {t.Replace("\n", " / ")}");
            }
            static int Late(List<Step> l) => l.Sum(k => (k.op == Op.Search && k.text == "target" ? 1 : 0) + (k.branches?.Sum(Late) ?? 0) + (k.later != null ? Late(k.later) : 0));
        }
        else if (mode == "spaet")
        {
            // effects that pick a card on the field or in a graveyard only while they resolve
            foreach (var d in pool.byId.Values.Where(d => (legal == null || legal.Contains(d.id)) && !d.Is(Sub.Token) && d.frame != "normal").OrderBy(d => d.name, StringComparer.Ordinal))
                foreach (var e in pool.ScriptOf(d).effects) foreach (var k in e.steps.Where(k => k.sel?.kind == SelKind.Choose && k.sel.f != null && (k.sel.f.loc & (Loc.Deck | Loc.Hand | Loc.Extra)) == 0)) Console.WriteLine($"{(d.desc.Contains(";") || d.desc.Contains(": ") ? "neu" : "alt")} | {d.name} | {k.op} {k.sel.f.min}-{k.sel.f.max} {k.sel.f.loc} {k.sel.f.who}{(k.optional ? " kann" : "")} Schritt {e.steps.IndexOf(k)} {e.kind} | {d.desc.Replace("\n", " / ")}");
        }
        else if (mode == "faelle") return goat ? Faelle.RunGoat(pool) : Faelle.Run(pool);
        else if (mode == "fuzz") { if (a.Length > 5) Staples = new HashSet<string>(File.ReadAllLines(a[5]).Select(l => l.Trim())); return Fuzz(pool, int.Parse(a[2]), a.Length > 3 && a[3] == "bot", a.Length > 4 ? int.Parse(a[4]) : 0); }
        else if (mode == "liga") return Liga(pool, root, int.Parse(a[2]), a.Length > 3 && a[3] == "zeigen");
        else if (mode == "denkfuzz") return DenkFuzz(pool, int.Parse(a[2]), a.Length > 3 ? int.Parse(a[3]) : 0);
        else if (mode == "ki") return Ki(pool, root);
        else if (mode == "denken") return Denken(pool, root, a.Skip(2).ToArray());
        else if (mode == "lernen") return Lernen(pool, root, int.Parse(a[2]), a[3], a.Length > 4 ? int.Parse(a[4]) : 0);
        return 0;
    }
    static List<(string n, List<int> m, List<int> x)> Decks(CardPool pool, string root)
    {
        var decks = new List<(string n, List<int> m, List<int> x)>(); string end = Legal != null ? "-Goat.txt" : ".txt";
        foreach (var raw in File.ReadAllLines(Path.Combine(root, "Resources/Beispieldecks" + end)).Concat(File.ReadAllLines(Path.Combine(root, "Tests~/RegelTest/Testdecks" + end)))) { var l = raw.Trim(); if (l == "" || l[0] == '#') continue; if (l[0] == '[') { decks.Add((l, new List<int>(), new List<int>())); continue; } var d = pool.Named(l.Substring(2)); for (int i = 0; i < l[0] - '0'; i++) (d.InExtra ? decks[^1].x : decks[^1].m).Add(d.id); }
        return decks;
    }
    /// <summary>The opponent that thinks ahead against the one that only looks: denken games [start] [most] [turns] [time] [workers]. Every pair of decks and seeds is played twice with the seats changed.</summary>
    static int Denken(CardPool pool, string root, string[] a)
    {
        int V(int i, int d) => a.Length > i ? int.Parse(a[i]) : d; int games = V(0, 10), start = V(1, 0), won = 0, bad = 0; var decks = Decks(pool, root); var sw = System.Diagnostics.Stopwatch.StartNew(); long asked = 0, thought = 0, changed = 0, tries = 0, strayed = 0, spent = 0, longest = 0, turns = 0;
        for (int g = start; g < start + games; g++)
        {
            int k = g / 2, seat = g % 2; var A = decks[k % decks.Count]; var B = decks[(k / decks.Count + k) % decks.Count]; var s = new DuelSetup { seed = 9000 + k, first = k / 3 % 2, goat = Legal != null }; s.main[0] = A.m; s.extra[0] = A.x; s.main[1] = B.m; s.extra[1] = B.x;
            var t = new T(); var d = new Duel(pool, t, s); t.d = d; var mind = new Mind(d, g) { most = V(2, 90), turns = V(3, 2), time = V(4, 60000), workers = V(5, 1) }; var plain = new Bot(g + 7, false) { duel = d }; t.pick = q => q.player == seat ? mind.Decide(q) : plain.Decide(q);
            try { d.Run(120); } catch (Exception e) { bad++; Console.WriteLine("Spiel " + g + ": " + e); continue; } if (d.winner == seat) won++; asked += mind.asked; thought += mind.thought; changed += mind.changed; tries += mind.tries; strayed += mind.strayed; spent += mind.spent; longest = Math.Max(longest, mind.longest); turns += d.turn;
        }
        Console.WriteLine($"Speicher je Versuch {GC.GetAllocatedBytesForCurrentThread() / 1024 / Math.Max(1, tries)} KB, laeuft {GC.CollectionCount(0)} mal"); Console.WriteLine($"DENKEN {games} Duelle, gewonnen {won}, Fehler {bad}, Zuege {turns / Math.Max(1, games)}, Fragen {asked}, bedacht {thought}, anders {changed}, Versuche {tries}, verlaufen {strayed}, je Versuch {spent * 1.0 / Math.Max(1, tries):0.0} ms, laengste {longest} ms, {sw.ElapsedMilliseconds} ms"); return bad;
    }
    /// <summary>Thinking ahead with any cards there are: every duel has to repeat itself exactly, and nothing hidden may be left in the imagined one.</summary>
    static int DenkFuzz(CardPool pool, int games, int start)
    {
        var all = pool.byId.Values.Where(c => !c.Is(Sub.Token) && (Legal == null || Legal.Contains(c.id)) && !Forbidden.Contains(c.name)).ToList(); var main = all.Where(c => !c.InExtra).ToList(); var extra = all.Where(c => c.InExtra).ToList(); int bad = 0, strayed = 0, thought = 0, hidden = 0, left = 0, won = 0; long tries = 0; var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int g = start; g < start + games; g++)
        {
            var r = new Random(g); var s = new DuelSetup { seed = g, first = g % 2, goat = Legal != null }; for (int p = 0; p < 2; p++) { s.main[p] = Enumerable.Range(0, 40).Select(_ => main[r.Next(main.Count)].id).ToList(); for (int i = 0; i < 18; i++) { CardDef c; do c = main[r.Next(main.Count)]; while (!c.IsMonster || c.level > 4); s.main[p][i] = c.id; } s.extra[p] = Enumerable.Range(0, 15).Select(_ => extra[r.Next(extra.Count)].id).ToList(); }
            var t = new T(); var d = new Duel(pool, t, s); t.d = d; var mind = new Mind(d, g) { most = 12, time = 60000 }; var plain = new Bot(g + 7, false) { duel = d };
            t.pick = q =>
            {
                if (q.player == 0 && r.Next(8) == 0)
                {
                    // the guesser says for every card what it is, and only the unknown ones may be asked for
                    var real = d.cards.Select(c => c.code).ToList(); var x = new Quiet(); var named = new HashSet<int>(); var e = new Duel(d, x, y => { var u = y.cards.Where(c => !y.Known(c, 0)).Select(c => c.uid).ToHashSet(); hidden += u.Count; y.Forget(0, new Random(g), c => { named.Add(c.uid); return pool.Named("Kuriboh"); }); left += u.Count(i => !named.Contains(i) || y.cards[i].def.name != "Kuriboh"); if (y.cards.Any(c => !u.Contains(c.uid) && !(c.owner == 0 && c.loc == Loc.Deck) && c.code != real[c.uid])) left += 1000; }); e.Run(); if (!x.woke) strayed++;
                }
                return q.player == 0 ? mind.Decide(q) : plain.Decide(q);
            };
            try { d.Run(60); if (d.winner == 0) won++; } catch (Exception e) { bad++; Console.WriteLine("Spiel " + g + ": " + e); } strayed += mind.strayed; thought += mind.thought; tries += mind.tries;
        }
        Console.WriteLine($"DENKFUZZ {games} Duelle, {won} gewonnen, {bad} Fehler, {thought} Entscheidungen, {tries} Versuche, {strayed} verlaufen, {hidden} verdeckte Karten, {left} davon verraten, {sw.ElapsedMilliseconds} ms"); return bad + strayed + left;
    }
    class Quiet : ITable { public bool woke; public int[] Decide(Question q) { woke = true; throw new DuelStopped(); } public void Show(Note n) { } }
    /// <summary>Tables of many duels and who won them, for the weights of Score: lernen games file [start].</summary>
    static int Lernen(CardPool pool, string root, int games, string file, int start)
    {
        var decks = Decks(pool, root); var inv = System.Globalization.CultureInfo.InvariantCulture; using var w = new StreamWriter(file); int bad = 0;
        for (int g = start; g < start + games; g++)
        {
            var r = new Random(g); var A = decks[r.Next(decks.Count)]; var B = decks[r.Next(decks.Count)]; var s = new DuelSetup { seed = 50000 + g, first = g % 2, goat = Legal != null }; s.main[0] = A.m; s.extra[0] = A.x; s.main[1] = B.m; s.extra[1] = B.x; var l = new List<double[]>();
            var t = new T { bots = new[] { new Bot(g, false), new Bot(g + 7, false) } }; var d = new Duel(pool, t, s); t.d = d; foreach (var b in t.bots) b.duel = d; t.seen = n => { if (n.kind == NoteKind.Turn && d.turn > 1) l.Add(Score.Look(d, 0)); };
            try { d.Run(120); } catch (Exception) { bad++; continue; } if (d.winner < 0 || d.winner > 1) continue; foreach (var x in l) w.WriteLine(g + "," + (d.winner == 0 ? 1 : 0) + "," + string.Join(",", x.Select(v => v.ToString("0.####", inv))));
        }
        Console.WriteLine($"LERNEN {games} Duelle, {bad} Fehler"); return bad;
    }
    /// <summary>The sample decks against each other: the present opponent against the one from before.</summary>
    static int Liga(CardPool pool, string root, int games, bool show)
    {
        var decks = new List<(string n, List<int> m, List<int> x)>(); string end = Legal != null ? "-Goat.txt" : ".txt"; foreach (var raw in File.ReadAllLines(Path.Combine(root, "Resources/Beispieldecks" + end)).Concat(File.ReadAllLines(Path.Combine(root, "Tests~/RegelTest/Testdecks" + end)))) { var l = raw.Trim(); if (l == "" || l[0] == '#') continue; if (l[0] == '[') { decks.Add((decks.Any(k => k.n == l) ? l + " alt" : l, new List<int>(), new List<int>())); continue; } var d = pool.Named(l.Substring(2)); for (int i = 0; i < l[0] - '0'; i++) (d.InExtra ? decks[^1].x : decks[^1].m).Add(d.id); }
        int won = 0, bad = 0, turns = 0; long worst = 0, asks = 0; var by = decks.ToDictionary(d => d.n, _ => (w: 0, n: 0)); var ends = new Dictionary<string, int>(); var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int g = 0; g < games; g++)
        {
            var A = decks[g % decks.Count]; var B = decks[(g / decks.Count) % decks.Count]; int seat = g / 2 % 2; var s = new DuelSetup { seed = 7000 + g, first = g % 2, goat = Legal != null }; s.main[seat] = A.m; s.extra[seat] = A.x; s.main[1 - seat] = B.m; s.extra[1 - seat] = B.x;
            var smart = new Bot(g, false); var old = new OldBot(g + 7, false); var t = new T(); var d = new Duel(pool, t, s); t.d = d; smart.duel = old.duel = d; t.pick = q => { var c = System.Diagnostics.Stopwatch.StartNew(); var r = q.player == seat ? smart.Decide(q) : old.Decide(q); worst = Math.Max(worst, c.ElapsedMilliseconds); return r; };
            try { d.Run(120); } catch (Exception e) { bad++; if (bad == 1) Console.WriteLine("Spiel " + g + ": " + e); continue; } finally { if (show && games == 1) Console.WriteLine(string.Join("\n", t.log)); }
            bool w = d.winner == seat; won += w ? 1 : 0; by[A.n] = (by[A.n].w + (w ? 1 : 0), by[A.n].n + 1); turns += d.turn; asks += t.asks; ends[d.winReason] = ends.TryGetValue(d.winReason, out var v) ? v + 1 : 1;
        }
        Console.WriteLine($"{games} Duelle: neuer Gegner gewinnt {won * 100 / Math.Max(1, games)} %, {bad} Fehler, {turns / Math.Max(1, games)} Zuege, laengste Antwort {worst} ms, {sw.ElapsedMilliseconds} ms  " + string.Join("  ", ends.Select(k => k.Key + ":" + k.Value))); foreach (var k in by) Console.WriteLine($"  {k.Key}: {k.Value.w}/{k.Value.n}"); return bad;
    }
    /// <summary>What the AI must never do again: summon before it has drawn, and eat up the memory while it imagines a search in the deck (Future Fusion).</summary>
    static int Ki(CardPool pool, string root)
    {
        int bad = 0; void Ok(bool b, string what) { if (!b) bad++; Console.WriteLine((b ? "ok      " : "FALSCH  ") + what); }
        foreach (var first in new[] { "Pot of Greed", "Graceful Charity", "Reinforcement of the Army" }) foreach (bool deep in new[] { false, true })
        {
            var s = new DuelSetup { seed = 3, first = 0, stacked = true, goat = Legal != null }; s.main[0] = new[] { "Vorse Raider", "Sakuretsu Armor", first, "Gemini Elf", "Smashing Ground", "Command Knight" }.Concat(Enumerable.Repeat("Vorse Raider", 32)).Append("Command Knight").Append("Marauding Captain").Select(n => pool.Named(n).id).ToList(); s.main[1] = Enumerable.Repeat(pool.Named("Vorse Raider").id, 40).ToList();
            var t = new T(); var d = new Duel(pool, t, s); t.d = d; var done = new List<string>(); var mind = new Mind(d, 1) { most = 24, time = 60000 }; var plain = new Bot(1, false) { duel = d }; t.pick = q => { var a = q.player == 0 && deep ? mind.Decide(q) : plain.Decide(q); if (q.player == 0 && q.kind == Ask.Idle && a.Length > 0) { var o = q.options[a[0]]; done.Add(o.act + " " + (o.uid >= 0 ? d.cards[o.uid].def.name : "")); } return a; };
            d.Run(1); Ok(done.Count > 1 && done[0] == "Activate " + first, $"KI {(deep ? "mit" : "ohne")} Vorausdenken spielt {first} zuerst ({string.Join(", ", done.Take(3))})");
        }
        if (Legal == null)
        {
            var decks = Decks(pool, root); var r = new Random(5); var A = decks[r.Next(decks.Count)]; var B = decks[r.Next(decks.Count)]; var s = new DuelSetup { seed = 30000, first = 0 }; s.main[0] = A.m; s.extra[0] = A.x; s.main[1] = B.m; s.extra[1] = B.x; var t = new T(); var d = new Duel(pool, t, s); t.d = d; var x = new Mind(d, 0) { most = 90, time = 60000 }; var y = new Mind(d, 0) { most = 90, time = 60000 };
            bool fusion = false; t.seen = n => fusion |= n.kind == NoteKind.Activate && n.a >= 0 && d.cards[n.a].def.name == "Future Fusion"; t.pick = q => q.player == 0 ? x.Decide(q) : y.Decide(q); new System.Threading.Thread(() => { while (true) { System.Threading.Thread.Sleep(50); if (System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64 > 900L << 20) { Console.WriteLine("FALSCH  Speicher laeuft voll beim Vorausdenken"); Console.Out.Flush(); Environment.Exit(9); } } }) { IsBackground = true }.Start();
            d.Run(3); Ok(fusion, $"Zukunftsfusion durchdacht, Speicher hoechstens {System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64 >> 20} MB");
        }
        return bad;
    }
    class T : ITable
    {
        public Bot[] bots; public Func<Question, int[]> pick; public Duel d; public int asks; public List<string> log = new List<string>(); public Dictionary<string, int> kinds = new Dictionary<string, int>();
        public int[] Decide(Question q)
        {
            if (++asks > 60000) throw new Exception("endlos: " + q.kind + " " + q.key); Check();
            if (q.options.Count == 0) throw new Exception("Frage ohne Antwort " + q.key); var a = pick != null ? pick(q) : bots[q.player].Decide(q);
            Declared(q, a); log.Add($"  ? P{q.player} {q.kind} {q.key} {(q.source >= 0 ? d.cards[q.source].def.name : "")} -> {string.Join(",", a.Select(i => q.options[i].act + ":" + (q.options[i].uid >= 0 ? d.cards[q.options[i].uid].def.name : q.options[i].text)))}"); return a;
        }
        /// <summary>What was declared and whether the rules have told both players of it afterwards.</summary>
        public static readonly Dictionary<string, int> told = new Dictionary<string, int>(), untold = new Dictionary<string, int>(), said = new Dictionary<string, int>(); (int p, string key, string text, string by)? open;
        static void Count(Dictionary<string, int> d, string k) => d[k] = d.TryGetValue(k, out var v) ? v + 1 : 1;
        void Declared(Question q, int[] a)
        {
            if (open is var (p0, k0, x0, b0)) { open = null; Count(untold, k0 + " | " + b0); }
            if (q.kind == Ask.Option && a.Length > 0 && q.options.Count > 1 && q.key is "race" or "attribute" or "cardname" or "level" or "number" or "effect" or "coin") open = (q.player, q.key, q.options[a[0]].text, q.source >= 0 ? d.cards[q.source].def.name : "");
        }
        public Action<Note> seen; public void Show(Note n) { seen?.Invoke(n);
            if (n.kind is NoteKind.Chosen or NoteKind.Works or NoteKind.Missed) Count(said, n.kind.ToString());
            if (n.kind == NoteKind.Chosen && open is var (p, key, text, by)) { bool same = n.player == p && (n.text == text || n.text == "level:" + text || n.text.Split('|').Contains(text)); Count(same ? told : untold, same ? key : key + " ANDERS " + n.text + " statt " + text + " P" + p + "/" + n.player + " | " + by); open = null; } if (n.kind != NoteKind.Move) log.Add($"{n.kind} P{n.player} {(n.a >= 0 ? d.cards[n.a].def.name : "")} {(n.b >= 0 ? "> " + d.cards[n.b].def.name : "")} {n.n} {n.text}  LP {d.P[0].lp}/{d.P[1].lp}"); kinds[n.kind.ToString()] = kinds.TryGetValue(n.kind.ToString(), out var v) ? v + 1 : 1; }
        void Check()
        {
            var seen = new HashSet<CardInst>(); for (int p = 0; p < 2; p++) { foreach (var l in new[] { Loc.Deck, Loc.Hand, Loc.Grave, Loc.Banish, Loc.Extra }) foreach (var c in d.P[p].List(l)) { if (c.loc != l || !seen.Add(c) || c.owner != p) throw new Exception($"Karte doppelt/falsch: {c} {c.loc} in {l}"); } for (int i = 0; i < 5; i++) { var c = d.P[p].mon[i]; if (c != null && (c.loc != Loc.Mon || c.seq != i || c.ctrl != p || !seen.Add(c))) throw new Exception("Monsterzone " + c); } for (int i = 0; i < 6; i++) { var c = d.P[p].sp[i]; if (c != null && (c.loc != Loc.Sp || c.seq != i || c.ctrl != p || !seen.Add(c))) throw new Exception("Zauberzone " + c); } }
            foreach (var c in d.cards) if (c.loc != Loc.None && !seen.Contains(c)) throw new Exception("Karte verloren: " + c + " " + c.loc);
        }
    }
    static HashSet<string> Staples; static HashSet<int> Legal; static HashSet<string> Forbidden;      // no deck can hold these, so they are not tested
    static int Fuzz(CardPool pool, int games, bool smart, int start)
    {
        var main = pool.byId.Values.Where(c => !c.InExtra && !c.Is(Sub.Token)).ToList(); var extra = pool.byId.Values.Where(c => c.InExtra).ToList(); if (Staples != null) { main = main.Where(c => Staples.Contains(c.name)).ToList(); extra = extra.Where(c => Staples.Contains(c.name)).ToList(); } if (Legal != null) { main = main.Where(c => Legal.Contains(c.id)).ToList(); extra = extra.Where(c => Legal.Contains(c.id)).ToList(); } main.RemoveAll(c => Forbidden.Contains(c.name)); extra.RemoveAll(c => Forbidden.Contains(c.name)); int bad = 0, turns = 0, done = 0; var total = new Dictionary<string, int>(); var errs = new Dictionary<string, int>(); var ends = new Dictionary<string, int>(); var sw = System.Diagnostics.Stopwatch.StartNew(); long asks = 0;
        for (int g = start; g < start + games; g++)
        {
            var r = new Random(g); var s = new DuelSetup { seed = g, first = g % 2, goat = Legal != null }; for (int p = 0; p < 2; p++) { s.main[p] = Enumerable.Range(0, 40).Select(_ => main[r.Next(main.Count)].id).ToList(); if (smart) for (int i = 0; i < 18; i++) { CardDef c; do c = main[r.Next(main.Count)]; while (!c.IsMonster || c.level > 4); s.main[p][i] = c.id; } s.extra[p] = Enumerable.Range(0, 15).Select(_ => extra[r.Next(extra.Count)].id).ToList(); }
            var t = new T { bots = new[] { new Bot(g, !smart), new Bot(g + 7, !smart) } }; var d = new Duel(pool, t, s); t.d = d; if (!smart) d.raised = p => p == 0 || r.Next(4) == 0; foreach (var b in t.bots) b.duel = d;
            try { d.Run(120); turns += d.turn; done += d.winner >= 0 ? 1 : 0; ends[d.winReason] = ends.TryGetValue(d.winReason, out var v) ? v + 1 : 1; } catch (Exception e) { bad++; var k = (e.Message + " @ " + (e.StackTrace ?? "").Split('\n').FirstOrDefault(x => x.Contains("Rules"))?.Trim()); errs[k] = errs.TryGetValue(k, out var v) ? v + 1 : 1; if (bad == 1) { Console.WriteLine("Spiel " + g); Console.WriteLine(string.Join("\n", t.log.Skip(Math.Max(0, t.log.Count - 12)))); Console.WriteLine(e); } }
            foreach (var kv in t.kinds) total[kv.Key] = total.TryGetValue(kv.Key, out var v2) ? v2 + kv.Value : kv.Value; asks += t.asks; if (games == 1) Console.WriteLine(string.Join("\n", t.log));
        }
        Console.WriteLine($"{games} Duelle, {bad} Fehler, {done} mit Sieger, {turns / Math.Max(1, games)} Zuege im Schnitt, {asks / games} Fragen, {sw.ElapsedMilliseconds} ms"); foreach (var kv in errs.OrderByDescending(x => x.Value).Take(12)) Console.WriteLine(kv.Value + "x " + kv.Key); Console.WriteLine(string.Join("  ", ends.Select(k => k.Key + ":" + k.Value))); Console.WriteLine(string.Join("  ", total.OrderByDescending(k => k.Value).Select(k => k.Key + ":" + k.Value))); Console.WriteLine("Angesagt: " + string.Join("  ", T.told.Concat(T.said).Select(k => k.Key + ":" + k.Value))); foreach (var k in T.untold.OrderByDescending(k => k.Value).Take(40)) Console.WriteLine("  nicht gemeldet " + k.Value + "x " + k.Key); return bad;
    }
    static void Read(CardPool pool, int top)
    {
        int[] c = new int[3]; var miss = new Dictionary<string, int>(); var ex = new Dictionary<string, string>();
        foreach (var d in pool.byId.Values)
        {
            Script s; try { s = pool.ScriptOf(d); } catch (Exception e) { Console.WriteLine("CRASH " + d.name + " " + e); continue; }
            c[s.Auto]++;
            foreach (var r in s.rest) { var k = System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(r, "\"[^\"]*\"", "N"), @"\d+", "#"); miss[k] = miss.TryGetValue(k, out var v) ? v + 1 : 1; ex[k] = d.name; }
        }
        Console.WriteLine($"voll {c[2]}  teilweise {c[1]}  gar nicht {c[0]}");
        foreach (var kv in miss.OrderByDescending(x => x.Value).Take(top)) Console.WriteLine(kv.Value + " | " + kv.Key + " | " + ex[kv.Key]);
    }
    public static void Show(CardPool pool, CardDef d)
    {
        if (d == null) { Console.WriteLine("??"); return; }
        var s = pool.ScriptOf(d); Console.WriteLine($"== {d.name} [{s.Auto}]");
        Console.WriteLine(JsonSerializer.Serialize(new { s.effects, s.statics, s.procs, s.rest, s.materials, s.tuner, s.equipTo }, new JsonSerializerOptions { IncludeFields = true, WriteIndented = false, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault }));
    }
}
