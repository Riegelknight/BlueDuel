using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Duell.Rules
{
    /// <summary>The questions of the core, and the answers it gets.</summary>
    public partial class Duel
    {
        void Reply(byte[] a) => core.Answer(a);
        void Reply(int v) => core.Answer(BitConverter.GetBytes(v));
        /// <summary>A line of a card or of EDOPro; every headset shows it in its own language.</summary>
        static string Line(ulong desc) => "@" + desc;

        void Question(byte[] m)
        {
            last = m; var r = new Reader(m); int p = Us(r.B()); ulong why = hint; if (m[0] != 18 && m[0] != 24) hint = 0;
            switch (m[0])
            {
                case 11: Idle(p, r); break; case 10: Battle(p, r); break; case 16: Chain(p, r); break; case 19: Reply(Position(m)); break; case 23: Sum(p, r, why); break;
                case 12:
                    {
                        uint code = r.U(); var c = At(Loc_(r), code); ulong desc = r.L(); if (c == null) { Reply(0); break; }
                        // "destroy this instead", "apply it": only the start of an effect of its own is a trigger
                        bool starts = desc == 0 || desc == 221 || desc >> 20 != 0; if (!starts) { Reply(YesNo(p, "text", c, desc.ToString()) ? 1 : 0); break; }
                        var q = new Question { player = p, kind = Ask.Chain, key = "trigger", cancel = true, source = c.uid }; q.options.Add(new Choice { uid = c.uid, act = Act.Activate, n = Which(c, desc, false)?.index ?? 0 }); q.options.Add(new Choice { act = Act.Pass }); var a = Decide(q); bool yes = a.Length > 0 && a[0] == 0; if (yes) activating = p; Reply(yes ? 1 : 0); break;
                    }
                case 13:
                    {
                        ulong desc = r.L(); if (desc == 31 && attacker_ != null) { if (!aimed) Aim(attacker_, false); Reply(aim == null ? 1 : 0); if (aim == null) aimed = false; break; }
                        Reply(YesNo(p, "text", Now ?? placing, desc.ToString()) ? 1 : 0); break;
                    }
                case 14: Options(p, r, why); break;
                case 15:
                    {
                        bool cancel = r.B() != 0; int min = r.I(), max = r.I(), n = r.I(); var l = new List<CardInst>(); for (int i = 0; i < n; i++) { uint code = r.U(); l.Add(At(Loc_(r), code)); }
                        if (why == 549 && attacker_ != null) { if (!aimed) Aim(attacker_, cancel, l); aimed = false; int i = aim == null ? -1 : l.IndexOf(aim); if (i < 0 && !cancel) i = 0; if (i < 0) Reply(-1); else Take(new[] { i }); break; }
                        if (n == 0) { Reply(-1); break; } string key = Key(why, l, out string arg); if (phase == Phase.End && chain.Count == 0 && why == 501 && l.All(c => c?.loc == Loc.Hand) && min == Pile(p, Loc.Hand).Count - 6) key = "handlimit";
                        var a = Cards(p, l, min, max, key, arg, cancel); if (a.Length == 0) Reply(-1); else Take(a); break;
                    }
                case 26:
                    {
                        bool done = r.B() != 0, cancel = r.B() != 0; int min = r.I(), max = r.I(), n = r.I(); var l = new List<CardInst>(); for (int i = 0; i < n; i++) { uint code = r.U(); l.Add(At(Loc_(r), code)); } int back = r.I(); var had = new HashSet<CardInst>(); for (int i = 0; i < back; i++) { uint code = r.U(); if (At(Loc_(r), code) is CardInst c) had.Add(c); }
                        var left = Enumerable.Range(0, n).Where(i => l[i] == null || !had.Contains(l[i])).ToList();      // tributes for a special summon: the core offers the chosen ones again, to take them back
                        if (left.Count == 0) { if (done || cancel) Reply(-1); else Reply(One(0)); break; }
                        // what is already chosen lies marked; enough of it and the rest may be left out
                        var can = left.Select(i => l[i]).ToList(); string key = Key(why, can, out string arg); var a = Cards(p, can, 1, 1, key, done && back > 0 ? "done" : arg, done || cancel); Reply(a.Length == 0 ? BitConverter.GetBytes(-1) : One(left[a[0]])); break;
                    }
                case 20:
                    {
                        bool cancel = r.B() != 0; int min = r.I(), max = r.I(), n = r.I(); var l = new List<(CardInst c, int worth)>(); for (int i = 0; i < n; i++) { uint code = r.U(); int o = Us(r.B()); var z = (Loc)r.B(); var c = At(o, z, r.I(), code); l.Add((c, Math.Max(1, r.B()))); }
                        var got = new List<int>(); bool off = false;
                        while (got.Sum(i => l[i].worth) < min) { var can = Enumerable.Range(0, n).Where(i => !got.Contains(i)).ToList(); if (can.Count == 0) break; var a = Cards(p, can.Select(i => l[i].c).ToList(), 1, 1, "tribute", "", cancel && got.Count == 0, placing); if (a.Length == 0) { off = true; break; } got.Add(can[a[0]]); }
                        while (!off && got.Count < max && min == 0 && got.Count < n) { var can = Enumerable.Range(0, n).Where(i => !got.Contains(i)).ToList(); var a = Cards(p, can.Select(i => l[i].c).ToList(), 1, 1, "tribute", "done", true, placing); if (a.Length == 0) break; got.Add(can[a[0]]); }
                        if (off) Reply(-1); else Take(got); break;
                    }
                case 18: case 24:
                    {
                        int n = Math.Max(1, r.B()); uint no = r.U(); var free = new List<(int p, Loc l, int seq)>();
                        for (int side = 0; side < 2; side++) foreach (int s in new[] { 2, 1, 3, 0, 4, 5 }) { int own = side == 0 ? p : 1 - p; if (s < 5 && (no >> (side * 16 + s) & 1) == 0) free.Add((own, Loc.Mon, s)); if ((no >> (side * 16 + 8 + s) & 1) == 0) free.Add((own, Loc.Sp, s)); }
                        var res = new List<(int p, Loc l, int seq)>(); var w = place[p]; if (m[0] == 18 && w.uid >= 0 && placing != null && w.uid == placing.uid) { int i = free.FindIndex(f => f.p == p && f.seq == w.seq); if (i >= 0) res.Add(free[i]); place[p] = (-1, 0); }
                        // a monster that an effect brings: it goes where it was laid. Was it not laid yet, because there was nothing to choose, it is laid now
                        else if (m[0] == 18 && free.Any(f => f.p == p && f.l == Loc.Mon) && Coming(p, (uint)hint) is CardInst c) { int i = free.FindIndex(f => f.p == p && f.l == Loc.Mon && f.seq == spots[c.uid]); spots[c.uid] = -1; if (i >= 0) { res.Add(free[i]); Laid++; } }
                        if (m[0] == 24) while (res.Count < n && free.Count > 0) { int i = free.Count <= n - res.Count ? 0 : Option(p, "zone", free.Select(f => $"zone:{(f.p == p ? 0 : 1)}:{(f.l == Loc.Mon ? 0 : 1)}:{f.seq}").ToList(), Now); res.Add(free[i]); free.RemoveAt(i); }
                        else while (res.Count < n) { var f = free.FirstOrDefault(x => !res.Contains(x)); if (f.l == 0) break; res.Add(f); }
                        hint = 0; Reply(res.SelectMany(f => new[] { (byte)Pl(f.p), (byte)f.l, (byte)f.seq }).ToArray()); break;
                    }
                case 21: Log("Kettenreihenfolge gefragt"); Reply(-1); break;
                case 25:
                    {
                        int n = r.I(); var l = new List<CardInst>(); for (int i = 0; i < n; i++) { uint code = r.U(); int o = Us(r.B()); var z = (Loc)r.I(); l.Add(At(o, z, r.I(), code)); }
                        var order = new byte[n]; var left = Enumerable.Range(0, n).ToList(); for (byte k = 0; k < n; k++) { int i = left.Count == 1 ? 0 : Math.Max(0, Cards(p, left.Select(x => l[x]).ToList(), 1, 1, "decktop", "", false).DefaultIfEmpty(0).First()); order[left[i]] = k; left.RemoveAt(i); } Reply(order); break;
                    }
                case 22:
                    {
                        int type = r.S(), need = r.S(), n = r.I(); var l = new List<(CardInst c, int has)>(); for (int i = 0; i < n; i++) { r.U(); int o = Us(r.B()); var z = (Loc)r.B(); var c = At(o, z, r.B()); l.Add((c, r.S())); } var take = new int[n];
                        while (need > 0) { var can = Enumerable.Range(0, n).Where(i => l[i].has > take[i]).ToList(); if (can.Count == 0) break; int i = can.Count == 1 ? can[0] : can[Cards(p, can.Select(x => l[x].c).ToList(), 1, 1, "counter", "", false).DefaultIfEmpty(0).First()]; take[i]++; need--; }
                        Reply(take.SelectMany(t => BitConverter.GetBytes((ushort)t)).ToArray()); break;
                    }
                case 132: Reply(dice.Next(1, 4)); break;
                case 140: case 141: { int n = r.B(); ulong can = m[0] == 140 ? r.L() : r.U(), got = 0; var bits = Enumerable.Range(0, 40).Where(i => (can >> i & 1) != 0).ToList(); for (; n > 0 && bits.Count > 0; n--) { int i = bits.Count == 1 ? 0 : Option(p, m[0] == 140 ? "race" : "attribute", bits.Select(b => Line((ulong)((m[0] == 140 ? 1020 : 1010) + b))).ToList(), Now); got |= 1UL << bits[i]; bits.RemoveAt(i); } Reply(m[0] == 140 ? BitConverter.GetBytes(got) : BitConverter.GetBytes((int)got)); break; }
                case 142: Name(p, r); break;
                case 143: { int n = r.B(); levels = why == 567; var l = new List<string>(); for (int i = 0; i < n; i++) l.Add((r.L() & 0xffffffff).ToString()); Reply(n == 1 ? 0 : Option(p, why == 567 ? "level" : "number", l, Now)); break; }
                default: Log("Unbekannte Frage " + m[0]); Reply(0); break;
            }
        }
        static byte[] One(int i) => BitConverter.GetBytes(1).Concat(BitConverter.GetBytes(i)).ToArray();
        void Take(IEnumerable<int> l) { var a = l.ToList(); Reply(BitConverter.GetBytes(0).Concat(BitConverter.GetBytes(a.Count)).Concat(a.SelectMany(BitConverter.GetBytes)).ToArray()); }

        int[] Cards(int p, List<CardInst> l, int min, int max, string key, string arg, bool cancel, CardInst src = null)
        {
            if (arg == "" && !Skips) arg = Told(Now, key, l, min, max); var q = new Question { player = p, kind = Ask.Cards, key = key, arg = arg, min = Math.Max(1, min), max = Math.Max(1, Math.Min(max, l.Count)), cancel = cancel || min == 0, source = (src ?? Now ?? placing)?.uid ?? -1 }; q.min = Math.Min(q.min, l.Count);
            bool skip = Skips, sum = key == "doSummon" || key == "target" && arg == "Summon"; int lies = sum && !skip ? Lies(Now) : 0; foreach (var c in l) q.options.Add(skip ? nothing : new Choice { uid = c?.uid ?? -1, act = Act.Pick, n = sum ? lies : 0 }); var a = Decide(q);
            if (sum && q.seats != null && q.seats.Length == a.Length) for (int i = 0; i < a.Length; i++) if (l[a[i]] is CardInst c) spots[c.uid] = q.seats[i] < 5 ? q.seats[i] : -1; return a;
        }
        /// <summary>Where the players have laid the monsters that are to be summoned by an effect; -1: no place wanted, or it is used up.</summary>
        readonly Dictionary<int, int> spots = new Dictionary<int, int>(); /// <summary>How many monsters came exactly where they were laid.</summary>
        public int Laid { get; private set; }
        CardInst Coming(int p, uint code)
        {
            if (code == 0) return null; foreach (int u in spots.Keys) if (Same(cards[u], code) && spots[u] >= 0) return cards[u];
            if (solving == 0) return null; var l = cards.Where(x => Same(x, code) && x.loc != Loc.None && !x.OnField).ToList(); if (l.Count == 0 || l.Any(x => spots.ContainsKey(x.uid))) return null; var c = l.OrderBy(x => x != Now).ThenBy(x => x.owner != p).First(); Cards(p, new List<CardInst> { c }, 1, 1, "doSummon", "", false); return spots.ContainsKey(c.uid) ? c : null;
        }
        /// <summary>How the text of the card says that the monster comes: 1 in attack, 2 in defence, 4 face-down in defence, 0 as the player likes.</summary>
        static int Lies(CardInst src)
        {
            int all = 0; foreach (var s in (src?.def.desc ?? "").ToLowerInvariant().Split('.')) { if (!s.Contains("summon")) continue; bool atk = s.Contains("attack position"), def = s.Contains("defense position") || s.Contains("defence position"); all |= atk && !def ? 1 : def && !atk ? s.Contains("face-down") ? 4 : 2 : 0; }
            return all == 1 || all == 2 || all == 4 ? all : 0;
        }
        /// <summary>What the cards are chosen for: the core says it just before.</summary>
        string Key(ulong why, List<CardInst> l, out string arg)
        {
            arg = ""; string op = why == 502 ? "Destroy" : why == 503 ? "Banish" : why == 504 || why == 574 ? "ToGrave" : why == 505 || why == 506 || why == 573 ? "ToHand" : why == 507 ? "ToDeck" : why == 508 || why == 509 ? "Summon" : why == 520 ? "Control" : why == 528 ? "PosChange" : why == 515 ? "FaceDown" : "";
            // what is chosen while a card is being activated is its target, unless it is paid out of the own hand, deck or graveyard
            if (targeting && op != "" && l != null && (op == "Summon" || op == "ToHand" || op == "ToDeck" || l.Any(c => c != null && (c.OnField || c.owner != chain[chain.Count - 1].player)))) { arg = op; return "target"; }
            switch (why)
            {
                case 500: case 531: return "doTribute"; case 501: return "doDiscard"; case 502: case 521: return "doDestroy"; case 503: return "doBanish"; case 504: case 574: return "doToGrave"; case 505: case 506: case 573: return "doToHand"; case 507: return "doToDeck"; case 508: case 509: return "doSummon";
                case 510: case 527: return "doSetCard"; case 511: case 512: return "material"; case 518: return "equip"; case 520: return "doControl"; case 526: return "doReveal"; case 528: return "doPosChange"; case 549: return "attack";
                case 0: case 551: case 555: case 560: case 568: case 577: return targeting ? "target" : "pick1"; default: arg = why.ToString(); return "text";
            }
        }

        // ------------------------------------------------------------------ the own turn
        class Row { public CardInst c; public Act act; public int type, index; public ulong desc; public bool direct; }
        List<Row> Rows(Reader r, Act act, int type, int kind)
        {
            // kind: 0 = place in four bytes, 1 = in one byte, 2 = an effect, 3 = an attack
            var l = new List<Row>(); int n = r.I(); for (int i = 0; i < n; i++) { uint code = r.U(); int p = Us(r.B()); var z = (Loc)r.B(); int s = kind == 1 || kind == 3 ? r.B() : r.I(); var x = new Row { c = At(p, z, s, code), act = act, type = type, index = i }; if (kind == 2) { x.desc = r.L(); r.B(); } if (kind == 3) x.direct = r.B() != 0; if (x.c != null) l.Add(x); }
            return l;
        }
        static readonly Choice nothing = new Choice();      // while a duel is only repeated nobody reads what there is to choose, only how much
        void Names(List<Row> all, Question q)
        {
            if (Skips) { foreach (var x in all) q.options.Add(nothing); return; }
            foreach (var x in all) { bool many = x.act == Act.Activate && all.Count(y => y.act == Act.Activate && y.c == x.c) > 1; q.options.Add(new Choice { uid = x.c.uid, act = x.act, text = many ? x.desc != 0 ? Line(x.desc) : (all.Where(y => y.c == x.c && y.act == Act.Activate).ToList().IndexOf(x) + 1).ToString() : "", n = x.act == Act.Activate ? Which(x.c, x.desc, !x.c.def.IsMonster && (x.c.loc == Loc.Hand || x.c.loc == Loc.Sp && !x.c.faceUp))?.index ?? 0 : 0 }); }
        }
        void Idle(int p, Reader r)
        {
            spots.Clear(); Held(); placing = came = null; doing = 0; startled = stirred = coming = by_ = false; attacker_ = null; damage = false; attacker = target = null;
            var l = Rows(r, Act.Summon, 0, 0); l.AddRange(Rows(r, Act.SpecialSummon, 1, 0)); var turnable = Rows(r, Act.ToAtk, 2, 1); foreach (var x in turnable) x.act = !x.c.faceUp ? Act.Flip : x.c.defPos ? Act.ToAtk : Act.ToDef; l.AddRange(turnable); l.AddRange(Rows(r, Act.SetMonster, 3, 0)); l.AddRange(Rows(r, Act.SetSpell, 4, 0)); l.AddRange(Rows(r, Act.Activate, 5, 2)); if (set.ride) l.RemoveAll(x => x.c.loc == Loc.Hand && x.c.def.Is(Sub.Field) && (x.act == Act.SetSpell || x.act == Act.Activate)); bool bp = r.B() != 0, ep = r.B() != 0;
            var q = new Question { player = p, kind = Ask.Idle, key = "idle" }; Names(l, q); if (script == null) for (int i = 0; i < l.Count; i++) if (l[i].c.loc == Loc.Hand && l[i].c.def.IsMonster && l[i].c.def.level > 4 && (l[i].act == Act.Summon || l[i].act == Act.SetMonster)) Tributes_(l[i], q.options[i]); else if (l[i].c.loc == Loc.Extra && l[i].act == Act.SpecialSummon) Materials_(l[i].c, q.options[i]);
            if (bp) q.options.Add(new Choice { act = Act.ToBattle }); if (ep) q.options.Add(new Choice { act = Act.EndTurn });
            int a = -1; while (a < 0) { var d = Decide(q); if (d.Length > 0) a = d[0]; } if (a >= l.Count) { Stir(); Reply(q.options[a].act == Act.ToBattle ? 6 : 7); return; }
            placing = l[a].c; doing = l[a].act; if (doing == Act.Activate) { activating = p; } Reply(l[a].index << 16 | l[a].type);
        }
        /// <summary>For a monster of the extra deck in the hand over the disk: "=uid,uid;uid,uid", every group of own monsters with which exactly this one can be summoned. The scripts of EDOPro decide that, the same check with which their cards ask for it.
        /// Empty if it comes in another way, or with cards that do not lie on the own field: then the rules ask as always.</summary>
        void Materials_(CardInst c, Choice o)
        {
            int s = Pile(c.owner, Loc.Extra).IndexOf(c), p = Pl(c.owner); if (s < 0) return;
            var a = core.Run($"local c=Duel.GetFieldCard({p},LOCATION_EXTRA,{s}) if c then local syn=c:IsType(TYPE_SYNCHRO) local con=c:GetMetatable().contactfus~=nil if syn or con then local ms={{}} for tc in aux.Next(Duel.GetMatchingGroup(Card.IsFaceup,{p},LOCATION_MZONE,0,nil)) do ms[#ms+1]=tc end local hit={{}} local out={{}} for n=1,#ms do for m=1,(1<<#ms)-1 do local g=Group.CreateGroup() local k=0 local t={{}} for i=1,#ms do if m&(1<<(i-1))~=0 then g:AddCard(ms[i]) k=k+1 t[#t+1]=ms[i]:GetSequence() end end if k==n then local more=false for _,h in ipairs(hit) do if m&h==h then more=true end end if not more then local ok if syn then ok=false for _,e in ipairs(duell_syn[c] or {{}}) do if not ok and e:GetCondition()(e,c,nil,g,n,n) then ok=true end end else ok=c:CheckFusionMaterial(g,nil,{p}|FUSPROC_CONTACTFUS) end if ok then hit[#hit+1]=m out[#out+1]=table.concat(t,',') end end end end end Debug.Message('='..table.concat(out,';')) end end").FirstOrDefault(x => x.StartsWith("="));
            if (a == null || a.Length < 2) return; var l = a.Substring(1).Split(';').Select(g => g.Split(',').Select(t => At(c.owner, Loc.Mon, int.Parse(t))).ToList()).Where(g => g.All(m => m != null)).ToList(); if (l.Count > 0) o.text = "=" + string.Join(";", l.Select(g => string.Join(",", g.Select(m => m.uid))));
        }
        /// <summary>For the hand over the disk: "needed,most|uid:worth,uid:worth", the own monsters that may be tributed for this card. Empty if the rules have to ask in another way.</summary>
        void Tributes_(Row x, Choice o)
        {
            var c = x.c; string own = x.act == Act.Summon ? "SUMMON" : "SET"; int s = Pile(c.owner, Loc.Hand).IndexOf(c);
            var a = core.Run($"local c=Duel.GetFieldCard({Pl(c.owner)},LOCATION_HAND,{s}) if c then local mi,ma=c:GetTributeRequirement() local free=c:IsHasEffect(EFFECT_{own}_PROC) and 1 or 0 local lim=c:IsHasEffect(EFFECT_LIMIT_{own}_PROC) and 1 or 0 local t={{}} for tc in aux.Next(Duel.GetTributeGroup(c)) do local w=1 local e=tc:IsHasEffect(EFFECT_DOUBLE_TRIBUTE) if e then local v=e:GetValue() if type(v)~='function' or v(e,c) then w=2 end end t[#t+1]=tc:GetControler()..':'..tc:GetSequence()..':'..w end Debug.Message(mi..'|'..ma..'|'..free..'|'..lim..'|'..table.concat(t,',')) end").FirstOrDefault()?.Split('|');
            if (a == null || a.Length < 5) return; int need = int.Parse(a[0]), full = c.def.level <= 6 ? 1 : 2; bool free = a[2] == "1"; o.n = free ? 0 : a[3] == "1" ? Math.Max(1, need) : need; if (a[3] == "1" || need == 0 && !free) return; if (need > 0) full = need;
            var l = new List<string>(); int sum = 0; foreach (var t in a[4].Split(',')) { var k = t.Split(':'); if (k.Length != 3) continue; int side = Us(int.Parse(k[0])); var m = At(side, Loc.Mon, int.Parse(k[1])); if (m == null) continue; if (side != c.owner) return; sum += int.Parse(k[2]); l.Add(m.uid + ":" + k[2]); }
            if (sum >= full) o.text = full + "," + (c.script.triple && l.Count >= 3 ? 3 : full) + "|" + string.Join(",", l);
        }

        // ------------------------------------------------------------------ battle
        CardInst attacker_, aim; bool aimed; readonly Dictionary<int, (List<CardInst> l, bool direct)> goals = new Dictionary<int, (List<CardInst>, bool)>();
        void Battle(int p, Reader r)
        {
            spots.Clear(); Held(); startled = stirred = coming = by_ = false; damage = false; attacker = target = null; placing = null; doing = 0; var l = Rows(r, Act.Activate, 0, 2); var hits = Rows(r, Act.Attack, 1, 3); bool m2 = r.B() != 0, ep = r.B() != 0; if (!Skips) Strengths();
            goals.Clear(); foreach (var x in hits) goals[x.c.uid] = script == null ? Goals(x.c) : (new List<CardInst>(), false); var q = new Question { player = p, kind = Ask.Battle, key = "battle" };
            foreach (var x in hits) { if (script != null) { q.options.Add(new Choice { uid = x.c.uid, act = Act.Attack }); continue; } var g = goals[x.c.uid]; var t = g.l.Select(c => c.uid.ToString()).ToList(); if (g.direct) t.Add("d"); q.options.Add(new Choice { uid = x.c.uid, act = Act.Attack, text = string.Join(",", t) }); }
            Names(l, q); if (m2 || ep) q.options.Add(new Choice { act = Act.ToMain2 });
            while (true)
            {
                var a = Decide(q); if (a.Length == 0) continue; int i = a[0]; if (i >= hits.Count + l.Count) { Reply(m2 ? 2 : 3); return; }
                if (i >= hits.Count) { var x = l[i - hits.Count]; placing = x.c; activating = p; Reply(x.index << 16); return; }
                attacker_ = hits[i].c; aimed = false; if (!Aim(attacker_, true)) continue; Reply(hits[i].index << 16 | 1); return;
            }
        }
        (List<CardInst>, bool) Goals(CardInst c)
        {
            var a = core.Run($"local c=Duel.GetFieldCard({Pl(c.ctrl)},LOCATION_MZONE,{c.seq}) if c then local g,d=c:GetAttackableTarget() local t={{}} for tc in aux.Next(g) do t[#t+1]=tc:GetControler()..':'..tc:GetSequence() end Debug.Message(tostring(d)..'|'..table.concat(t,',')) end").FirstOrDefault()?.Split('|'); var l = new List<CardInst>(); if (a == null || a.Length < 2) return (l, !P[1 - c.ctrl].Mons.Any());
            foreach (var t in a[1].Split(',')) { var k = t.Split(':'); if (k.Length == 2 && At(Us(int.Parse(k[0])), Loc.Mon, int.Parse(k[1])) is CardInst m) l.Add(m); } return (l, a[0] == "true");
        }
        /// <summary>Who is attacked, asked once for everything the core wants to know about it. False: the player backed out.</summary>
        bool Aim(CardInst c, bool cancel, List<CardInst> only = null)
        {
            var (l, direct) = only != null ? (only, false) : Goals(c); aim = null; if (l.Count == 0) { aimed = direct; return true; }
            var q = new Question { player = c.ctrl, kind = Ask.Cards, key = "attack", source = c.uid, cancel = cancel }; foreach (var t in l) q.options.Add(new Choice { uid = t.uid, act = Act.Pick }); if (direct) q.options.Add(new Choice { act = Act.Direct });
            var a = Decide(q); if (a.Length == 0) return false; aimed = true; aim = a[0] < l.Count ? l[a[0]] : null; return true;
        }
        /// <summary>What the virtual opponent has to know about the monsters before it attacks.</summary>
        void Strengths()
        {
            for (int p = 0; p < 2; p++) if (P[p].Mons.Any())
                    foreach (var s in core.Run($"for tc in aux.Next(Duel.GetFieldGroup({Pl(p)},LOCATION_MZONE,0)) do local function h(e) return tc:IsHasEffect(e) and '1' or '0' end Debug.Message(tc:GetSequence()..h(EFFECT_INDESTRUCTABLE_BATTLE)..h(EFFECT_PIERCE)..h(EFFECT_DIRECT_ATTACK)) end"))
                        if (s.Length == 4 && At(p, Loc.Mon, s[0] - '0') is CardInst c) { c.flags = 0; foreach (var (i, op) in new[] { (1, SOp.NoBattleDestroy), (2, SOp.Pierce), (3, SOp.Direct) }) if (s[i] == '1') c.flags |= 1UL << (int)op; }
        }

        // ------------------------------------------------------------------ answers to the other player
        static readonly Dictionary<uint, bool> anytime = new Dictionary<uint, bool>();
        /// <summary>A card that may be played at any time, not only at a certain event.</summary>
        bool Anytime(CardInst c) { lock (anytime) { if (!anytime.TryGetValue(c.code, out bool b)) { var k = data.cards.TryGetValue(c.code, out var d) && !data.scripts.ContainsKey("c" + c.code + ".lua") ? d.alias : c.code; anytime[c.code] = b = data.scripts.TryGetValue("c" + k + ".lua", out var s) && Encoding.UTF8.GetString(s) is string t && (t.Contains("EVENT_FREE_CHAIN") || t.Contains("EFFECT_TYPE_IGNITION")); } return b; } }
        void Chain(int p, Reader r)
        {
            int special = r.B(); bool forced = r.B() != 0; r.U(); timing = r.U(); var l = new List<Row>(); int n = r.I(); for (int i = 0; i < n; i++) { uint code = r.U(); var c = At(Loc_(r), code); var x = new Row { c = c, act = Act.Activate, index = i, desc = r.L() }; r.B(); if (c != null) l.Add(x); }
            void Go(Row x) { activating = p; placing = x.c; Reply(x.index); }
            // several effects that have to begin: the player says in which order
            if (forced && l.Count > 0) { var kinds = l.GroupBy(x => (x.c.def.id, x.desc)).Select(g => g.First()).ToList(); Go(kinds[kinds.Count == 1 ? 0 : Option(p, "first", kinds.Select(x => kinds.Count(y => y.c.def.id == x.c.def.id) > 1 && x.desc != 0 ? Line(x.desc) : "card:" + x.c.def.id).ToList())]); return; }
            // the own monster has just come and could use its effect at once: that is a plain yes or no about this monster, and yes begins the effect. "later" = it can also be used afterwards, in the main phase
            if (special > 0 && special != 0x7f && chain.Count == 0 && !damage && startled && came != null && came.ctrl == p && l.Any(x => x.c == came))
            {
                var own = l.Where(x => x.c == came).ToList(); var w = new Question { player = p, kind = Ask.Chain, key = "trigger", arg = "later", cancel = true, source = came.uid }; Names(own, w); w.options.Add(new Choice { act = Act.Pass });
                var b = Decide(w); if (b.Length > 0 && b[0] < own.Count) { Go(own[b[0]]); return; } l.RemoveAll(x => x.c == came); special = special > own.Count || l.Any(x => !Anytime(x.c)) ? 1 : 0;
            }
            // as in EDOPro: the core counts what fits this moment, and only then the player is asked, no more and no less. Everything else runs on at once
            bool other = chain.Count > 0 && chain[chain.Count - 1].player != p, ask = l.Count > 0 && special > 0, trigger = ask && (special == 0x7f || chain.Count == 0 && l.All(x => x.c.def.IsMonster && !Anytime(x.c)));
            // who wants more holds the key for it (EDOPro: "chain when available"), and that is also possible with nothing to play
            if (!ask && (l.Count > 0 || other || p != active && stirred && !coming && chain.Count == 0)) ask = Raised(p);
            if (p != active && chain.Count == 0 && !coming) startled = stirred = false; if (!ask) { Reply(-1); return; }
            var q = new Question { player = p, kind = Ask.Chain, key = trigger ? "trigger" : l.Count == 0 ? "hold" : "respond", cancel = true, source = trigger ? -1 : chain.Count > 0 ? chain[chain.Count - 1].card.uid : (attacker ?? came)?.uid ?? -1 }; Names(l, q); q.options.Add(new Choice { act = Act.Pass });
            var a = Decide(q); if (a.Length == 0 || a[0] >= l.Count) Reply(-1); else Go(l[a[0]]);
        }

        // ------------------------------------------------------------------ single questions
        byte[] Position(byte[] m)
        {
            var r = new Reader(m); int p = Us(r.B()); uint code = r.U(); int can = r.B(); var c = placing != null && Same(placing, code) ? placing : cards.Where(x => Same(x, code) && x.loc != Loc.None).OrderBy(x => !spots.ContainsKey(x.uid)).ThenBy(x => x.OnField).ThenBy(x => x.owner != p).FirstOrDefault() ?? Now; var l = new[] { 1, 2, 4, 8 }.Where(b => (can & b) != 0).ToList(); int a;
            if (l.Count == 1) a = l[0]; else if (l.Count == 2 && can == 5) a = YesNo(p, "defense", c) ? 4 : 1; else if (can == 9) a = YesNo(p, "faceup", c) ? 1 : 8; else a = l[Option(p, "defense", l.Select(b => "pos." + b).ToList(), c)]; return BitConverter.GetBytes(a);
        }
        void Options(int p, Reader r, ulong why)
        {
            int n = r.B(); var l = new List<ulong>(); for (int i = 0; i < n; i++) l.Add(r.L()); if (n == 1) { Reply(0); return; } var src = Now ?? placing;
            if ((doing == Act.Summon || doing == Act.SetMonster) && chain.Count == 0 && placing != null && (l.Contains(1) || l.Contains(0)))
            {
                // a monster that may come in different ways: with its tributes, without any, or with three
                int full = placing.def.level <= 4 ? 0 : placing.def.level <= 6 ? 1 : 2; var t = l.Select(d => d <= 1 ? full : Ways(Text(d).ToLowerInvariant())).ToList(); if (!t.Contains(-1) && t.Distinct().Count() == n) { Reply(Option(p, "tributes", t.Select(x => x.ToString()).ToList(), placing)); return; }
            }
            choosing = null; var modes = src?.script.effects.FirstOrDefault(e => e.modes != null)?.modes; if (modes != null && modes.Count > 0 && l.All(d => d >> 20 != 0)) choosing = modes.Count == n ? modes : l.Select(d => modes.OrderByDescending(x => Alike(Text(d), x.text)).First()).ToList();
            if (l.All(d => d == 60 || d == 61)) { Reply(Option(p, "coin", l.Select(d => d == 60 ? "heads" : "tails").ToList(), src)); return; }
            int a; try { a = Option(p, "effect", l.Select(Line).ToList(), src); } finally { choosing = null; } Reply(a);
        }
        static int Ways(string s) => s.Contains("without") || s.Contains("no tribute") ? 0 : s.Contains("3") || s.Contains("three") ? 3 : -1;
        string Text(ulong d) => data.Text(d, false);

        void Sum(int p, Reader r, ulong why)
        {
            bool least = r.B() != 0; int goal = r.I(), min = r.I(), max = r.I(); List<(CardInst c, int a, int b)> Read() { var k = new List<(CardInst, int, int)>(); int n = r.I(); for (int i = 0; i < n; i++) { uint code = r.U(); var c = At(Loc_(r), code); uint v = r.U(); k.Add((c, (int)(v & 0xffff), (int)(v >> 16))); } return k; }
            var must = Read(); var l = Read(); var got = new List<int>();
            bool Reach(int from, List<int> have)
            {
                var sums = new HashSet<int> { 0 }; int low = int.MaxValue; foreach (var x in must.Concat(have.Select(i => l[i]))) { var next = new HashSet<int>(); foreach (int s in sums) { next.Add(s + x.a); if (x.b > 0) next.Add(s + x.b); } sums = next; low = Math.Min(low, x.b > 0 ? Math.Min(x.a, x.b) : x.a); }
                if (least ? sums.Any(s => s >= goal && s - low < goal) : sums.Contains(goal) && have.Count >= min && have.Count <= Math.Max(max, 1)) return true; if (sums.Min() >= goal || !least && have.Count >= Math.Max(max, 1)) return false; for (int i = from; i < l.Count; i++) if (!have.Contains(i)) { have.Add(i); bool ok = Reach(i + 1, have); have.RemoveAt(have.Count - 1); if (ok) return true; } return false;
            }
            bool Full() => Reach(l.Count, got);
            while (!Full())
            {
                var can = Enumerable.Range(0, l.Count).Where(i => !got.Contains(i) && Reach(0, got.Append(i).ToList())).ToList(); if (can.Count == 0) break; var a = Cards(p, can.Select(i => l[i].c).ToList(), 1, 1, Key(why, null, out string arg), arg, false); got.Add(can[a.Length > 0 ? a[0] : 0]);
            }
            Take(got);
        }

        /// <summary>A card name is declared: everything this player has already seen can be named.</summary>
        void Name(int p, Reader r)
        {
            int n = r.B(); var op = new List<ulong>(); for (int i = 0; i < n; i++) op.Add(r.L()); uint Real(uint c) => data.cards.TryGetValue(c, out var d) && d.alias != 0 ? d.alias : c;
            var seen = cards.Where(c => !c.def.Is(Sub.Token) && c.code != 0 && (c.owner == p || c.loc == Loc.Grave || c.loc == Loc.Banish && c.faceUp || c.OnField && c.faceUp)).OrderBy(c => c.owner == p).Select(c => c.trueDef ?? c.def).GroupBy(d => d.id).Select(g => g.First()).Where(d => Fits(op, Real(data.Code(d.id, set.goat)))).ToList();
            if (seen.Count == 0) seen = pool.byId.Values.Where(d => data.Code(d.id, set.goat) != 0 && Fits(op, Real(data.Code(d.id, set.goat)))).Take(20).ToList(); if (seen.Count == 0) { Reply(0); return; }
            int a = seen.Count == 1 ? 0 : Option(p, "cardname", seen.Select(d => "card:" + d.id).ToList(), Now); Reply((int)Real(data.Code(seen[a].id, set.goat)));
        }
        /// <summary>The small calculator of the core that says which names are allowed.</summary>
        bool Fits(List<ulong> op, uint code)
        {
            if (!data.cards.TryGetValue(code, out var c)) return false; var s = new Stack<long>(); long Pop() => s.Count > 0 ? s.Pop() : 0;
            foreach (ulong o in op)
            {
                if (o >> 62 == 0) { s.Push((long)o); continue; } long a, b;
                switch (o >> 32 & 0xfff)
                {
                    case 0: b = Pop(); a = Pop(); s.Push(a + b); break; case 1: b = Pop(); a = Pop(); s.Push(a - b); break; case 2: b = Pop(); a = Pop(); s.Push(a * b); break; case 3: b = Pop(); a = Pop(); s.Push(b == 0 ? 0 : a / b); break;
                    case 4: b = Pop(); a = Pop(); s.Push(a != 0 && b != 0 ? 1 : 0); break; case 5: b = Pop(); a = Pop(); s.Push(a != 0 || b != 0 ? 1 : 0); break; case 6: s.Push(-Pop()); break; case 7: s.Push(Pop() == 0 ? 1 : 0); break;
                    case 8: b = Pop(); a = Pop(); s.Push(a & b); break; case 9: b = Pop(); a = Pop(); s.Push(a | b); break; case 0x10: s.Push(~Pop()); break; case 0x11: b = Pop(); a = Pop(); s.Push(a ^ b); break; case 0x14: case 0x15: break;
                    case 0x100: s.Push(Pop() == code ? 1 : 0); break; case 0x101: { long k = Pop(); s.Push(c.sets.Any(x => (x & 0xfff) == (k & 0xfff) && (x & k & 0xf000) == (k & 0xf000)) ? 1 : 0); break; }
                    case 0x102: s.Push((c.type & Pop()) != 0 ? 1 : 0); break; case 0x103: s.Push(((long)c.race & Pop()) != 0 ? 1 : 0); break; case 0x104: s.Push((c.attribute & Pop()) != 0 ? 1 : 0); break; case 0x105: s.Push(code); break; case 0x107: s.Push(c.type); break; case 0x108: s.Push((long)c.race); break; case 0x109: s.Push(c.attribute); break; default: s.Push(0); break;
                }
            }
            return (c.type & 0x4000) == 0 && (s.Count == 0 || s.Peek() != 0);
        }
    }
}
