using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Duell.Rules
{
    /// <summary>The course of the duel: the messages of the core, the table that follows from them, and what is shown of it.</summary>
    public partial class Duel
    {
        const ulong Edison = 0x100 | 0x200 | 0x400 | 0x40000 | 0x10000 | 0x80000, Goat = Edison | 0x400000000 | 0x4 | 0x8 | 0x20 | 0x8000000 | 0x10000000 | 0x20000000 | 0x40000000 | 0x80000000 | 0x100000000 | 0x200000000;
        /// <summary>The piles in the order of the core: the last card of the deck is the top one.</summary>
        readonly Dictionary<(int p, Loc l), List<CardInst>> piles = new Dictionary<(int, Loc), List<CardInst>>();

        /// <summary>The first player is always player 0 of the core.</summary>
        int Us(int p) => p > 1 ? p : p ^ set.first; int Pl(int p) => p ^ set.first;

        // ------------------------------------------------------------------ the course
        public int Run(int maxTurns = 1000)
        {
            try
            {
                var s = new ulong[4]; var b = new byte[8]; var r = new Random(set.seed); for (int i = 0; i < 4; i++) { r.NextBytes(b); s[i] = BitConverter.ToUInt64(b, 0) | 1; }
                core.Create(s, (set.goat ? Goat : Edison) | (set.stacked ? 0x10UL : 0), (uint)set.lp, (uint)set.hand, 1);
                for (int p = 0; p < 2; p++)
                {
                    foreach (var l in new[] { Loc.Deck, Loc.Extra })
                    {
                        // the first card of the list is the top one, the core wants it last
                        var o = P[p].List(l).ToList(); o.Reverse(); foreach (var c in o) core.Add(Pl(p), c.code, Pl(p), (uint)l, 0, 8); piles[(p, l)] = o; 
                    }
                    foreach (var l in new[] { Loc.Hand, Loc.Grave, Loc.Banish }) piles[(p, l)] = new List<CardInst>(); Lists(p);
                }
                active = set.first; core.Start(); Reorder(0, Loc.Deck); Reorder(1, Loc.Deck); Say(NoteKind.Start, active);
                while (turn <= maxTurns && winner < 0)
                {
                    if (stop) break; int state = core.Process(out var m); fresh = true;
                    foreach (var e in core.Errors()) if (script == null) Log("Skript: " + e);      // what goes wrong in an imagined duel is nobody's business
                    for (int i = 0; i + 4 <= m.Length;) { int n = BitConverter.ToInt32(m, i); i += 4; if (n > 0) { var one = new byte[n]; Buffer.BlockCopy(m, i, one, 0, n); Got(one); } i += n; }
                    if (state == 0) break;
                }
            }
            catch (DuelOver) { }
            catch (DuelStopped) { }
            finally { core.Dispose(); }
            return winner;
        }

        // ------------------------------------------------------------------ cards and places
        List<CardInst> Pile(int p, Loc l) => piles[(p, l)];
        void Lists(int p) { if (Asleep) return; var d = Pile(p, Loc.Deck).ToList(); d.Reverse(); P[p].deck = d; P[p].grave = Pile(p, Loc.Grave); P[p].banish = Pile(p, Loc.Banish); P[p].extra = Pile(p, Loc.Extra); var h = Pile(p, Loc.Hand); P[p].hand = P[p].hand.Where(h.Contains).Concat(h.Except(P[p].hand)).ToList(); }
        CardInst At(int p, Loc l, int seq)
        {
            if (p > 1) return null; if (l == Loc.Mon) return seq < 5 ? P[p].mon[seq] : null; if (l == Loc.Sp) return seq < 6 ? P[p].sp[seq] : null; return piles.TryGetValue((p, l), out var k) && seq >= 0 && seq < k.Count ? k[seq] : null;
        }
        /// <summary>The card at this place. If the core names another one (the order in a hidden pile is only guessed), that one is brought there first.</summary>
        CardInst At(int p, Loc l, int seq, uint code)
        {
            var c = At(p, l, seq); if (code == 0 || c != null && Same(c, code) || (l & Loc.Field) != 0) return c; var k = Pile(p, l); int i = k.FindIndex(x => Same(x, code)); if (i < 0) return c;
            if (seq >= 0 && seq < k.Count) (k[i], k[seq]) = (k[seq], k[i]); else return k[i]; Lists(p); return k[seq];
        }
        bool Same(CardInst c, uint code) => c.code == code || data.cards.TryGetValue(c.code, out var d) && d.alias == code;
        /// <summary>After shuffling: the core knows the order.</summary>
        static readonly System.Text.RegularExpressions.Regex Looks = new System.Text.RegularExpressions.Regex(@"\btop\b|hand and deck|\b(select|reveal|show) \d", System.Text.RegularExpressions.RegexOptions.IgnoreCase); (CardInst by, int player) checkedBy;
        /// <summary>
        /// Cards are shown to player p. What lies in a deck is for their eyes only, as in EDOPro; anything else both see. A deck shown as a whole only proves that nothing (more) of the name was in it: "Nobleman of Crossout", or in Goat a search without a hit,
        /// after which the hand is shown as well. In these formats the players trust each other, so nothing of that is shown. Left out are cards whose text lets somebody look at the cards.
        /// </summary>
        void Shows(int p, List<CardInst> l)
        {
            var by = Now; bool looks = by != null && Looks.IsMatch(by.def.desc ?? ""); var trust = new HashSet<CardInst>();
            foreach (var g in l.Where(c => c.loc == Loc.Deck).GroupBy(c => c.owner)) if (!looks && g.Count() == P[g.Key].deck.Count) { trust.UnionWith(g); checkedBy = (by, g.Key); }
            if (by != null && checkedBy.by == by && l.Count > 0 && l.All(c => c.loc == Loc.Hand && c.owner == checkedBy.player && c.owner != p) && l.Count == P[checkedBy.player].hand.Count) return;
            l = l.Where(c => !trust.Contains(c) && (!c.OnField || !c.faceUp)).ToList(); foreach (var c in l) if (c.loc != Loc.Deck || c.owner != p) c.seen = true;
            foreach (var c in l) Say(NoteKind.Reveal, c.OnField ? c.ctrl : c.owner, c, null, 0, "", c.loc == Loc.Deck ? p : -1);
        }
        void Reorder(int p, Loc l)
        {
            var k = Pile(p, l); var rest = k.ToList(); var o = new List<CardInst>(); foreach (var q in Query(p, l, 1)) { int i = rest.FindIndex(c => c.code == q.code); if (i < 0) return; o.Add(rest[i]); rest.RemoveAt(i); }
            if (rest.Count > 0) return; piles[(p, l)] = o; Lists(p);
        }
        class Info { public uint code, status; public int pos, atk, def, level, attr; public ulong race; public bool there, open; }
        List<Info> Query(int p, Loc l, uint flags)
        {
            var res = new List<Info>(); var b = core.QueryLocation(flags, Pl(p), (uint)l); if (b.Length < 4) return res; int end = 4 + BitConverter.ToInt32(b, 0), i = 4; Info x = null;
            while (i + 2 <= Math.Min(end, b.Length))
            {
                int n = BitConverter.ToUInt16(b, i); i += 2; if (n == 0) { res.Add(new Info()); x = null; continue; } x ??= new Info { there = true }; uint f = BitConverter.ToUInt32(b, i); int v = n >= 8 ? BitConverter.ToInt32(b, i + 4) : 0;
                if (f == 0x80000000) { res.Add(x); x = null; } else if (f == 1) x.code = (uint)v; else if (f == 2) x.pos = v; else if (f == 0x10) x.level = v; else if (f == 0x40) x.attr = v; else if (f == 0x80) x.race = n >= 12 ? BitConverter.ToUInt64(b, i + 4) : (uint)v; else if (f == 0x100) x.atk = v; else if (f == 0x200) x.def = v; else if (f == 0x80000) x.status = (uint)v; else if (f == 0x100000) x.open = n > 4 && b[i + 4] != 0; i += n;
            }
            return res;
        }
        public static readonly string[] Attrs = { "EARTH", "WATER", "FIRE", "WIND", "LIGHT", "DARK", "DIVINE" }, Races = { "Warrior", "Spellcaster", "Fairy", "Fiend", "Zombie", "Machine", "Aqua", "Pyro", "Rock", "Winged Beast", "Plant", "Insect", "Thunder", "Dragon", "Beast", "Beast-Warrior", "Dinosaur", "Fish", "Sea Serpent", "Reptile", "Psychic", "Divine-Beast" };
        static string Word(string[] l, ulong bits, string none) { for (int i = 0; i < l.Length; i++) if ((bits >> i & 1) != 0) return l[i]; return none; }
        bool fresh;
        /// <summary>The values on the field come from the core, once after everything it has done.</summary>
        public void Recalc()
        {
            if (!fresh) return; fresh = false;
            for (int p = 0; p < 2; p++)
            {
                // played with an open hand (The Eye of Truth, Respect Play): the core says of every card whether it is public
                if (P[p].hand.Count > 0) { var h = Pile(p, Loc.Hand); var l = Query(p, Loc.Hand, 0x100001); for (int i = 0; i < h.Count && i < l.Count; i++) if (l[i].open && l[i].code == h[i].code) h[i].seen = true; }
                if (P[p].Mons.Any()) { var l = Query(p, Loc.Mon, 0x803d3); for (int i = 0; i < 5 && i < l.Count; i++) { var c = P[p].mon[i]; var q = l[i]; if (c == null || !q.there) continue; c.atk = Math.Max(0, q.atk); c.dfs = Math.Max(0, q.def); c.level = q.level & 0xff; c.negated = (q.status & 1) != 0 && c.faceUp && !c.def.Is(Sub.Normal); c.attr = Word(Attrs, (ulong)q.attr, c.attr); c.race = Word(Races, q.race, c.race).ToLowerInvariant(); if (!c.def.IsMonster) AsMonster(c); } }
                if (P[p].Sps.Any()) { var l = Query(p, Loc.Sp, 0x80001); for (int i = 0; i < 6 && i < l.Count; i++) if (P[p].sp[i] is CardInst c && l[i].there) c.negated = (l[i].status & 1) != 0 && c.faceUp; }
            }
        }
        /// <summary>A trap that became a monster, a spell under a hat.</summary>
        void AsMonster(CardInst c) { var d = c.def; c.trueDef = d; c.def = new CardDef { id = d.id, name = d.name, nameDe = d.nameDe, frame = "effect", sub = "Effect", type = Word(Races, 1, d.type), attr = c.attr, level = c.level, atk = c.atk, def = c.dfs, color = d.color, desc = "" }; c.def.type = c.race == "" ? "" : Races.FirstOrDefault(r => r.ToLowerInvariant() == c.race) ?? ""; }
        CardInst NewToken(uint code, int p)
        {
            data.cards.TryGetValue(code, out var k); data.names.TryGetValue(code, out var name); k ??= new CoreCard { code = code, sets = new ushort[0] }; var by = Now;
            var d = new CardDef { id = 0, by = by?.def.id ?? 0, name = name ?? "Token", frame = "token", type = Word(Races, k.race, ""), attr = Word(Attrs, k.attribute, ""), level = (int)k.level, atk = Math.Max(0, k.atk), def = Math.Max(0, k.def), color = "#C0C0C0" };
            var c = new CardInst { uid = cards.Count, def = d, owner = p, ctrl = p, loc = Loc.None, script = new Script { card = d }, code = code }; Reset(c); cards.Add(c); return c;
        }
        void Out(CardInst c)
        {
            if (c.loc == Loc.Mon) { if (P[c.ctrl].mon[c.seq] == c) P[c.ctrl].mon[c.seq] = null; } else if (c.loc == Loc.Sp) { if (P[c.ctrl].sp[c.seq] == c) P[c.ctrl].sp[c.seq] = null; } else if (c.loc != Loc.None) { Pile(c.owner, c.loc).Remove(c); Lists(c.owner); }
        }
        void In(CardInst c, int p, Loc l, int seq, int pos)
        {
            c.loc = l; c.faceUp = l == Loc.Grave || (l & (Loc.Field | Loc.Banish)) != 0 && (pos & 5) != 0; c.defPos = l == Loc.Mon && (pos & 12) != 0; c.ctrl = (l & Loc.Field) != 0 ? p : c.owner;
            if (l == Loc.Mon && seq < 5) { c.seq = seq; P[p].mon[seq] = c; } else if (l == Loc.Sp && seq < 6) { c.seq = seq; P[p].sp[seq] = c; } else if (l != Loc.None) { var k = Pile(c.owner, l); k.Insert(Math.Max(0, Math.Min(seq, k.Count)), c); Lists(c.owner); }
        }

        // ------------------------------------------------------------------ messages
        /// <summary>The card that works right now: the one that resolves, or the last one of the chain.</summary>
        CardInst Now => chain.Count > 0 ? chain[Math.Max(0, Math.Min(chain.Count, solving > 0 ? solving : chain.Count) - 1)].card : null;
        int solving, tributes, fused; bool targeting; ulong hint; CardInst placing, came; Act doing; Action<byte[]> before; bool startled, stirred; uint timing;
        readonly List<(int player, int turn, CardInst card)> bells = new List<(int, int, CardInst)>();
        /// <summary>Materials leave and the new monster comes: between them the core asks for its position. It is asked first, so that no question interrupts the picture.</summary>
        List<byte[]> held;
        class Reader
        {
            readonly byte[] b; public int i; public Reader(byte[] b, int i = 1) { this.b = b; this.i = i; } public bool More => i < b.Length;
            public int B() => b[i++]; public int S() { i += 2; return BitConverter.ToUInt16(b, i - 2); } public int I() { i += 4; return BitConverter.ToInt32(b, i - 4); } public uint U() { i += 4; return BitConverter.ToUInt32(b, i - 4); } public ulong L() { i += 8; return BitConverter.ToUInt64(b, i - 8); }
        }
        struct Where { public int p, seq, pos; public Loc l; }
        Where Loc_(Reader r) { var w = new Where { p = Us(r.B()), l = (Loc)r.B(), seq = r.I(), pos = r.I() }; return w; }
        CardInst At(Where w, uint code = 0) => w.l == 0 ? null : At(w.p, w.l, w.seq, code);
        CardInst Card(Reader r, bool wide = true) { uint code = r.U(); int p = Us(r.B()); var l = (Loc)r.B(); return At(p, l, wide ? r.I() : r.B(), code); }
        static bool Asks(int m) => m >= 10 && m <= 26 || m >= 140 && m <= 143 || m == 132;

        void Got(byte[] m)
        {
            int k = m[0];
            if (held != null)
            {
                if (k == 18 || k == 24 && false) { Handle(m); return; }
                if (k == 19) { var a = Position(m); var l = held; held = null; Reply(a); foreach (var x in l) Handle(x); return; }
                if (!Asks(k) && k != 60 && k != 62 && k != 70 && k != 1) { held.Add(m); return; }
                var h = held; held = null; foreach (var x in h) Handle(x);
            }
            else if (k == 50) { uint why = BitConverter.ToUInt32(m, m.Length - 4); if ((why & 8) != 0 && (Loc)m[6] != Loc.Mon && (Loc)m[16] != Loc.Mon || doing == Act.SpecialSummon && chain.Count == 0 && (Loc)m[16] != Loc.Mon) { held = new List<byte[]> { m }; return; } }
            Handle(m);
        }

        void Handle(byte[] m)
        {
            if (stop) throw new DuelStopped(); int k = m[0]; if (before != null && k != 2) { var b = before; before = null; b(m); }
            var r = new Reader(m);
            switch (k)
            {
                case 1: Log("Antwort abgelehnt: " + (last != null ? last[0].ToString() : "?")); if (++refused > 6) throw new Exception("Regelkern nimmt keine Antwort an, Frage " + last?[0]); if (last != null) Question(last); return;
                case 2: { int t = r.B(), p = Us(r.B()); ulong v = r.L(); if (t == 3) hint = v; else if (t >= 4 && t <= 10 && t != 5) Tells(t, p, v); break; }
                case 5: { int p = r.B(), why = r.B(); if (p > 1) Win(2, "draw"); Win(Us(p), why == 2 ? "deckout" : why <= 1 ? "lp" : why == 0x10 ? "hand" : why == 0x11 ? "countdown" : "card"); break; }
                case 30: case 42: { int p = Us(r.B()), n = r.I(); for (int i = 0; i < n; i++) if (Card(r) is CardInst c) { c.seen = true; Say(NoteKind.Reveal, c.owner, c); } break; }
                case 31: { int p = Us(r.B()), n = r.I(); var l = new List<CardInst>(); for (int i = 0; i < n; i++) if (Card(r) is CardInst c) l.Add(c); Shows(p, l); break; }
                case 32: { int p = Us(r.B()); Reorder(p, Loc.Deck); foreach (var x in P[p].deck) x.seen = false; if (turn > 0) Say(NoteKind.Shuffle, p); break; }
                case 33: Reorder(Us(r.B()), Loc.Hand); break; case 39: Reorder(Us(r.B()), Loc.Extra); break;
                case 35: Swapped(Us(r.B())); break;
                case 36:
                    {
                        var l = (Loc)r.B(); int n = r.B(); var a = new List<Where>(); for (int i = 0; i < n * 2; i++) a.Add(Loc_(r)); var c = a.Take(n).Select(w => At(w)).ToList(); foreach (var x in c) if (x != null) { x.seen = false; x.stamp++; } if (c.Count == 0 || c.Any(x => x == null)) break; int own = c[0].ctrl;
                        // face-down cards change places: from now on nobody but the core knows which is which
                        var codes = Query(own, l, 1); var row = l == Loc.Mon ? P[own].mon : P[own].sp; var rest = c.ToList(); foreach (var w in a.Take(n)) { if (w.seq >= codes.Count) continue; var x = rest.FirstOrDefault(y => y.code == codes[w.seq].code) ?? rest[0]; rest.Remove(x); row[w.seq] = x; x.seq = w.seq; x.stamp++; x.seen = false; }
                        Say(NoteKind.Shuffle, own, null, null, (int)l, "set:" + string.Join(",", a.Take(n).Select(w => w.seq))); break;
                    }
                case 40:
                    {
                        Held(); turn++; active = Us(r.B()); startled = stirred = false; doing = 0; placing = null; attacker = target = null; Say(NoteKind.Turn, active, null, null, turn);
                        foreach (var b in bells) if (b.turn + 20 >= turn) Say(NoteKind.Sign, b.player, b.card, null, b.turn + 20 - turn, "countdown"); break;
                    }
                case 41:
                    {
                        int f = r.S(); var ph = f == 1 ? Phase.Draw : f == 2 ? Phase.Standby : f == 4 ? Phase.Main1 : f == 0x100 ? Phase.Main2 : f == 0x200 ? Phase.End : Phase.Battle; if (f != 1 && f != 4) Stir(); if (ph == phase && ph != Phase.Draw) break; phase = ph; if (ph != Phase.Battle) attacker = target = null; Say(NoteKind.Phase, active, null, null, (int)ph); break;
                    }
                case 50: Moved(r); break;
                case 53:
                    {
                        uint code = r.U(); int p = Us(r.B()); var l = (Loc)r.B(); int q = r.B(), from = r.B(), to = r.B(); var c = At(p, l, q); if (c == null) break; bool up = (to & 5) != 0, was = (from & 5) != 0; c.faceUp = up; c.defPos = l == Loc.Mon && (to & 12) != 0; if (was && !up) c.seen = true; if (l != Loc.Mon) break;
                        fresh = true; if (up && !was) Say(NoteKind.Flip, p, c); else if (!up && was) { c.stamp++; c.seen = true; Say(NoteKind.Set, p, c); } else { Stir(); Say(NoteKind.Position, p, c); } break;
                    }
                case 54: { uint code = r.U(); var c = At(Loc_(r)); if (c != null) { Stir(); Say(NoteKind.Set, c.ctrl, c); } break; }
                case 55:
                    {
                        uint a1 = r.U(); var w1 = Loc_(r); uint a2 = r.U(); var w2 = Loc_(r); var x = At(w1); var y = At(w2); if (x == null || y == null) break; Out(x); Out(y); In(x, w2.p, w2.l, w2.seq, w1.pos); In(y, w1.p, w1.l, w1.seq, w2.pos); if (w1.p != w2.p) { x.seen = y.seen = true; Say(NoteKind.Control, w2.p, x); Say(NoteKind.Control, w1.p, y); } break;
                    }
                case 60: { uint code = r.U(); var c = At(Loc_(r)); if (c == null) break; came = c; c.turnSummoned = turn; Say(NoteKind.Summon, c.ctrl, c, null, tributes); tributes = 0; coming = true; break; }
                case 61: case 63: case 65: if (coming && came != null && came.ctrl == active || by_) Startle(); coming = by_ = false; break;
                case 62:
                    {
                        uint code = r.U(); var c = At(Loc_(r)); if (c == null) break; came = c; c.special = true; c.turnSummoned = turn; var by = Now; if (by?.def.name == "Future Fusion" && c.def.InExtra) Say(NoteKind.Sign, by.ctrl, by, null, 2, "grow"); Say(NoteKind.SpecialSummon, c.ctrl, c); if (by == null) coming = true; else by_ = true; break;
                    }
                case 64: { uint code = r.U(); var c = At(Loc_(r)); if (c == null) break; came = c; c.faceUp = true; c.defPos = false; c.turnSummoned = turn; Say(NoteKind.Flip, c.ctrl, c); coming = true; break; }
                case 70:
                    {
                        uint code = r.U(); var w = Loc_(r); var c = At(w, code); r.B(); r.B(); r.I(); ulong desc = r.L(); int n = r.I(); if (c == null) { Log("Kette ohne Karte " + code); break; } bool card = !c.def.IsMonster && c.loc == Loc.Sp && laid == c || c.trueDef == null && !c.def.IsMonster && Fresh(c); laid = null; if (c.OnField) c.faceUp = true;
                        int p = activating >= 0 ? activating : c.OnField ? c.ctrl : c.owner; activating = -1; var e = Which(c, desc, card); chain.Add(new Link { card = c, e = e, player = p, stamp = c.stamp }); solving = 0; targeting = true; if (chain.Count == 1) startled = stirred = false; Say(NoteKind.Activate, p, c, null, chain.Count); break;
                    }
                case 71: targeting = false; break;
                case 72:
                    {
                        solving = r.B(); if (solving > chain.Count || solving < 1) break; var l = chain[solving - 1]; targeting = false; fused = 0;
                        before = x => { if (x[0] == 75 || x[0] == 76) { l.negated = true; Say(NoteKind.Negated, l.player, l.card); } else Say(NoteKind.Resolve, l.player, l.card, null, l.e?.index ?? 0); }; break;
                    }
                case 73:
                    {
                        int n = r.B(); if (n > chain.Count || n < 1) break; var l = chain[n - 1]; if (!l.negated && l.card.def.name == "Final Countdown") { bells.Add((l.player, turn, l.card)); Say(NoteKind.Sign, l.player, l.card, null, 20, "countdown"); }
                        chain.RemoveRange(n - 1, chain.Count - n + 1); solving = 0; Say(NoteKind.Done, l.player, l.card); break;
                    }
                case 74: chain.Clear(); solving = 0; targeting = false; break;
                case 81: case 83:
                    {
                        int p = k == 81 ? Us(r.B()) : 0, n = r.I(); for (int i = 0; i < n; i++) { var t = At(Loc_(r)); if (t == null || k == 81 || !targeting || chain.Count == 0) continue; var l = chain[chain.Count - 1]; if (l.targets.Contains(t)) continue; l.targets.Add(t); Say(NoteKind.Target, l.player, l.card, t); } break;
                    }
                case 90: { int p = Us(r.B()), n = r.I(); for (int i = 0; i < n; i++) { uint code = r.U(); int pos = r.I(); var c = At(p, Loc.Deck, Pile(p, Loc.Deck).Count - 1, code); if (c == null) continue; bool open = c.seen || (pos & 5) != 0; Out(c); Reset(c); In(c, p, Loc.Hand, 999, 8); c.seen = open; Say(NoteKind.Draw, p, c); } break; }
                case 91: { int p = Us(r.B()), n = r.I(); P[p].lp = Math.Max(0, P[p].lp - n); Say(NoteKind.Damage, p, Now ?? (attacker != null && attacker.ctrl == p ? target ?? attacker : attacker), null, n); break; }
                case 92: { int p = Us(r.B()), n = r.I(); P[p].lp += n; Say(NoteKind.Heal, p, Now, null, n); break; }
                case 94: { int p = Us(r.B()), n = r.I(), d = n - P[p].lp; P[p].lp = n; if (d != 0) Say(d < 0 ? NoteKind.Pay : NoteKind.Heal, p, Now, null, Math.Abs(d)); break; }
                case 100: { int p = Us(r.B()), n = r.I(); P[p].lp = Math.Max(0, P[p].lp - n); Say(NoteKind.Pay, p, null, null, n); break; }
                case 93: { var c = At(Loc_(r)); var t = At(Loc_(r)); if (c == null || t == null) break; c.equipTo = t; Say(NoteKind.Equip, c.ctrl, c, t); break; }
                case 95: { var c = At(Loc_(r)); if (c != null) c.equipTo = null; break; }
                case 96: { var c = At(Loc_(r)); var t = At(Loc_(r)); if (c != null && t != null && c.OnField && t.OnField) c.link = t; break; }
                case 97: { var c = At(Loc_(r)); if (c != null) c.link = null; break; }
                case 101: case 102: { int t = r.S(), p = Us(r.B()); var c = At(p, (Loc)r.B(), r.B()); int n = r.S(); if (c == null) break; string name = data.Counter(t).ToLowerInvariant(); c.counters[name] = Math.Max(0, c.Counter(name) + (k == 101 ? n : -n)); Say(NoteKind.Counter, p, c, null, k == 101 ? n : -n, name); break; }
                case 120: { var c = At(Loc_(r)); if (c != null) Say(NoteKind.Missed, c.OnField ? c.ctrl : c.owner, c); break; }
                case 160: { var c = At(Loc_(r)); if (r.B() != 1 || c == null || !c.OnField) break; c.turns = (int)r.L(); if (c.turns > 0) Say(NoteKind.Counter, c.ctrl, c, null, c.turns, "turn"); break; }      // a card has counted a turn
                case 110: { attacker = At(Loc_(r)); target = At(Loc_(r)); if (attacker != null) { attacker.attackedTurn = turn; Say(NoteKind.Attack, attacker.ctrl, attacker, target); Startle(); } break; }
                case 111:
                    {
                        var a = At(Loc_(r)); r.I(); r.I(); r.B(); var t = At(Loc_(r)); if (a == null) break;
                        // is this the last blow? The damage is told right after it
                        Stir(); before = x => { int hurt = x[0] == 91 ? Us(x[1]) : -1; bool ends = hurt >= 0 && BitConverter.ToInt32(x, 2) >= P[hurt].lp; Say(NoteKind.BattleHit, a.ctrl, a, t, !ends ? 0 : hurt != a.ctrl ? 1 : 2); }; break;
                    }
                case 112: if (attacker != null) Say(NoteKind.Negated, 1 - attacker.ctrl, attacker); break;
                case 113: Stir(); damage = true; break; case 114: Stir(); damage = false; break;
                case 130: case 131: { int p = Us(r.B()), n = r.B(); for (int i = 0; i < n; i++) Say(k == 130 ? NoteKind.Coin : NoteKind.Die, p, Now, null, r.B()); break; }
                default: if (Asks(k)) { refused = 0; Question(m); } break;
            }
        }
        /// <summary>The core tells what a player has decided, so that both know: one of several effects, a type, an attribute, a card name, a number or level. "@" stands before the number of a text.</summary>
        void Tells(int t, int p, ulong v)
        {
            if (Asleep) return; string Bits(int first) => string.Join("|", Enumerable.Range(0, 40).Where(i => (v >> i & 1) != 0).Select(i => Line((ulong)(first + i))));
            if (t == 8 || t == 10) { int id = data.Id((uint)v, set.goat); if (id == 0) return; if (t == 8) Say(NoteKind.Chosen, p, Now, null, 0, "card:" + id); else Say(NoteKind.Works, p, null, null, id); return; }
            string s = t == 4 ? v == 60 ? "heads" : v == 61 ? "tails" : Line(v) : t == 6 ? Bits(1020) : t == 7 ? Bits(1010) : (levels ? "level:" : "") + (v & 0xffffffff); if (s != "") Say(NoteKind.Chosen, p, Now, null, 0, s);
        }
        bool levels;
        bool damage; int refused; byte[] last; CardInst laid; int activating = -1;
        bool Fresh(CardInst c) => c.loc == Loc.Sp && !chain.Any(l => l.card == c) && !c.ever.Contains(c.stamp) && c.ever.Add(c.stamp);
        /// <summary>The other player did something one may want to answer.</summary>
        void Startle() { Stir(); startled = true; } bool coming, by_;
        /// <summary>A moment at which a held key stops the game, also without a card to play. If the core gave no chance to answer the last one, the player gets it now.</summary>
        void Stir() { Held(); stirred = true; }
        void Held()
        {
            if (!stirred || chain.Count > 0 || turn == 0) return; stirred = false; if (!Raised(1 - active)) return;
            var q = new Question { player = 1 - active, kind = Ask.Chain, key = "hold", cancel = true, source = (attacker ?? came)?.uid ?? -1 }; q.options.Add(new Choice { act = Act.Pass }); Decide(q);
        }

        static Why Why_(uint w, bool chained)
        {
            Why y = 0; if ((w & 0x20) != 0) y |= Why.Battle; if ((w & 0x40) != 0) y |= Why.Effect; if ((w & 0x80) != 0) y |= Why.Cost; if ((w & 2) != 0) y |= Why.Tribute; if ((w & 8) != 0 && (w & 0x10) == 0 && (w & 2) == 0) y |= Why.Material; if (!chained && (w & 10) != 0 || (w & 0x540) == 0x400 || (w & 0x300) != 0 || (w & 0x10) != 0) y |= Why.Rule; return y;
        }
        /// <summary>
        /// A card leaves the hand: what does the other player still know of the rest? Face-down (set, back into the deck) it could have been any of them, so nothing is certain any more, unless they knew the whole hand: then they also know what was set.
        /// Openly: if it is a second copy of a known card, nobody can tell which of the two it was, and the known one counts as played.
        /// </summary>
        bool Leaves(CardInst c, bool openly)
        {
            var h = P[c.owner].hand; if (openly) { if (!c.seen && h.FirstOrDefault(x => x != c && x.seen && x.code == c.code) is CardInst twin) twin.seen = false; return true; }
            if (h.All(x => x.seen)) return true; foreach (var x in h) x.seen = false; return false;
        }
        void Moved(Reader r)
        {
            uint code = r.U(); var a = Loc_(r); var b = Loc_(r); uint why = r.U(); var c = a.l == 0 ? NewToken(code, b.p) : At(a, code); if (c == null) { Log($"Zug ohne Karte {code} {a.l} {a.seq}"); return; }
            bool chained = chain.Count > 0; var y = Why_(why, chained); var by = Now; var from = c.loc; bool field = c.OnField, stays = field && (b.l & Loc.Field) != 0;
            if (field && !stays && (why & 1) != 0) Say(NoteKind.Destroyed, c.ctrl, c, (y & Why.Battle) != 0 ? c == attacker ? target : attacker : by, (int)y);
            if ((why & 2) != 0 && (why & 0x10) != 0) tributes++; if (by?.def.name == "Future Fusion" && a.l == Loc.Deck && (why & 8) != 0) Say(NoteKind.Sign, by.ctrl, by, null, ++fused, "pick");
            int was = c.ctrl; bool open = c.OnField ? c.faceUp || c.seen : c.loc == Loc.Hand ? b.l != Loc.Hand && Leaves(c, b.l == Loc.Grave || (b.pos & 5) != 0) : c.loc == Loc.Grave || c.loc == Loc.Banish && c.faceUp || c.loc == Loc.Deck && c.seen; Out(c); if (!stays) Reset(c); else if (a.l != b.l) { c.stamp++; if (c.trueDef != null) { c.def = c.trueDef; c.trueDef = null; } }
            if (b.l == 0 || c.def.Is(Sub.Token) && (b.l & Loc.Field) == 0) { c.loc = Loc.None; c.equipTo = c.link = null; Say(NoteKind.Move, c.owner, c, null, (int)from, y.ToString()); return; }
            if ((b.l & Loc.Field) == 0) c.owner = b.p; In(c, b.p, b.l, b.seq, b.pos); c.seen = open && b.l != Loc.Deck || stays && was != c.ctrl; /* it changed sides: the one knew it, the other one may look at it now */ fresh = true; if (!field && c.OnField) c.turnPlaced = turn;
            if (!c.OnField) { foreach (var x in cards) { if (x.link == c) x.link = null; if (x.equipTo == c) x.equipTo = null; } Say(NoteKind.Move, c.owner, c, null, (int)from | (int)b.l << 8, y + ((why & 0x4000) != 0 ? ", Discard" : "")); return; }
            if (a.l == Loc.Mon && b.l == Loc.Mon) { if (was != c.ctrl) Say(NoteKind.Control, c.ctrl, c); return; }
            // it lies on the field: usually the next message says how it came there
            laid = c; before = m => { if (m[0] != 54 && (m[0] < 60 || m[0] > 65) && m[0] != 70 && m[0] != 93) Say(NoteKind.Set, c.ctrl, c, null, 1); };
        }
        void Swapped(int p)
        {
            var g = Pile(p, Loc.Grave).ToList(); var d = Pile(p, Loc.Deck).ToList(); foreach (var c in g.Concat(d)) Out(c); foreach (var c in d) { Reset(c); In(c, p, Loc.Grave, 999, 1); } foreach (var c in g) { Reset(c); In(c, p, c.def.InExtra ? Loc.Extra : Loc.Deck, 999, 8); } Reorder(p, Loc.Deck); Say(NoteKind.Shuffle, p);
        }

        // ------------------------------------------------------------------ which effect
        /// <summary>The core knows an effect by its printed line; the pictures and the virtual opponent know it by its number in the text of the card.</summary>
        Effect Which(CardInst c, ulong desc, bool card)
        {
            var l = c.script.effects; if (l.Count == 0) return null; var can = card ? l.Where(e => e.kind == EKind.Card).ToList() : l.Where(e => e.kind != EKind.Card && e.kind != EKind.Continuous && ((c.loc & e.from) != 0 || e.kind == EKind.Trigger)).ToList(); if (can.Count == 0) can = l;
            if (can.Count == 1 || desc >> 20 == 0) return can[0]; string t = data.Text(desc, false); return can.OrderByDescending(e => Alike(t, e.text)).First();
        }
        static double Alike(string a, string b)
        {
            HashSet<string> W(string s) => new HashSet<string>(s.ToLowerInvariant().Split(new[] { ' ', ',', '.', ':', ';', '(', ')', '"', '\n' }, StringSplitOptions.RemoveEmptyEntries).Where(x => x.Length > 3).Select(x => x.Length > 5 ? x.Substring(0, 5) : x)); var u = W(a); var v = W(b); if (u.Count == 0) return 0; return u.Count(v.Contains) / (double)u.Count;
        }
    }
}
