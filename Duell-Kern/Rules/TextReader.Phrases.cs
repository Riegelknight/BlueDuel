using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Duell.Rules
{
    public partial class TextReader
    {
        static readonly string[] Attrs = { "dark", "light", "earth", "water", "fire", "wind", "divine" };
        static readonly string[] Races = { "sea serpent", "beast-warrior", "winged beast", "divine-beast", "warrior", "machine", "fiend", "spellcaster", "dragon", "fairy", "beast", "insect", "aqua", "zombie", "rock", "reptile", "pyro", "plant", "thunder", "fish", "dinosaur", "psychic" };
        static readonly (string, Sub)[] Subs =
        {
            ("non-tuner", Duell.Rules.Sub.NonTuner), ("non-effect", Duell.Rules.Sub.NonEffect), ("normal", Duell.Rules.Sub.Normal), ("effect", Duell.Rules.Sub.Effect), ("fusion", Duell.Rules.Sub.Fusion), ("synchro", Duell.Rules.Sub.Synchro), ("ritual", Duell.Rules.Sub.Ritual), ("tuner", Duell.Rules.Sub.Tuner),
            ("gemini", Duell.Rules.Sub.Gemini), ("union", Duell.Rules.Sub.Union), ("spirit", Duell.Rules.Sub.Spirit), ("toon", Duell.Rules.Sub.Toon), ("flip", Duell.Rules.Sub.Flip), ("continuous", Duell.Rules.Sub.Continuous), ("equip", Duell.Rules.Sub.Equip), ("field", Duell.Rules.Sub.Field), ("quick-play", Duell.Rules.Sub.Quick), ("counter", Duell.Rules.Sub.Counter)
        };

        // ------------------------------------------------------------------ "1 face-up Level 4 or lower DARK monster you control"
        Filter Np(string t)
        {
            var f = new Filter(); t = t.Trim().TrimEnd(',').Trim(); Match x; bool plural = false, counted = false;
            // behind the noun
            for (bool go = true; go;)
            {
                go = false;
                bool E(string p) { x = Rx("(?:^|,? )" + p + "$").Match(t); if (!x.Success) return false; t = t.Substring(0, x.Index).Trim().TrimEnd(','); return go = true; }
                if (E(@"(?:except|other than|excluding) (?:1 |any )?((?:§\d+§(?:,? (?:and|or) |, )?)+)(?: monsters?| cards?)?")) { foreach (Match y in Rx(@"§(\d+)§").Matches(x.Value)) f.except.Add(nm[int.Parse(y.Groups[1].Value)]); }
                else if (E("(?:except|other than|excluding) (?:this card|this 1|itself)")) f.other = true;
                else if (E(@"(?:with|whose|that has|that have|that has 1|each with) (?:1 |an )?(?:original )?(atk|def|level)s?(?: is| of| are)? (?:equal to )?(\d+)(?: or (less|lower|below|more|higher|above))?") || E(@"with (?:1 )?()(\d+) or (less|more|lower|higher) (?:original )?(atk|def)") || E(@"with ()(\d+)() (atk|def)"))
                {
                    int n = int.Parse(x.Groups[2].Value); string c = x.Groups[3].Value, w = x.Groups[1].Value != "" ? x.Groups[1].Value : x.Groups[4].Value; bool less = c == "less" || c == "lower" || c == "below", more = c == "more" || c == "higher" || c == "above";
                    if (w == "atk") { if (!more) f.atkMax = n; if (!less) f.atkMin = n; } else if (w == "def") { if (!more) f.defMax = n; if (!less) f.defMin = n; } else { if (!more) f.lvMax = n; if (!less) f.lvMin = n; }
                }
                else if (E(@"with (?:the word )?(§\d+§) in (?:its|their) (?:card )?names?") || E(@"(?:that includes?|whose name includes|with) (§\d+§) in (?:its|the|their) (?:card )?name")) f.groups.Add(Name(x.Groups[1].Value));
                else if (E("with (?:different|the different) names?") || E("of different names")) f.distinct = true;
                else if (E("with the highest (?:original )?atk")) f.highestAtk = true;
                else if (E("with the same level")) f.levelAsPrev = true;
                else if (E("with less atk than (?:that monster|it)")) f.belowEvent = true;
                else if (E("with (?:less|lower) def than this card's atk")) f.belowSelf = true;
                else if (E("with atk less than or equal to the amount paid")) f.belowStake = true;
                else if (E("that was destroyed by battle")) f.battleDead = true;
                else if (E("that attacked(?: this turn)?")) f.attackedNow = true;
                else if (E("that can hold 1 (spell counter)")) f.holds = x.Groups[1].Value;
                else if (E(@"with 1 level up to (\d+) higher than it")) f.lvPlus = int.Parse(x.Groups[1].Value);
                else if (E("with atk equal to the total atk of all (.+?) on the field")) { var af = Np("all " + x.Groups[1].Value + " on the field"); if (af == null) return null; af.faceUp = true; f.atkIs = new Num { k = 1, of = NumOf.SumAtk, f = af }; }
                else if (E("of (?:that|the declared) race")) f.ofRace = true;
                else if (E(@"whose total levels equal (\d+) or more")) { f.levelSum = int.Parse(x.Groups[1].Value); f.min = 1; f.max = 99; counted = true; }
                else if (E(@"with (?:1 |any )?(.+? counter)s?(?: on (?:it|them))?")) f.counter = x.Groups[1].Value;
                else if (E("(?:in|from) your spell(?:/| & )trap zones?")) { f.who = Who.Me; f.loc |= Loc.Sp; }
                else if (E("with the lowest (?:original )?atk")) f.lowestAtk = true;
                else if (E("with the highest (?:original )?def")) f.highestDef = true;
                else if (E("with the lowest (?:original )?def")) f.lowestDef = true;
                else if (E("your opponent controls|on your opponent's field")) { f.who = Who.Opp; f.loc |= Loc.Field; }
                else if (E("you(?: currently)? control|on your field|on the field you control")) { f.who = Who.Me; f.loc |= Loc.Field; }
                else if (E("(?:that is |that are )?(?:currently )?(?:on|from) (?:the|either player's) field")) f.loc |= Loc.Field;
                else if (E(@"(?:that is |that are )?(?:in|from|among|of|between) (?:your )?((?:hand|deck|gy|extra deck|main deck|field|side of the field|banished cards?|own gy)(?:(?:,? (?:or|and)|,)(?: from)?(?: in)? (?:your )?(?:hand|deck|gy|extra deck|field|side of the field))*)")) { if (x.Value.Contains("your") || x.Value.Contains("own") || !x.Value.Contains("the gy")) f.who = Who.Me; f.loc |= Locs(x.Groups[1].Value); }
                else if (E(@"(?:in|from) (?:your opponent's|their) (hand|deck|gy|extra deck)")) { f.who = Who.Opp; f.loc |= Locs(x.Groups[1].Value); }
                else if (E(@"(?:in|from) (?:either|either player's|any|both|both players'|1 player's|the) gys?")) f.loc |= Loc.Grave;
                else if (E("(?:in|from) your hand or either gy")) { f.loc |= Loc.Hand | Loc.Grave; f.ownHand = true; }
                else if (E(@"(?:in|from) either player's hand")) f.loc |= Loc.Hand;
                else if (E("on the field/gy")) f.loc |= Loc.Field | Loc.Grave;
                else if (E("(?:that is|that are|that were) banished|which is banished")) f.loc |= Loc.Banish;
                else if (E("in (attack|defense) position")) f.def = x.Groups[1].Value == "defense";
                else if (E("that was normal summoned|that was normal summoned this turn")) f.normalSummoned = true;
                else if (E("that was special summoned")) f.specialSummoned = true;
                else if (E("equipped (?:to|with) this card")) f.equippedToSelf = true;
            }
            t = " " + t + " ";
            bool B(string p) { x = Rx("^ ?" + p + " ").Match(t); if (!x.Success) return false; t = " " + t.Substring(x.Length).TrimStart(); return true; }
            bool noun = false;
            for (int guard = 0; guard < 14 && t.Trim() != ""; guard++)
            {
                if (!counted && B(@"up to (\d+)")) { f.min = 1; f.max = int.Parse(x.Groups[1].Value); counted = true; }
                else if (!counted && B(@"(\d+) or more")) { f.min = int.Parse(x.Groups[1].Value); f.max = 99; counted = true; }
                else if (!counted && B(@"(?:exactly )?(\d+)")) { f.min = f.max = int.Parse(x.Groups[1].Value); counted = true; }
                else if (!counted && B("(?:all|every|each)(?: of)?(?: the)?")) { f.all = true; counted = true; }
                else if (!counted && B("any number of")) { f.min = 1; f.max = 99; counted = true; }
                else if (!counted && B("(?:both|the|any)")) counted = true;
                else if (B("of your opponent's")) f.who = Who.Opp;
                else if (B("(?:of )?your opponent's")) f.who = Who.Opp;
                else if (B("(?:of )?your")) f.who = Who.Me;
                else if (B("other")) f.other = true;
                else if (B("(?:random|randomly)")) f.random = true;
                else if (B("face-up")) f.faceUp = true;
                else if (B("(?:face-down|set)")) f.faceUp = false;
                else if (B("(attack|defense) position")) f.def = x.Groups[1].Value == "defense";
                else if (B("attacking")) f.attacking = true;
                else if (B("banished")) f.loc = Loc.Banish;
                else if (B("special summoned")) f.specialSummoned = true;
                else if (B(@"levels? (\d+) or (?:lower|below|less)")) f.lvMax = int.Parse(x.Groups[1].Value);
                else if (B(@"levels? (\d+) or (?:higher|above|more)")) f.lvMin = int.Parse(x.Groups[1].Value);
                else if (B(@"levels? (\d+)(?: or (?:level )?(\d+))?")) { f.lvMin = int.Parse(x.Groups[1].Value); f.lvMax = x.Groups[2].Success ? int.Parse(x.Groups[2].Value) : f.lvMin; }
                else if (B(@"((?:non-)?(?:dark|light|earth|water|fire|wind|divine)(?:(?:, and/or|, or|, and| or| and|,|/) ?(?:non-)?(?:dark|light|earth|water|fire|wind|divine))*)(?: attribute)?")) foreach (Match y in Rx(@"(non-)?(dark|light|earth|water|fire|wind|divine)").Matches(x.Groups[1].Value)) (y.Groups[1].Success ? f.notAttrs : f.attrs).Add(y.Groups[2].Value.ToUpperInvariant());
                else if (B("((?:non-)?(?:" + string.Join("|", Races) + ")(?:(?:, or|, and| or| and|,|/) ?(?:" + string.Join("|", Races) + "))*)")) foreach (Match y in Rx("(non-)?(" + string.Join("|", Races) + ")").Matches(x.Groups[1].Value)) (y.Groups[1].Success ? f.notRaces : f.races).Add(y.Groups[2].Value);
                else if (B(@"((?:§\d+§)(?:(?:,? (?:or|and|or 1) |, |/)(?:§\d+§))*)(?: (?:tokens?))"))
                { f.need |= Duell.Rules.Sub.Token; f.kind = CT.Monster; noun = true; foreach (Match y in Rx(@"§\d+§").Matches(x.Value)) f.names.Add(Name(y.Value) + " Token"); }
                else if (B(@"((?:§\d+§)(?:(?:,? (?:or|and|or 1) |, |/)(?:§\d+§))*)"))
                {
                    var names = Rx(@"§\d+§").Matches(x.Groups[1].Value).Cast<Match>().Select(y => Name(y.Value)).ToList();
                    if (t.Trim() == "") { f.names.AddRange(names); noun = true; }
                    else if (names.Count == 1 && pool.IsCardName(names[0]) && !Rx("monsters|cards").IsMatch(t)) f.names.AddRange(names);
                    else f.groups.AddRange(names);
                }
                else if (B("(monsters?|creatures?)")) { f.kind |= CT.Monster; noun = true; plural = x.Groups[1].Value.EndsWith("s"); if (t.Trim().StartsWith("or ") || t.Trim().StartsWith("card")) { B("cards?"); } }
                else if (B("(?:spell/trap)(?: cards?)?")) { f.kind |= CT.SpellTrap; noun = true; }
                else if (B("spells?(?: cards?)?")) { f.kind |= CT.Spell; noun = true; }
                else if (B("traps?(?: cards?)?")) { f.kind |= CT.Trap; noun = true; }
                else if (B("cards?")) { noun = true; }
                else if (B("tokens?")) { f.need |= Duell.Rules.Sub.Token; f.kind = CT.Monster; noun = true; }
                else
                {
                    bool hit = false;
                    foreach (var (w, q) in Subs) if (B(w)) { f.need |= q; hit = true; if (q >= Duell.Rules.Sub.Continuous && q <= Duell.Rules.Sub.Counter && !Rx("^ ?(?:spell|trap)").IsMatch(t) && f.kind == 0) f.kind = CT.SpellTrap; break; }
                    if (!hit) return null;
                }
            }
            if (!noun && (f.need & (Duell.Rules.Sub.Tuner)) != 0) { noun = true; f.kind = CT.Monster; }
            if (!noun) return null;
            if (!counted && !f.all) { if (plural) f.all = true; else if (f.names.Count > 0 || f.groups.Count > 0) { } }
            if (f.kind == CT.Monster && (f.loc & Loc.Field) != 0) f.loc = f.loc & ~Loc.Sp | Loc.Mon;
            else if ((f.kind & CT.Monster) == 0 && f.kind != 0 && (f.loc & Loc.Field) != 0) f.loc = f.loc & ~Loc.Mon | Loc.Sp;
            return f;
        }
        string Name(string tok) => nm[int.Parse(tok.Trim('§'))];
        static Loc Locs(string t)
        {
            Loc l = 0;
            if (Rx("extra deck").IsMatch(t)) { l |= Loc.Extra; t = t.Replace("extra deck", ""); }
            if (t.Contains("hand")) l |= Loc.Hand; if (t.Contains("deck")) l |= Loc.Deck; if (t.Contains("gy")) l |= Loc.Grave; if (t.Contains("field")) l |= Loc.Field; if (t.Contains("banish")) l |= Loc.Banish;
            return l;
        }

        bool S(string t, out Sel sel)
        {
            t = t.Trim(); sel = null;
            switch (t)
            {
                case "this card": case "this face-up card": case "this monster": case "this card you control": case "this card from the field": sel = Sel.Self; return true;
                case "this card from your hand": case "this card in your hand": sel = Sel.Self; fromHint = Loc.Hand; return true;
                case "this card from your gy": case "this card in your gy": case "this card from the gy": sel = Sel.Self; fromHint = Loc.Grave; return true;
                case "this card from your hand or field": case "this card from your hand or your field": sel = Sel.Self; fromHint = Loc.Hand | Loc.Field; return true;
                case "it": case "that card": case "that monster": case "the monster": case "them": case "that target": case "those targets": case "the target": case "the targets": case "those monsters": case "those cards": case "the targeted monster": case "the targeted card": case "the targeted monsters": case "the targeted cards":
                case "the special summoned monster": case "the summoned monster": case "the drawn card": case "the added card": case "that spell/trap": case "that spell": case "that trap": case "the card": case "that opponent's monster": case "these cards": case "these monsters": case "the destroyed monster":
                    sel = Sel.Of(t.Contains("target") && it != SelKind.Targets && (doing != null && doing.targets.Count > 0 || cur != null && cur.targets.Count > 0) ? SelKind.Targets : it); return true;
                case "the equipped monster": case "equipped monster": sel = Sel.Of(SelKind.Equipped); return true;
                case "the attacking monster": case "that attacking monster": case "the attacking monster your opponent controls": sel = Sel.Of(SelKind.Attacker); return true;
                case "this face-up card from the field": case "this card on the field": sel = Sel.Self; return true;
                case "the opposing monster": case "the monster it is battling": case "the monster your opponent controls it is battling": sel = Sel.Of(SelKind.FoeBattler); return true;
                case "the attack target": case "the attacked monster": sel = Sel.Of(SelKind.Attacked); return true;
                case "the monster that destroyed this card": case "the monster that destroyed it": case "the monster that attacked this card": case "the monster it battled": case "the monster this card battled": case "the monster that battled this card": case "the opponent's monster": sel = Sel.Of(SelKind.Battled); return true;
            }
            var f = Np(t); if (f == null) return false; sel = Sel.From(f); return true;
        }

        bool N(string t, out Num n)
        {
            t = Sub(t.Trim(), " +", " "); n = null; Match x;
            if (t == "equal to the difference between both players' lp") { n = new Num { k = 1, of = NumOf.LpDiff }; return true; }
            if ((x = Rx("^(?:equal to )?(?:the )?(?:total|combined) atk of (.+)$").Match(t)).Success) { var f = Np(x.Groups[1].Value); if (f == null) return false; f.all = true; n = new Num { k = 1, of = NumOf.SumAtk, f = f }; return true; }
            if ((x = Rx(@"^(\d+)(?: damage)? for each of your standby phases that have passed.*$").Match(t)).Success) { n = new Num { k = int.Parse(x.Groups[1].Value), of = NumOf.Standbys }; return true; }
            if ((x = Rx(@"^(\d+)(?: damage)? for each (.+?) and for each (.+)$").Match(t)).Success) { Filter f = Np("1 " + x.Groups[2].Value), g = Np("1 " + x.Groups[3].Value); if (f == null || g == null) return false; f.all = g.all = true; n = new Num { k = int.Parse(x.Groups[1].Value), of = NumOf.Count, f = f, f2 = g }; return true; }
            if ((x = Rx(@"^(\d+)(?: atk| damage)? for each .+? counter removed$").Match(t)).Success) { n = new Num { k = int.Parse(x.Groups[1].Value), of = NumOf.PrevCount }; return true; }
            if ((x = Rx(@"^(\d+)$").Match(t)).Success) { n = int.Parse(t); return true; }
            if ((x = Rx(@"^(\d+)(?: lp| damage| atk| def| atk/def)? (?:for each|for every|x the number of|times the number of|multiplied by the number of) (.+)$").Match(t)).Success || (x = Rx(@"^(?:equal to )?the number of (.+) x (\d+)$").Match(t)).Success)
            {
                bool rev = t.Contains("number of") && !char.IsDigit(t[0]); int k = int.Parse(x.Groups[rev ? 2 : 1].Value); string what = x.Groups[rev ? 1 : 2].Value;
                if (Rx("^(?:cards?|monsters?|spell/trap|spells?|traps?|1) (?:destroyed|discarded|sent|banished|returned|tributed|drawn)|^(?:card|monster) (?:you )?(?:sent|discarded|tributed)").IsMatch(what)) { n = new Num { k = k, of = NumOf.PrevCount }; return true; }
                var y = Rx(@"^(.+? counter)s?(?: on (?:this card|it))?$").Match(what); if (y.Success) { n = new Num { k = k, of = NumOf.Counters, counter = y.Groups[1].Value, sel = Sel.Self }; return true; }
                var f = Np("1 " + Sub(what, "^1 ", "")); if (f == null) return false; f.all = true; n = new Num { k = k, of = NumOf.Count, f = f }; return true;
            }
            if ((x = Rx(@"^(?:equal to )?(half (?:of )?)?(?:the )?(its|(?:the )?.+?'s|the combined|their combined) (original )?(atk|def|level)(?: on the field)?(?: x (\d+))?$").Match(t)).Success || (x = Rx(@"^(?:equal to )?(half (?:of )?)?the (?:(original) )?()(atk|def|level) of (.+)$").Match(t)).Success)
            {
                bool of = t.Contains(" of ") && Rx("(atk|def|level) of ").IsMatch(t); string w = of ? x.Groups[5].Value : x.Groups[2].Value.EndsWith("'s") ? x.Groups[2].Value.Substring(0, x.Groups[2].Value.Length - 2) : "it"; bool orig = x.Value.Contains("original");
                if (!S(w, out var sel) || sel.kind == SelKind.Choose || sel.kind == SelKind.Every) return false;
                string st = x.Groups[4].Value; int k = !of && x.Groups[5].Success && x.Groups[5].Value != "" ? int.Parse(x.Groups[5].Value) : 1;
                n = new Num { k = k, div = x.Groups[1].Success && x.Groups[1].Value != "" ? 2 : 1, sel = sel, of = st == "level" ? NumOf.Level : st == "atk" ? orig ? NumOf.OrigAtk : NumOf.Atk : orig ? NumOf.OrigDef : NumOf.Def }; return true;
            }
            if (Rx("^(?:equal to )?(?:the )?(?:battle )?damage (?:you took|inflicted)$").IsMatch(t)) { n = new Num { k = 1, of = NumOf.Damage }; return true; }
            return false;
        }

        // ------------------------------------------------------------------ what happens
        bool Clauses(string t, List<Step> o, Effect e, bool cost)
        {
            t = t.Trim().Trim(',').Trim(); if (t == "") return true; doing = e;
            int n0 = o.Count, t0 = e.targets.Count; var it0 = it;
            t = Sub(t, "^(?:then,? |also,? |and |but |after that,? |next,? )+", "");
            bool need = false; var y = Rx(@"^(?:if you do|if so),? ").Match(t); if (y.Success) { need = true; t = t.Substring(y.Length); }
            bool opt = false; if (t.StartsWith("you can ")) { opt = true; t = t.Substring(8); }
            var iff = Rx(@"^if (?:it|that card|that monster|that target|the discarded card) (?:was|is) (1 [^,]+), (.+)$").Match(t); if (!iff.Success) { var post = Rx(@"^(.+?),? if (?:it|that card|that monster) (?:was|is) (1 [^,;]+)$").Match(t); if (post.Success && !post.Groups[1].Value.Contains(", ")) iff = Rx("^if it is (1 [^,]+), (.+)$").Match("if it is " + post.Groups[2].Value + ", " + post.Groups[1].Value); }
            if (iff.Success) { var pf = Np(iff.Groups[1].Value); if (pf != null && Clauses(iff.Groups[2].Value, o, e, cost)) { for (int i = n0; i < o.Count; i++) o[i].ifPrev = pf; Mark(o, n0, need, opt); return true; } Undo(); return false; }
            var ifn = Rx(@"^if the result is ([\d, or]+?), ([a-z].+)$").Match(t); if (ifn.Success) { if (Clauses(ifn.Groups[2].Value, o, e, cost)) { var l = Rx(@"\d").Matches(ifn.Groups[1].Value).Cast<Match>().Select(q => int.Parse(q.Value)).ToList(); for (int i = n0; i < o.Count; i++) o[i].ifCount = l; return true; } Undo(); return false; }
            if (Clause(t, o, e, cost)) { Mark(o, n0, need, opt); return true; }
            Undo();
            foreach (Match x in Rx(@",? and if you do(?: so)?,? (?:also )?|,? then,? |,? also,? |;,? |, and |, but | and |, ").Matches(t))
            {
                if (x.Index == 0) continue;
                string a = t.Substring(0, x.Index), b = t.Substring(x.Index + x.Length);
                if (!Clause(a, o, e, cost)) { Undo(); continue; }
                Mark(o, n0, need, opt); int n1 = o.Count;
                if (Clauses(b, o, e, cost)) { if (x.Value.Contains("if you do") && o.Count > n1) o[n1].needPrev = true; return true; }
                Undo();
            }
            return false;
            void Undo() { o.RemoveRange(n0, o.Count - n0); e.targets.RemoveRange(t0, e.targets.Count - t0); it = it0; }
        }
        static void Mark(List<Step> o, int from, bool need, bool opt) { if (o.Count > from) { o[from].needPrev |= need; o[from].optional |= opt; } }

        bool Clause(string t, List<Step> o, Effect e, bool cost)
        {
            Sel a; Num n; Filter f; var u = Until.Forever; t = t.Trim();
            t = Sub(t, @"^(add|special summon|return) (.+?)( (?:to your hand|in \w+ position|to the hand)), except (§\d+§|this card)$", "$1 $2, except $4$3"); t = Sub(t, "^its (?:original )?(atk/def|atk|def|level) (becomes?|is) ", "it's $1 becomes ");
            Match x = Rx(@"^(until end phase|this turn|for the rest of this turn),? (.+)$").Match(t); if (x.Success && !x.Groups[2].Value.Contains("cannot")) { u = Until.EndOfTurn; t = x.Groups[2].Value; }
            x = Rx(@",? (?:until end phase|this turn|until your next standby phase|during the damage step(?: only)?|during damage calculation(?: only)?|for the rest of this turn|until the end of your opponent's next turn|until (?:the end|end phase) of your next turn)$").Match(t);
            string whole = t; if (x.Success) { u = x.Value.Contains("opponent's next") ? Until.EndOfOppTurn : x.Value.Contains("your next turn") ? Until.EndOfNextTurn : x.Value.Contains("standby") ? Until.NextStandby : x.Value.Contains("damage") ? Until.DamageStep : Until.EndOfTurn; t = t.Substring(0, x.Index); }
            bool Do(Op op, Sel sel = null, Num k = null, Who who = Who.Me) { o.Add(new Step { op = op, sel = sel ?? new Sel(), n = k ?? 0, who = who, until = u }); return true; }
            bool Moved(Op op, string np) { if (!S(np, out a)) return false; Do(op, a); if (a.kind == SelKind.Choose || a.kind == SelKind.Every) it = SelKind.Prev; return true; }

            if (R(t, @"(?:during the end phase(?: of this turn)?,? |at the end of (?:this|the) turn,? )?(destroy|banish|return) (it|that monster|the summoned monster|that target|them|those monsters)( to the hand)?(?: during the end phase(?: of (?:this|the) turn)?| at the end of (?:the|this) turn)?") && Rx("end").IsMatch(t))
            { var k = G(1); if (!S(G(2), out a)) return false; o.Add(new Step { op = Op.AtEnd, sel = a, later = new List<Step> { new Step { op = k == "destroy" ? Op.Destroy : k == "banish" ? Op.Banish : Op.ToHand, sel = Sel.Prev } } }); return true; }
            if (R(t, "target (?:that monster|that attacking monster|the attacking monster|that card|it)")) { if (it != SelKind.Event && it != SelKind.Attacker || e.trig == null) return false; e.targets.Add(t.Contains("attacking") || it == SelKind.Attacker ? new Filter { attacking = true, loc = Loc.Mon } : new Filter { isEvent = true, loc = Loc.Field }); it = SelKind.Targets; return true; }
            if (R(t, "carry out (§\\d+§)")) { Do(Op.Code); o[o.Count - 1].text = Name(G(1)); it = SelKind.Prev; return true; }
            if (R(t, @"toss 1 coin (\d) times,? and destroy (?:that target|it) if at least (\d) of the results are heads")) { string k = "coins " + G(1) + " " + G(2); Do(Op.Code); o[o.Count - 1].text = k; return true; }
            if (R(t, @"draw (\d) (?:additional )?cards? for each (.+)")) { int k = int.Parse(G(1)); f = Np("1 " + G(2)); if (f == null) return false; f.all = true; return Do(Op.Draw, null, new Num { k = k, of = NumOf.Count, f = f }); }
            if (R(t, "roll 1 die")) return Do(Op.Die);
            if (R(t, "declare 1 race")) return Do(Op.DeclareRace);
            if (R(t, "negate the next attack(?: from 1 monster your opponent controls)?")) return Do(Op.NegateNext);
            if (R(t, "neither player can activate or set spell/trap")) return Do(Op.ColdWave);
            if (R(t, "negate all (?:other )?trap(?: effects)? on the field") && u == Until.EndOfTurn) return Do(Op.TrapStun);
            if (R(t, "special summon this card(?: in (attack|defense) position)? as <mon(\\d+)>(?: in (attack|defense) position)?")) { string ps = G(1) + G(3); int k = int.Parse(G(2)); Do(Op.TrapMonster); o[o.Count - 1].token = tokens[k]; o[o.Count - 1].defPos = ps == "defense"; o[o.Count - 1].atkPos = ps == "attack"; return true; }
            if (R(t, "place (.+), face-up in your spell(?: & |/)trap zone as 1 continuous spell")) { if (!Moved(Op.PlaceSpell, G(1))) return false; return true; }
            if (R(t, "treat it as if it was special summoned by the effect of .+")) { if (o.Count == 0 || o[o.Count - 1].op != Op.Summon) return false; o[o.Count - 1].text = "asPrev"; return true; }
            if (R(t, "remove all (.+? counter)s? (?:on|from) the field")) { string c = G(1); Do(Op.ClearCounters); o[o.Count - 1].counter = c; return true; }
            if (R(t, @"tribute this card with (\d+) (.+? counter)s? on it")) { int k = int.Parse(G(1)); string c = G(2); Do(Op.RemoveCounter, Sel.Self, k); o[o.Count - 1].counter = c; return Do(Op.Tribute, Sel.Self); }
            if (R(t, @"send up to (\d+) cards top to the gy")) return Do(Op.Mill, null, new Num { k = int.Parse(G(1)), of = NumOf.UpTo });
            if (R(t, @"destroy (.+?),? up to the number of (.+)")) { string g2 = G(2); f = Np(G(1)); var cnt = Np(g2); if (f == null || cnt == null) return false; cnt.all = true; f.all = false; f.min = 1; f.maxNum = new Num { k = 1, of = NumOf.Count, f = cnt }; Do(Op.Destroy, new Sel { kind = SelKind.Choose, f = f }); return true; }
            if (R(t, @"banish all cards with its name from both decks")) { Do(Op.Code); o[o.Count - 1].text = "copies"; return true; }
            if (R(t, @"return (.+?) to the gy")) return Moved(Op.ToGrave, G(1));
            if (R(t, @"inflict damage to both players (equal to .+)")) { if (!N(G(1), out n)) return false; return Do(Op.Damage, null, n, Who.Both); }
            if (R(t, @"each player draws the same number of cards they discarded")) return Do(Op.Draw, null, new Num { k = 1, of = NumOf.PerPlayer }, Who.Both);
            if (R(t, @"discard 1 card from your opponent's hand|discard 1 (.*?) ?in it|return 1 (.+?) in it to the deck")) { bool back = t.StartsWith("return"); f = Np("1 " + (G(1) + G(2) == "" ? "card" : G(1) + G(2))); if (f == null) return false; f.loc = Loc.Hand; f.who = Who.Opp; return Do(back ? Op.ToDeck : Op.ToGrave, Sel.From(f)); }
            if (R(t, @"(.+?)'s level becomes the same as that target's")) return S(G(1), out a) && Do(Op.SetLevel, a, new Num { k = 1, of = NumOf.Level, sel = Sel.Targets });
            if (R(t, @"normal summon 1 additional (.+? )?monster(?: this turn)?")) { string w = G(1).Trim(); Do(Op.ExtraNormal); if (w != "") { f = Np("1 " + w + " monster"); if (f == null) return false; o[o.Count - 1].f = f; } return true; }
            if (R(t, "target the same number of (.+)")) { f = Np("1 " + G(1)); if (f == null || f.loc == 0) return false; f.countPrev = true; e.targets.Add(f); it = SelKind.Targets; return true; }
            if (R(t, "target (.+)")) { string g = G(1); if (g == "it") return false; f = Np(g); if (f != null && f.loc == 0 && !f.all) f.loc = f.kind == CT.Monster ? Loc.Mon : f.kind != 0 ? Loc.Sp : Loc.Field; if (f == null || f.all) return false; if (f.loc == 0) { if (f.attacking) f.loc = Loc.Mon; else return false; } if ((f.loc & (Loc.Deck | Loc.Hand | Loc.Extra)) != 0) return Pick(f); e.targets.Add(f); it = SelKind.Targets; return true; }
            bool Pick(Filter p) { o.Add(new Step { op = Op.Search, sel = Sel.From(p), text = "target" }); it = SelKind.Prev; return true; }
            // destroy, banish, send, return
            var db = Rx("^destroy (.+?), and if you do, banish (?:it|them|that target|those targets)$").Match(t); if (db.Success) { if (!Moved(Op.Destroy, Sub(db.Groups[1].Value, "^(that monster|those monsters) with .+$", "$1"))) return false; o[o.Count - 1].text = "banish"; return true; }
            if (R(t, @"return both (.+) and this card to the hand|banish both (.+) and this card")) { bool ban = t.StartsWith("banish"); if (!S(Sub(G(1) + G(2), "^(?:the|1) monster your opponent controls$", "that monster"), out a)) return false; Do(ban ? Op.Banish : Op.ToHand, a); return Do(ban ? Op.Banish : Op.ToHand, Sel.Self); }
            if (R(t, "your opponent cannot (?:declare 1? ?attack|attack)")) return Do(Op.NoAttackThisTurn, null, null, Who.Opp);
            if (R(t, "you take no battle damage(?: from .+)?|any battle damage you (?:would )?take becomes 0")) { Do(Op.NoDamageThisTurn); o[o.Count - 1].noDamageBattle = t.EndsWith("from that battle"); return true; }
            if (R(t, "monsters you control cannot be destroyed by battle|your monsters cannot be destroyed by battle")) return Do(Op.ShieldAll);
            if (R(t, "(?:but )?banish it when it leaves the field")) return Do(Op.MarkBanish, Sel.Prev);
            if (R(t, @"skip your next (\d+) draw phases")) return Do(Op.SkipDraws, null, int.Parse(G(1)));
            if (R(t, @"your opponent (?:gains?|they gain) (\d+) lp|they gain (\d+) lp")) return Do(Op.Heal, null, int.Parse(G(1) + G(2)), Who.Opp);
            if (R(t, "destroy (?:that monster|those monsters) with .+")) return Do(Op.Destroy, Sel.Of(it));
            if (R(t, "destroy (.+)")) return Moved(Op.Destroy, G(1));
            if (R(t, "(.+) (?:is|are) destroyed")) return Moved(Op.Destroy, G(1));
            if (R(t, "banish (?:both )?(.+)")) { string g = G(1); if (g.Contains("top ")) return R(g, @"top (\d+)(?: cards?)? (?:of|from) your deck") && Do(Op.MillBanish, null, int.Parse(G(1))); return Moved(Op.Banish, g); }
            if (R(t, @"send top (\d+)(?: cards?)? (?:of|from) (your|your opponent's|each player's|their) deck to (?:the|your|their) gy|your opponent sends top (\d+) cards? of their deck to the gy")) return Do(Op.Mill, null, int.Parse(G(1) + G(3)), G(2) == "your" ? Who.Me : G(2).StartsWith("each") ? Who.Both : Who.Opp);
            if (R(t, @"send (.+) to (?:the|your|their) gy")) return Moved(Op.ToGrave, G(1));
            if (R(t, @"(.+) (?:is|are) sent to the gy")) return Moved(Op.ToGrave, G(1));
            if (R(t, @"tribute (.+)")) { string g = G(1); f = Np(g); if (f != null && f.loc == 0) { f.loc = Loc.Mon; f.who = Who.Me; Do(Op.Tribute, Sel.From(f)); it = SelKind.Prev; return true; } return Moved(Op.Tribute, g); }
            if (R(t, @"(?:return|add) (.+?) (?:to|into) (?:the|your|their) hand")) return Moved(Op.ToHand, G(1));
            if (R(t, @"add (.+) to your hand from (.+)")) { string g = G(1) + " from " + G(2); return Moved(Op.ToHand, g); }
            if (R(t, @"(.+) (?:returns|is returned|are returned) to the hand")) return Moved(Op.ToHand, G(1));
            if (R(t, @"(?:return|place|put) (.+?) (?:to|on|on the|at the|to the|at) (top|bottom) of (?:the|your|their|its owner's|the owner's) deck")) return Moved(G(2) == "top" ? Op.ToDeckTop : Op.ToDeckBottom, G(1));
            if (R(t, @"(?:return|shuffle) (.+?) (?:to|into) (?:the|your|their|the main|the extra|your extra) decks?")) return Moved(Op.ToDeck, G(1));
            if (R(t, @"shuffle (?:your|the|their) deck|your deck is (?:then )?shuffled")) return Do(Op.Shuffle);
            // hand
            if (R(t, @"discard (?:your entire hand|all cards in your hand)")) return Do(Op.DiscardHand);
            if (R(t, @"discard this card(?: from your hand)?(?: to the gy| from your hand to the gy)?")) { fromHint = Loc.Hand; return Do(Op.Discard, Sel.Self); }
            if (R(t, @"discard (\d+) random cards?(?: from your hand)?(?: to the gy)?|(?:randomly )?discard (\d+) cards? randomly(?: from your hand)?")) return Do(Op.DiscardRandom, null, int.Parse(G(1) + G(2)));
            if (R(t, @"(?:your opponent )?(?:must )?discards? (\d+) (?:random cards?|cards? randomly|cards? at random)(?: from (?:their|your opponent's) hand)?(?: to the gy)?|discard (\d+) random cards? from your opponent's hand|make your opponent discard (\d+) (?:random cards?|cards? randomly)|randomly discard (\d+) cards? from your opponent's hand|your opponent (?:randomly )?discards (\d+) (?:random cards?|cards? randomly)(?: from their hand)?")) return Do(Op.DiscardRandom, null, int.Parse(G(1) + G(2) + G(3) + G(4) + G(5)), Who.Opp);
            if (R(t, @"your opponent (?:must )?(?:discards?|sends?) (\d+) cards?(?: from their hand)?(?: to (?:the|their) gy)?")) return Do(Op.Discard, null, int.Parse(G(1)), Who.Opp);
            if (R(t, @"(?:both players|each player) (?:must )?discards? (\d+) cards?(?: from their hands?)?")) return Do(Op.Discard, null, int.Parse(G(1)), Who.Both);
            if (R(t, @"(?:both players|each player) (?:must )?(?:discards?) (?:their entire hands?|all cards in their hands?|as many cards as possible from their hands?)")) return Do(Op.DiscardHand, null, null, Who.Both);
            if (R(t, @"discard (.+?)(?: from your hand)?(?: to the gy)?")) { f = Np(G(1)); if (f == null) return false; f.loc = Loc.Hand; f.who = Who.Me; Do(Op.Discard, Sel.From(f)); it = SelKind.Prev; return true; }
            if (R(t, @"(?:you )?draw (\d+) cards?(?: from your deck)?")) { Do(Op.Draw, null, int.Parse(G(1))); it = SelKind.Prev; return true; }
            if (R(t, @"your opponent draws (\d+) cards?(?: from their deck)?")) return Do(Op.Draw, null, int.Parse(G(1)), Who.Opp);
            if (R(t, @"(?:both players|each player) (?:must )?draws? (\d+) cards?(?: from their decks?)?")) return Do(Op.Draw, null, int.Parse(G(1)), Who.Both);
            if (R(t, @"draw cards? equal to the number of cards? (?:you )?\w+")) return Do(Op.Draw, null, new Num { k = 1, of = NumOf.PrevCount });
            if (R(t, @"look at your opponent's hand")) return Do(Op.LookHand);
            if (R(t, @"reveal (.+)")) return Moved(Op.Reveal, G(1));
            // life points
            if (R(t, @"take damage (equal to .+)")) { if (!N(G(1), out n)) return false; return Do(Op.Damage, null, n, Who.Me); }
            if (R(t, @"(?:inflict|your opponent takes?) (.+?)(?: points)? damage(?: to your opponent)?(.*)")) { string tail = G(2).Trim(); if (!N((G(1) + " " + tail).Trim(), out n)) return false; return Do(Op.Damage, null, n, Who.Opp); }
            if (R(t, @"inflict damage to your opponent (equal to .+)|your opponent takes damage (equal to .+)")) { if (!N(G(1) + G(2), out n)) return false; return Do(Op.Damage, null, n, Who.Opp); }
            if (R(t, @"inflict (\d+) damage to both players|both players take (\d+) damage")) return Do(Op.Damage, null, int.Parse(G(1) + G(2)), Who.Both);
            if (R(t, @"(?:you )?take (\d+) damage|inflict (\d+) damage to (?:you|yourself)")) return Do(Op.Damage, null, int.Parse(G(1) + G(2)), Who.Me);
            if (R(t, @"the turn player takes (\d+) damage|inflict (\d+) damage to the turn player")) return Do(Op.Damage, null, int.Parse(G(1) + G(2)), Who.Turn);
            if (R(t, @"(?:you )?gain (.+?) lp(.*)|(?:you )?gain lp (equal to .+)|increase your lp by (?:an amount )?(equal to .+|the .+)")) { if (!N((G(1) + " " + G(2) + G(3) + G(4)).Trim(), out n)) return false; return Do(Op.Heal, null, n); }
            if (R(t, @"your opponent gains (\d+) lp")) return Do(Op.Heal, null, int.Parse(G(1)), Who.Opp);
            if (R(t, @"(?:you )?(?:must )?pays? (\d+) lp")) return Do(Op.PayLp, null, int.Parse(G(1)));
            if (R(t, @"(?:you )?pays? half (?:of )?your lp")) return Do(Op.PayHalf);
            // summons
            if (R(t, @"(?:you )?(?:can )?special summon (.+)"))
            {
                string g = G(1); var st = new Step { op = Op.Summon, until = u }; bool banLeave = false;
                for (bool go = true; go;)
                {
                    go = false; var z = Rx(@",? (?:in (?:face-up )?(attack|defense|face-down defense) position|in either battle position|(to your field)|(to your opponent's (?:side of the )?field)|(ignoring (?:the|its|all) summoning conditions?)|(but its effects? (?:is|are) negated)|(, but negate its effects)|(but it cannot attack)|(but banish it when it leaves the field))$").Match(g); if (z.Success && z.Groups[8].Success) { g = g.Substring(0, z.Index); banLeave = true; go = true; continue; }
                    if (!z.Success || z.Groups[7].Success) break;
                    go = true; g = g.Substring(0, z.Index); string p = z.Groups[1].Value; if (p == "attack") st.atkPos = true; else if (p == "defense") st.defPos = true; else if (p != "") st.faceDown = true;
                    if (z.Groups[3].Success) st.who = Who.Opp; if (z.Groups[4].Success) st.ignoreConditions = true; if (z.Groups[5].Success || z.Groups[6].Success) st.negated = true;
                }
                var tk = Rx(@"^(up to )?(\d+) <tok(\d+)>$").Match(g);
                if (tk.Success) { st.op = Op.Token; st.n = int.Parse(tk.Groups[2].Value); st.token = tokens[int.Parse(tk.Groups[3].Value)]; o.Add(st); it = SelKind.Prev; return true; }
                if (!S(g, out a)) return false; st.sel = a;
                if (a.f != null && a.f.loc == 0) return false;
                o.Add(st); it = SelKind.Prev; if (banLeave) Do(Op.MarkBanish, Sel.Prev); return true;
            }
            var fu = Rx(@"^fusion summon 1 (.*?)fusion monster(?: from your extra deck)?(?:,? (?:using|by) (?:(banishing) )?(?:monsters|(?:the )?fusion materials?|fusion material monsters|the fusion material monsters)(?: listed on it|mentioned on it)?(?: from)?(?: either)? ?(?:from )?(?:your|the) (hand|field|side of the field|gy)(?:(?:,| or|, or)(?: from)?(?: your)? (hand|field|side of the field|gy))*(?: as (?:fusion )?materials?)?)?$").Match(t);
            if (fu.Success)
            {
                string w = fu.Groups[1].Value.Trim(); Filter ff = null; if (w != "") { ff = Np("1 " + w + " fusion monster"); if (ff == null) return false; } string src = t.Contains("using") ? t.Substring(t.IndexOf("using")) : t.Contains(" by ") ? t.Substring(t.IndexOf(" by ")) : "hand field"; var lo = Locs(src.Replace("extra deck", "").Replace("deck", ""));
                o.Add(new Step { op = Op.FusionSummon, f = ff, text = fu.Groups[2].Success ? "banish" : "", sel = new Sel { f = new Filter { loc = lo & Loc.Field } } }); o[o.Count - 1].sel.f.loc = (lo & ~Loc.Field) | ((lo & Loc.Field) != 0 ? Loc.Mon : 0); it = SelKind.Prev; return true;
            }
            if (R(t, @"(.+) (?:is|are) special summoned")) return S(G(1), out a) && a.kind != SelKind.Every && Do(Op.Summon, a);
            if (R(t, @"(?:you can )?normal summon 1 (?:additional|extra) monster(?: in addition to your normal summon)?")) return Do(Op.ExtraNormal, null, 1);
            // positions
            if (R(t, @"change (?:the battle position of (.+)|(.+?)'s battle position|(.+?)'s? (?:battle )?positions?)")) return S(G(1) + G(2) + G(3), out a) && Do(Op.PosChange, a);
            if (R(t, @"change (.+?) (?:from .+? position )?to (?:face-up )?(attack|defense|face-down defense) position") || R(t, @"(.+?) (?:is|are) changed to (?:face-up )?(attack|defense|face-down defense) position")) return S(G(1), out a) && Do(G(2) == "attack" ? Op.ToAtk : G(2) == "defense" ? Op.ToDef : Op.FaceDown, a);
            if (R(t, @"flip (.+?) (?:into |to |in )?face-down defense position|flip (.+?) face-down")) return S(G(1) + G(2), out a) && Do(Op.FaceDown, a);
            if (R(t, @"flip (.+?) (?:into |to |in )?(attack|defense) position|flip (.+?) face-up")) { bool df = G(2) == "defense"; if (!S(G(1) + G(3), out a)) return false; Do(Op.FaceUp, a); o[o.Count - 1].defPos = df; return true; }
            if (R(t, @"take control of (.+)")) return S(G(1), out a) && Do(Op.Control, a);
            if (R(t, @"give control of (.+?) to your opponent")) return S(G(1), out a) && Do(Op.GiveControl, a);
            // ATK and DEF
            if (R(t, @"(?:the )?(atk/def|atk|def) of (.+?) (?:is )?(increased|decreased|reduced) by (.+)|(?:increase|decrease) the (atk/def|atk|def) of (.+?) by (.+)|(?:increase|decrease) (.+?)'s? (atk/def|atk|def) by (.+)"))
            { bool minus = t.Contains("decrease") || t.Contains("reduce"); string st = G(1) + G(5) + G(9), w = G(2) + G(6) + G(8), am = G(4) + G(7) + G(10); if (w == "it") w = "it"; if (!S(w, out a) || !N(am, out n)) return false; if (minus) n.k = -n.k; return Stat(st, a, n); }
            if (R(t, @"(.+?) (gains?|loses?) (.+?) (atk/def|atk|def)(?: and (?:def|(\d+) def))?((?: for each| x the number of| equal to) .+)?"))
            {
                bool minus = G(2).StartsWith("lose"); string w = G(1), st = G(4), am = G(3), tail = G(6), second = G(5); bool both = t.Contains("atk and def") || st == "atk/def";
                if (!S(w, out a)) return false; if (!N((am + tail).Trim(), out n)) return false; if (minus) n.k = -n.k;
                if (second != "") { Stat("atk", a, n); return Stat("def", a, minus ? -int.Parse(second) : int.Parse(second)); }
                return Stat(both ? "atk/def" : st, a, n);
            }
            if (R(t, @"(.+?) gains? (atk/def|atk|def) (equal to .+)")) { string w = G(1), st = G(2), am = G(3); return S(w, out a) && N(am, out n) && Stat(st, a, n); }
            if (R(t, @"(?:the )?(atk|def|atk/def) of (.+?) (?:becomes?|is) (.+)|(.+?)'s (atk|def|atk/def) (?:becomes?|become|is) (.+)")) { string st = G(1) + G(5), w = G(2) + G(4), am = G(3) + G(6); if (am.StartsWith("half its original atk")) return S(w, out a) && Do(Op.SetAtk, a, new Num { k = 1, div = 2, of = NumOf.OrigAtk, sel = a }); if (am.StartsWith("halved") || am.StartsWith("half its current") || am == "half") { if (!S(w, out a)) return false; Do(Op.HalfAtk, a); o[o.Count - 1].both = st == "atk/def"; return true; } if (am.StartsWith("double")) return S(w, out a) && Do(Op.DoubleAtk, a); if (!S(w, out a) || !N(am, out n)) return false; if (st != "def") Do(Op.SetAtk, a, n); if (st != "atk") Do(Op.SetDef, a, n); return true; }
            if (R(t, @"increase this card's level by (\d+)|increase the level of this card by (\d+)")) { int k = int.Parse(G(1) + G(2)); u = Until.WhileFaceUp; Do(Op.SetLevel, Sel.Self, k); o[o.Count - 1].text = "add"; return true; }
            if (R(t, @"halve (?:the atk of (.+)|(.+?)'s? atk)")) return S(G(1) + G(2), out a) && Do(Op.HalfAtk, a);
            if (R(t, @"double (?:the atk of (.+)|(.+?)'s? atk)")) return S(G(1) + G(2), out a) && Do(Op.DoubleAtk, a);
            if (R(t, @"(?:switch|swap) (?:the )?(?:original )?atk/def of (.+)")) return S(G(1), out a) && Do(Op.SwapStats, a);
            bool Stat(string st, Sel w, Num k) { if (u == Until.Forever) u = Until.WhileFaceUp; if (st != "def") Do(Op.Atk, w, k); if (st != "atk") Do(Op.Def, w, k); return true; }
            // negate
            if (R(t, @"negate (?:the |its |that )?(?:activation|summon or activation|activation or summon|(?:special )?summon|activation (?:of|and effect of) .+)(?: or the summon)?")) return Do(Op.NegateActivation);
            if (R(t, @"negate (?:that|the|its) effects?|negate the effects? of that card")) { return it == SelKind.Link ? Do(Op.NegateEffect) : S("it", out a) && Do(Op.NegateCardEffects, a); }
            if (R(t, @"negate (?:the|that|its) attack|negate the attack of (?:that|the attacking|1 attacking) monster|negate 1 monster's attack")) return Do(Op.NegateAttack);
            if (R(t, @"negate the (?:effects|effect) of (.+)|negate (.+?)'s? effects?|the effects? of (.+?) (?:is|are) negated|its effects? (?:is|are) negated")) return S(G(1) + G(2) + G(3) == "" ? "it" : G(1) + G(2) + G(3), out a) && Do(Op.NegateCardEffects, a);
            if (R(t, @"end the battle phase|the battle phase ends")) return Do(Op.EndBattle);
            if (!d.IsMonster && R(t, "equip (.+?) with this card")) return S(G(1), out a) && Do(Op.Equip, a);
            if (R(t, @"equip (.+?) (?:to|with) (?:this card|it)(?: as 1 equip spell)?")) { if (!S(G(1), out a) || a.kind == SelKind.Self) return false; Do(Op.Equip, a); o[o.Count - 1].text = "toSelf"; return true; }
            if (R(t, @"equip this card to (.+)|equip it with this card")) return S(G(1) == "" ? "it" : G(1), out a) && Do(Op.Equip, a);
            // counters
            if (R(t, @"(?:place|put) (\d+) ((?:.+? )?counters?) on (.+)")) { int k = int.Parse(G(1)); string c = Sub(G(2), "s$", ""); if (!S(G(3), out a)) return false; Do(Op.AddCounter, a, k); o[o.Count - 1].counter = c; return true; }
            if (R(t, @"remove (\d+) (.+? counters?) from (this card|it|your side of the field|anywhere on the field|the field|your field|1 monster your opponent controls)")) { int k = int.Parse(G(1)); string c = Sub(G(2), "s$", ""), w = G(3); Do(Op.RemoveCounter, w == "this card" || w == "it" ? Sel.Self : Sel.From(new Filter { loc = Loc.Field, who = w.StartsWith("your") ? Who.Me : w.StartsWith("1") ? Who.Opp : Who.Any, all = true }), k); o[o.Count - 1].counter = c; return true; }
            // granted until end of turn
            var gr = u == Until.Forever ? Until.WhileFaceUp : u;
            bool Give(SOp g, Sel w) { o.Add(new Step { op = Op.Grant, sel = w, grant = g, until = gr }); return true; }
            t = whole; if (x.Success) t = whole.Substring(0, x.Index);
            if (R(t, @"(.+?) can(?:not| not) (?:attack|declare 1? ?attack)")) return S(G(1), out a) && Give(SOp.CannotAttack, a);
            if (R(t, @"(.+?) cannot change (?:its|their) battle positions?")) return S(G(1), out a) && Give(SOp.NoPosChange, a);
            if (R(t, @"(.+?) cannot attack (?:your opponent )?directly")) return S(G(1), out a) && Give(SOp.CannotDirect, a);
            if (R(t, @"(.+?) can(?:not| not) be destroyed by battle(?: or by card effect| or card effect)?")) { if (!S(G(1), out a)) return false; Give(SOp.NoBattleDestroy, a); if (t.Contains("effect")) Give(SOp.NoEffectDestroy, a); return true; }
            if (R(t, @"(.+?) can attack directly")) return S(G(1), out a) && Give(SOp.Direct, a);
            if (R(t, @"(.+?) can (?:attack twice|make (?:1 )?second attack|attack once again|attack twice during (?:each|the same|this) battle phase|make (?:1 |up to )?2 attacks)(?: (?:during (?:each|the same|this) battle phase|in (?:a|1) row))?")) return S(G(1), out a) && Give(SOp.Twice, a);
            if (R(t, @"(?:if )?(.+?) attacks? 1? ?defense position monsters?, inflict piercing|(.+?) inflicts? piercing")) return S(G(1) + G(2), out a) && Give(SOp.Pierce, a);
            if (R(t, @"skip your (next )?draw phase|skip the draw phase of your next turn")) return Do(Op.SkipDraw);
            if (R(t, @"skip your (next )?battle phase|you cannot conduct your battle phase(?: this turn)?|you skip your battle phase this turn")) return Do(Op.SkipBattle);
            if (R(t, @"set (.+?)(?: (?:on|to) (?:the|your) field| in your spell & trap zone| directly)?")) { if (!S(G(1), out a) || a.kind == SelKind.Self) return false; if (a.f != null && (a.f.kind & CT.Monster) != 0) return false; Do(Op.SetCard, a); it = SelKind.Prev; return true; }
            return false;
        }

        // ------------------------------------------------------------------ rules about the card itself
        bool Rules(string t)
        {
            if (R(t, @"must (?:first )?be special summoned from your hand to your opponent's field by tributing (\d) monsters? your opponent controls")) { s.onlyBy = s.noNormal = true; s.procs.Add(new Proc { foeTributes = int.Parse(G(1)) }); return true; }
            if (R(t, @"(?:this card )?must (?:first )?be special summoned from your hand (?:by|while) (?:having|controlling|you have|you control) (.+?)(?:,? and cannot be special summoned by other ways)?")) { string w = G(1); var o = new List<Cond>(); if (!Conds((Rx("control").IsMatch(t.Substring(0, t.IndexOf(w, StringComparison.Ordinal))) ? "you control " : "you have ") + w, o)) return false; var ex = Rx("exactly (\\d+)").Match(w); if (ex.Success) o[0].max = int.Parse(ex.Groups[1].Value); s.onlyBy = s.noNormal = true; var pr = new Proc(); pr.conds.AddRange(o); s.procs.Add(pr); return true; }
            if (Rx(@"^(?:cannot be|this card cannot be|must (?:first )?be|this card can(?:not)? (?:only )?be|this monster can)").IsMatch(t))
            {
                if (R(t, "(?:this card )?cannot be normal summon/set")) { s.noNormal = true; return true; }
                if (R(t, "(?:this card )?cannot be (?:normal summoned|normal summon/set) or special summoned")) { s.noNormal = s.noSpecial = true; return true; }
                if (R(t, "(?:this card )?cannot be special summoned")) { s.noSpecial = true; return true; }
                if (R(t, "(?:this card )?cannot be special summoned from the gy")) return false;
                if (R(t, @"must (?:first )?be special summoned (?:from your )?extra deck by sending the above cards from either field to the gy")) return Linked(t);
                if (R(t, @"must be (?:fusion|synchro|ritual) summoned(?:,? and cannot be special summoned by other ways)?|cannot be special summoned except by (?:fusion|synchro) summon|this card cannot be special summoned except by (?:fusion|synchro) summon")) { s.onlyBy = true; return true; }
                if (R(t, @"must (?:first )?be special summoned (?:from your )?extra deck by (shuffling|banishing|returning|sending) the above cards you control(?: (?:in|in)?to the (?:deck|gy))?") || R(t, @"must first be special summoned from your extra deck by (shuffling|banishing) the above cards you control(?: into the deck)?")) { s.onlyBy = true; s.procs.Add(new Proc { from = Loc.Extra, materials = true, banishMaterials = G(1) == "banishing", deckMaterials = G(1) != "banishing" }); return true; }
                if (R(t, @"(?:this card )?(?:cannot be special summoned except (?:with|by the effect of)|must (?:first )?be special summoned (?:with|by)|can only be special summoned (?:with|by)(?: the effect of)?|cannot be special summoned except by the effect of) (§\d+§)(?:,? and cannot be special summoned by other ways)?")) { s.noNormal |= !d.InExtra; s.onlyBy = true; return true; }
                if (R(t, @"(?:this (?:card|monster) )?(?:can|cannot be special summoned except|can only be) (?:only be )?(?:ritual summoned|ritual summoned)? ?with (?:the ritual spell,? )?(§\d+§)")) { s.onlyBy = true; return true; }
                if (R(t, @"(?:this card )?(?:cannot be (?:normal summoned/set|normal summon/set)\.? )?must (?:first )?be special summoned from your hand by (.+?)(?:,? and cannot be special summoned by other ways)?|(?:this card )?(?:cannot|can only) be special summoned (?:except )?by (.+)|must (?:first )?be special summoned by (.+?)(?:,? and cannot be special summoned by other ways)?")) return ProcBy(G(1) + G(2) + G(3), true, Loc.Hand);
                if (R(t, @"this card can only be tribute summoned by tributing (.+)|this card can only be normal summoned by tributing (.+)")) return false;
            }
            if (R(t, @"you can special summon this card (from your hand|from your gy|from your hand or gy|)(?: in (?:attack|defense) position)? ?by (.+)|you can special summon this card by (.+?) (from your hand)")) { var l = G(1).Contains("gy") ? Loc.Grave | (G(1).Contains("hand") ? Loc.Hand : 0) : Loc.Hand; return ProcBy(G(2) + G(3), false, l); }
            if (R(t, @"(?:if|when) (.+?), you can special summon this card(?: \(?from your hand\)?)?(?: in (?:attack|defense) position)?|you can special summon this card(?: from your hand)? if (.+)")) { var p = new Proc(); if (!Conds(G(1) + G(2), p.conds)) return false; s.procs.Add(p); return true; }
            if (R(t, @"you can special summon this card from your hand")) { s.procs.Add(new Proc()); return true; }
            if (R(t, @"you can (?:only )?ritual summon this card with (§\d+§)|this (?:card|monster) can only be ritual summoned with the ritual spell,? (§\d+§)|this card can only be ritual summoned with (§\d+§)")) { s.onlyBy = true; return true; }
            if (R(t, @"this card is used to ritual summon (§\d+§|any (.*?) ?ritual monster)|(?:this card )?(?:can be used to )?ritual summon (§\d+§)")) { s.ritualOf.Add(G(1).StartsWith("§") ? Name(G(1)) : G(3) != "" ? Name(G(3)) : "*"); return true; }
            if (R(t, @"you must (?:also )?(?:tribute|offer) monsters?(?: from your hand or field| from the field or your hand| from your field or hand| from your hand or the field)? whose total (?:levels?|level stars?) (exactly )?equal (?:(\d+) or more|the level of .+?)(?: as 1 tribute)?(?: from .+)?") && s.ritualOf.Count > 0) { s.ritualExact = G(1) != ""; return true; }
            if (R(t, @"equip only to (.+)|you can only equip this card to (.+)|this card can only be equipped to (.+)")) { s.equipTo = Np(G(1) + G(2) + G(3)); if (s.equipTo == null) return false; s.equipTo.loc = Loc.Mon; s.equipTo.all = false; s.equipTo.min = s.equipTo.max = 1; return true; }
            var win = Rx(@"^(?:if|when) you have (§\d+§.*?)(?: in addition to this card|, and this card)?(?: all)? in your hand,? you (?:automatically )?win the duel$|^(?:if|when) you have (§\d+§.*?),? in addition to this card,? in your hand, you win the duel$").Match(t);
            if (win.Success) { foreach (Match y in Rx("§\\d+§").Matches(t)) s.winWith.Add(Name(y.Value)); s.winWith.Add(d.name); return true; }
            if (R(t, @"any card sent to the gy is banished instead|all cards sent to the gy are banished instead")) { s.statics.Add(new Static { op = SOp.BanishInstead, everywhere = true }); return true; }
            if (R(t, @"any monster sent to the gy is banished instead")) { s.statics.Add(new Static { op = SOp.BanishInstead, everywhere = true, scope = new Filter { kind = CT.Monster } }); return true; }
            if (R(t, @"there can only be 1 (?:face-up )?(.+?)(?: monster| card)? on the field|you can only control 1 (.+)|you can only control 1 face-up (.+)")) { var w = Rx(@"§(\d+)§").Match(t); if (!w.Success) return false; s.maxOne = nm[int.Parse(w.Groups[1].Value)]; return true; }
            if (R(t, @"you can only (?:use|activate) (?:this|1|each) effect of (§\d+§) once per turn|you can only use (?:this|1) (§\d+§) effect per turn|you can only use this effect of §\d+§ once per turn")) { if (cur == null) return false; cur.perTurn = 1; cur.perName = true; return true; }
            if (R(t, @"you can only activate 1 (§\d+§) per turn")) { if (cur == null) return false; cur.perTurn = 1; cur.perName = true; return true; }
            if (R(t, @"you can only (?:activate|use) this effect once per turn|this effect can only be used once per turn|you can use this effect only once per turn|you can use this effect once per turn|this effect can be used only once per turn")) { if (cur == null) return false; cur.perTurn = 1; return true; }
            if (R(t, @"this effect can only be used once while this card is face-up on the field")) { if (cur == null) return false; cur.perTurn = 1; cur.oncePerFaceUp = true; return true; }
            if (R(t, @"this card cannot attack the turn you activate this effect|if you activate this effect, this card cannot attack(?: during)? this turn|this card cannot attack during the turn (?:you activate|you use) this effect")) { if (cur == null) return false; cur.steps.Add(new Step { op = Op.Grant, grant = SOp.CannotAttack, sel = Sel.Self, until = Until.EndOfTurn }); return true; }
            if (R(t, @"this card is treated as 1 normal monster while (?:face-up )?(?:on the field|in the gy|on the field/gy|face-up on the field/gy|face-up on the field or in the gy)|while this card is 1 normal monster on the field, you can normal summon it to have it become 1 effect monster with (?:this|these) effects?|while this card is face-up on the field, you can normal summon it to have it be treated as 1 effect monster with (?:this|these) effects?")) return d.Is(Duell.Rules.Sub.Gemini);
            if (d.Is(Duell.Rules.Sub.Spirit) && t.Contains("end phase") && t.Contains("hand")) return true;
            if (Rx(@"^(?:this card is )?always treated as 1 §|^this card's name is (?:always )?treated as §").IsMatch(t)) { s.alsoNamed.Add(Name(Rx(@"§\d+§").Match(t).Value)); return true; }
            if (R(t, @"1 fusion summon of this card can only be (?:done|conducted) with the above fusion material(?:s| monsters)")) return true;
            if (R(t, @"\(?damage calculation is applied normally\)?|then shuffle your deck|shuffle your deck(?: afterwards?)?|its battle position cannot be changed")) return !t.StartsWith("its");
            if (R(t, @"this card(?:'s activation and effect| and its effects?) cannot be negated")) return false;
            if (d.Is(Duell.Rules.Sub.Union) && Rx("^once per turn, .*equip.*unequip").IsMatch(t)) { s.union = true; var w = Rx(@"(§\d+§)").Match(t); if (w.Success) { s.unionTo = new Filter { loc = Loc.Mon, who = Who.Me, faceUp = true }; foreach (Match y in Rx(@"§(\d+)§").Matches(t)) s.unionTo.names.Add(nm[int.Parse(y.Groups[1].Value)]); } else { var g = Rx("(?:target|to) (1 [^;,]*?) (?:you control|as)").Match(t); s.unionTo = g.Success ? Np(g.Groups[1].Value + " you control") : null; if (s.unionTo == null) { s.union = false; return false; } } return true; }
            if (s.union && (t.Contains("union monster at a time") || t.Contains("destroy this card instead") || t.Contains("if the equipped monster would be destroyed") || t.Contains("each monster can only be equipped"))) return true;
            return false;
        }
        bool ProcBy(string how, bool only, Loc from)
        {
            var p = new Proc { from = from }; var w = Rx(@"^(\w+ing) (.+)$").Match(how); if (!w.Success) return false;
            var e = new Effect();
            how = Sub(how, @" and (?=\d+ )", " and " + w.Groups[1].Value + " "); w = Rx(@"^(\w+ing) (.+)$").Match(how); how = Verb(w.Groups[1].Value) + " " + Rx(@"(and|or) (banish|send|tribut|return|discard|pay)ing ").Replace(w.Groups[2].Value, y => y.Groups[1].Value + " " + (y.Groups[2].Value == "tribut" ? "tribute" : y.Groups[2].Value) + " ");
            if (!Clauses(how, p.cost, e, true) || e.targets.Count > 0) return false;
            if (only) { s.onlyBy = true; s.noNormal |= true; }
            s.procs.Add(p); return true;
        }

        // ------------------------------------------------------------------ what holds while the card is face-up
        bool Statics(string t)
        {
            bool lasting = d.IsMonster || s.statics.Any(z => z.op == SOp.Expire) || d.Is(Duell.Rules.Sub.Continuous | Duell.Rules.Sub.Equip | Duell.Rules.Sub.Field);
            if (!lasting) return false;
            if (R(t, "while this card is face-up on the field, (any (?:card|monster) sent to the gy is banished instead)")) return Rules(G(1));
            t = Sub(t, "^(?:while|as long as) this card (?:is|remains) (?:face-up )?on (?:the|your side of the) field,? ", ""); t = Sub(t, " (?:while|as long as) this card (?:is|remains) face-up on the field$", "");
            t = Sub(t, "^(gains?|inflicts?|can attack|cannot attack|cannot be destroyed|must attack) ", d.Is(Duell.Rules.Sub.Equip) ? "the equipped monster $1 " : "this card $1 "); condsSeen = false;
            var conds = new List<Cond>(); bool eq = d.Is(Duell.Rules.Sub.Equip) || s.union;
            var x = Rx(@"^(?:while|if|as long as) (.+?), (.+)$").Match(t);
            if (x.Success)
            {
                bool found = false;
                foreach (Match c in Rx(", ").Matches(t)) { int a = t.IndexOf(' ') + 1; string h = Sub(t.Substring(0, c.Index), "^(?:while|if|as long as) ", ""); if (Conds(h, conds)) { t = t.Substring(c.Index + 2); found = true; break; } }
                if (!found && !Rx("^if (?:(?:this card|it|the equipped monster) (?:attacks|would be destroyed)|1 monster targets only)").IsMatch(t)) return false;
            }
            else { x = Rx(@"^(.+?),? (?:while|as long as|if) (.+)$").Match(t); if (x.Success && Conds(x.Groups[2].Value, conds)) t = x.Groups[1].Value; }
            t = Sub(t, "^this effect applies while [^,]*, ", "");
            condsSeen = conds.Count > 0; int n0 = s.statics.Count;
            bool ok = StaticList(t, eq); condsSeen = false;
            if (!ok) { s.statics.RemoveRange(n0, s.statics.Count - n0); return false; }
            for (int i = n0; i < s.statics.Count; i++) { s.statics[i].conds.AddRange(conds); s.statics[i].gemini = gemini; }
            return true;
        }
        bool condsSeen;
        int MaxCounter() { var x = Rx("max\\. (\\d+)").Match(s.raw); return x.Success ? int.Parse(x.Groups[1].Value) : 99; }
        bool StaticList(string t, bool eq)
        {
            if (Static1(t, eq)) return true;
            foreach (Match x in Rx(@",? and (?:it )?|, also ").Matches(t))
            {
                int n = s.statics.Count; string a = t.Substring(0, x.Index), b = t.Substring(x.Index + x.Length);
                if (Static1(a, eq))
                {
                    var subj = Rx(@"^(this card|the equipped monster|it|all .+?|.+? monsters?(?: you control)?) (?:cannot|can|gains?|loses?|is|are|inflicts?)").Match(a);
                    if (StaticList(b, eq) || (subj.Success && StaticList(subj.Groups[1].Value + " " + b, eq))) return true;
                }
                s.statics.RemoveRange(n, s.statics.Count - n);
            }
            return false;
        }
        bool Static1(string t, bool eq)
        {
            t = t.Trim(' ', ',', ':'); Num n; Static Mk(SOp op) { var z = new Static { op = op }; s.statics.Add(z); return z; }
            if (R(t, "neither player can tribute cards")) { Mk(SOp.NoTribute).scope = new Filter { all = true, loc = Loc.Mon }; return true; }
            if (R(t, "negate all (light|dark|earth|water|fire|wind) monster effects? activated on the field/gy")) { Mk(SOp.MirrorAttr).text = G(1).ToUpperInvariant(); return true; }
            if (R(t, "neither player can normal or special summon (.+)")) { var vf = Np(G(1)); if (vf == null) return false; Mk(SOp.NoNormal).versus = vf; Mk(SOp.NoSpecial).versus = vf; return true; }
            if (R(t, "this card cannot be destroyed by battle with (1 .+?), and you take no battle damage from that battle")) { var z = Mk(SOp.BattleVs); z.versus = Np(G(1)); return z.versus != null; }
            if (R(t, "during each of your opponent's turns, the first (.+?) you control that would be destroyed by battle, is not destroyed")) { var z = Mk(SOp.FirstOfGroup); z.versus = Np("1 " + G(1)); return z.versus != null; }
            if (R(t, "your opponent cannot banish cards from either gy")) { Mk(SOp.NoGraveBanish).who = Who.Opp; return true; }
            if (R(t, "your opponent cannot set any cards on the field")) { Mk(SOp.NoSetSp).who = Who.Opp; return true; }
            if (R(t, "negate the effects of monsters destroyed by battle with (.+)")) return Fin(G(1), SOp.NegateKilled);
            if (R(t, "this card is also (?:treated as )?(light|dark|earth|water|fire|wind)")) { Mk(SOp.Attribute).text = "+" + G(1).ToUpperInvariant(); return true; }
            if (R(t, @"this card's name becomes (§\d+§)")) { Mk(SOp.NameIs).text = Name(G(1)); return true; }
            if (R(t, "this card is unaffected by (your opponent's )?spell effects")) { Mk(SOp.NoSpellEffect).who = G(1) == "" ? Who.Any : Who.Opp; return true; }
            if (R(t, "your opponent cannot activate quick-play spells?")) { Mk(SOp.NoQuick); return true; }
            if (R(t, "your opponent cannot draw cards except during draw phases")) { Mk(SOp.NoFoeDraw); return true; }
            if (R(t, "this card can attack from defense position")) { Mk(SOp.DefAttack); return true; }
            if (R(t, "this card gains 1 additional attack for each equip spell equipped to it")) { Mk(SOp.EquipAttacks); return true; }
            if (R(t, "this card can make 1 second attack, but only on 1 monster")) { Mk(SOp.SecondOnMonster); return true; }
            if (R(t, "you must tribute 1 monster to declare 1? ?attack with this card")) { Mk(SOp.AttackTribute); return true; }
            if (R(t, "(?:this card )?cannot be destroyed by battle with (1 .+)")) { var z = Mk(SOp.BattleSafe); z.versus = Np(G(1)); return z.versus != null; }
            if (R(t, "this card has 1 die shield on ([\\d ]+)")) { Mk(SOp.DieShield).text = G(1); return true; }
            if (R(t, "neither player can discard to activate effects")) { Mk(SOp.NoDiscardCost); return true; }
            if (R(t, "neither player has to pay lp for §\\d+§ monsters during standby phases")) { Mk(SOp.FreeArchfiends); return true; }
            if (R(t, "neither player has to pay lp to activate spell")) { Mk(SOp.FreeSpells); return true; }
            if (R(t, "this card absorbs the monster equipped to it(, and turns battle damage back)?")) { Mk(SOp.Absorb).text = G(1) == "" ? "" : "back"; return true; }
            if (R(t, "the player who activates 1 spell takes (\\d+) damage")) { Mk(SOp.SpellBurn).max = int.Parse(G(1)); return true; }
            if (R(t, "battles involving (all .+) inflict no battle damage to their controllers")) return Fin(G(1), SOp.NoBattleDamage);
            if (R(t, "reduce the levels of (all .+ monsters) in both hands and on the field by (\\d+)")) { var z = Mk(SOp.Level); z.atk = -int.Parse(G(2)); z.text = "hand"; return Scope(G(1), z); }
            if (R(t, "this card is unaffected by trap effects")) { Mk(SOp.NoTrapEffect); return true; }
            if (R(t, "any effect that would inflict damage to 1 player increases their lp by the same amount, instead")) { Mk(SOp.LifeToHeal); return true; }
            if (R(t, "if 1 monster targets only this card with its effect, negate that effect")) { var z = Mk(SOp.NegateTargeting); z.kind = CT.Monster; z.max = 1; return true; }
            if (R(t, "negate the activation of 1 (spell/trap|spell|trap) that targets this card, and destroy it")) { var z = Mk(SOp.NegateTargeting); z.kind = G(1) == "trap" ? CT.Trap : G(1) == "spell" ? CT.Spell : CT.SpellTrap; z.text = "destroy"; return true; }
            if (R(t, "the other synchro material of this card must be 1 monster in your hand")) { Mk(SOp.SynchroHand); return true; }
            if (R(t, "(1 .+?) that attacks 1 monster with more atk gains 1000 atk during damage calculation only")) { var z = Mk(SOp.HighAtkBonus); z.versus = Np(G(1)); return z.versus != null; }
            if (R(t, "the turn player can pay 1000 lp for each tribute, instead of tributing monsters")) { Mk(SOp.PayForTribute); return true; }
            if (R(t, "each monster your opponent controls that attacks has its atk halved")) { Mk(SOp.HalveAttackers); return true; }
            if (R(t, "once per turn, if you activate 1 spell during your turn, this card gains 1000 atk during the next damage calculation involving it")) { Mk(SOp.SpellCharge); return true; }
            if (R(t, "all monsters on the field/gy become (\\w+) monsters")) { var z = Mk(SOp.Race); z.text = G(1); z.scope = new Filter { all = true, kind = CT.Monster, loc = Loc.Mon | Loc.Grave }; return true; }
            if (R(t, "neither player can tribute summon monsters, except (\\w+) monsters")) { Mk(SOp.OnlyRaceTribute).text = G(1); return true; }
            if (R(t, "your opponent takes no battle damage from attacks involving this card")) { Mk(SOp.NoFoeBattleDamage); return true; }
            bool Scope(string w, Static z)
            {
                w = w.Trim(); if (w == "this card" || (w == "it" && !eq)) return true;
                if (w == "the equipped monster" || w == "equipped monster" || (w == "it" && eq) || w == "1 monster equipped with this card") { z.equipped = true; return true; }
                z.scope = Np(w); if (z.scope == null || (!z.scope.all && !w.EndsWith("s") && !Rx("^(?:§|other)").IsMatch(w) && !w.Contains(" monsters"))) return false;
                if (z.scope.loc == 0) z.scope.loc = Loc.Field; z.scope.all = true; return true;
            }
            bool Fin(string w, params SOp[] ops) { foreach (var op in ops) if (!Scope(w, Mk(op))) return false; return true; }
            bool Stat(string w, string st, Num k, Num second = null)
            {
                var z = Mk(SOp.Atk); if (!Scope(w, z)) return false; if (st != "def") z.atk = k; if (st != "atk") z.def = second ?? k; if (second != null) { z.atk = k; z.def = second; } return true;
            }
            if (R(t, @"(.+?) (gains?|loses?) (.+?) (atk/def|atk|def)(?: and (?:(lose|gain)s? )?(?:def|(\d+) def))?((?: for each| x the number of| equal to) .+)?"))
            {
                string w = G(1), st = G(4), am = G(3), tail = G(7), sec = G(6); bool minus = G(2).StartsWith("lose"), both = t.Contains("atk and def"), flip = G(5) == "lose"; if (!N((am + tail).Trim(), out n)) return false; if (minus) n.k = -n.k;
                return Stat(w, both ? "atk/def" : st, n, sec != "" ? (Num)(minus || flip ? -int.Parse(sec) : int.Parse(sec)) : null);
            }
            if (R(t, @"(?:increase|decrease) the (atk/def|atk|def) of (.+?) by (.+)|(?:the )?(atk/def|atk|def) of (.+?) (?:is |are )?(?:increased|decreased|increases|decreases) by (.+)|increase (?:its|this card's) (atk/def|atk|def) by (.+)"))
            { string st = G(1) + G(4) + G(7), w = G(2) + G(5), am = G(3) + G(6) + G(8); if (w == "") w = "it"; if (!N(am, out n)) return false; if (t.Contains("decrease")) n.k = -n.k; return Stat(w, st, n); }
            if (R(t, @"(.+?) gains? (atk/def|atk|def) (equal to .+)")) { string w = G(1), st = G(2); return N(G(3), out n) && Stat(w, st, n); }
            if (R(t, @"(?:the )?(?:original )?(atk/def|atk|def) of (this card) (?:is|are|becomes?|equals?) (?:each )?(?:equal to )?(?:the )?(?:combined )?(.+)|(?:this card's|its) (?:original )?(atk/def|atk|def) (?:is|are|becomes?) (.+)")) { string st = G(1) + G(4); if (!N(Sub(G(3) + G(5), "^number of", "the number of"), out n)) return false; var z = Mk(SOp.SetAtk); if (st != "def") z.atk = n; if (st != "atk") z.def = n; return true; }
            if (R(t, @"(.+?) (?:cannot be|is not|are not) destroyed by battle(?: or (?:by )?card effect)?")) return t.Contains("effect") ? Fin(G(1), SOp.NoBattleDestroy, SOp.NoEffectDestroy) : Fin(G(1), SOp.NoBattleDestroy);
            if (R(t, @"cannot be destroyed by battle(?: or (?:by )?card effect)?")) return t.Contains("effect") ? Fin("this card", SOp.NoBattleDestroy, SOp.NoEffectDestroy) : Fin("this card", SOp.NoBattleDestroy);
            if (R(t, @"(.+?) cannot be destroyed by card effect")) return Fin(G(1), SOp.NoEffectDestroy);
            if (R(t, @"(.+?) cannot be destroyed by your opponent's card effect")) return Fin(G(1), SOp.NoOppEffectDestroy);
            if (R(t, @"(.+?) cannot be destroyed by (?:the effects? of )?trap(?: effects?)?")) return Fin(G(1), SOp.NoTrapDestroy);
            if (R(t, @"(.+?) cannot be (?:targeted by|the target of) (?:1 )?(?:card effect|spell/trap(?: effects?)?|the effects of spell/trap|spell, trap,? (?:or|and) monster effects?|spell/trap,? or (?:the )?monster effects?)")) return Fin(G(1), SOp.NoTarget);
            if (R(t, "neither player can target (.+?) with card effect")) return Fin(G(1), SOp.NoTarget);
            if (R(t, "cards in the gy cannot be (?:banished|moved)(?: by card effect)?")) { Mk(SOp.GraveLock); return true; }
            if (R(t, "(.+?) cannot be destroyed by battle the first time each turn|the first time (this card) would be destroyed by battle each turn, it is not destroyed")) return Fin(G(1) + G(2), SOp.FirstBattle);
            if (R(t, "cannot be used as 1? ?synchro material, except for the synchro summon of (1 .+)")) { var z = Mk(SOp.SynchroOnly); if (!G(1).Contains("lists")) { z.versus = Np(G(1)); return z.versus != null; } return true; }
            if (R(t, "(?:this card )?cannot be used as 1? ?synchro material")) { Mk(SOp.SynchroOnly).versus = new Filter { names = { "-" } }; return true; }
            if (R(t, "the other synchro material cannot be (level \\d+)")) { var z = Mk(SOp.SynchroOther); z.versus = Np("1 " + G(1) + " monster"); return z.versus != null; }
            if (R(t, "for 1 synchro summon, you can substitute this card for any 1 §\\d+§ tuner")) { Mk(SOp.TunerSub); return true; }
            if (R(t, "(?:the equipped monster's|its) atk becomes (double|half) its original atk")) { var z = Mk(SOp.SetAtk); z.equipped = true; z.atk = new Num { k = G(1) == "double" ? 2 : 1, div = G(1) == "double" ? 1 : 2, of = NumOf.OrigAtk, sel = Sel.Of(SelKind.Equipped) }; return true; }
            if (R(t, "after resolving 1 card effect that targets this face-up card, destroy this card")) { Mk(SOp.DestroyIfTargeted); return true; }
            if (R(t, "(?:your opponent|monsters your opponent controls) cannot target (.+?) for attacks, except this 1")) { var z = Mk(SOp.NoAttackTarget); if (!Scope(G(1), z)) return false; z.scope.other = true; if (z.scope.who == Who.Any) z.scope.who = Who.Me; return true; }
            if (R(t, "neither player can banish cards")) { Mk(SOp.NoBanish); return true; }
            if (R(t, "neither player can add cards from their deck to their hand except by drawing them")) { Mk(SOp.NoSearch); return true; }
            if (R(t, @"(.+?) cannot be targeted by your opponent's card effect|your opponent cannot target (.+?) with card effect")) return Fin(G(1) + G(2), SOp.NoTargetOpp);
            if (R(t, @"(?:if|when) (.+?) attacks? (?:with )?1? ?defense position monsters?, (?:it )?inflicts? (?:the difference as )?piercing|(.+?) inflicts? piercing|when (.+?) attacks with 1? ?atk that is higher than the def of 1? ?defense position monster, inflict the difference as battle damage.*")) return Fin(G(1) + G(2) + G(3), SOp.Pierce);
            if (R(t, @"(.+?) can attack directly")) return Fin(G(1), SOp.Direct);
            if (R(t, @"(.+?) can (?:attack twice|make 1 second attack|attack up to twice|make 2 attacks|make up to 2 attacks|attack twice in 1 row)(?: (?:during|in|per) (?:each|the same|1|your) battle phase)?")) return Fin(G(1), SOp.Twice);
            if (R(t, @"(.+?) can attack all monsters your opponent controls(?:,? once each)?")) return Fin(G(1), SOp.AttackAll);
            if (R(t, @"(.+?) cannot (?:attack|declare 1? ?attack)")) return Fin(G(1), SOp.CannotAttack);
            if (R(t, @"(.+?) cannot attack (?:your opponent )?directly")) return Fin(G(1), SOp.CannotDirect);
            if (R(t, @"(?:your opponent cannot target|cannot target) (.+?) (?:for|as 1) (?:attacks?|attack target)|(.+?) cannot be (?:targeted for attacks?|attacked|targeted as 1 attack target)")) return Fin(G(1) + G(2), SOp.NoAttackTarget);
            if (R(t, @"your opponent(?:'s monsters)? cannot target other (.+?) (?:for|as 1) attacks?(?: target)?|your opponent cannot target (.+?), except this 1, for attacks")) { var z = Mk(SOp.NoAttackTarget); if (!Scope(G(1) + G(2), z)) return false; z.scope.other = true; if (z.scope.who == Who.Any) z.scope.who = Who.Me; return true; }
            if (R(t, @"negate (?:the effects of )?(.+?)(?: effects)?|the effects of (.+?) are negated|effects of (.+?) are negated"))
            {
                string w = G(1) + G(2) + G(3); if (R(w, @"all (trap|spell)(?: effects)? on the field") || R(w, @"(trap|spell)s? on the field")) { var q = Mk(SOp.NegateEffects); q.scope = new Filter { all = true, loc = Loc.Sp, kind = G(1) == "trap" ? CT.Trap : CT.Spell, other = true, faceUp = true }; return true; }
                if (!w.Contains("monster") && !w.Contains("spell") && !w.Contains("trap")) return false; var z = Mk(SOp.NegateEffects); if (!Scope(w, z)) return false; if (z.scope != null) { z.scope.faceUp = true; } return true;
            }
            if (R(t, @"(?:neither player can activate |)(trap|spell|spell/trap|monster effects?)(?:s|s?,? and their effects on the field,?)?(?: cannot be activated)?") && (t.Contains("activate"))) { var z = Mk(SOp.NoActivate); z.kind = G(1) == "trap" ? CT.Trap : G(1) == "spell" ? CT.Spell : G(1).StartsWith("m") ? CT.Monster : CT.SpellTrap; return true; }
            if (R(t, @"your opponent cannot activate (trap|spell|spell/trap|monster effects?|cards or effects)(s?| effects?)?( during the battle phase)?")) { var z = Mk(SOp.NoActivate); z.who = Who.Opp; z.kind = G(1) == "trap" ? CT.Trap : G(1) == "spell" ? CT.Spell : G(1).StartsWith("m") ? CT.Monster : G(1).StartsWith("c") ? CT.Any : CT.SpellTrap; z.inBattleOnly = G(3) != ""; return true; }
            if (R(t, @"if (this card|the equipped monster|it|.+?) attacks?, your opponent cannot activate (?:any )?(trap|spell/trap|spell)(?: cards)?(?: until the end of the damage step)?")) { var z = Mk(SOp.NoActivate); z.who = Who.Opp; z.onlyWhenAttacking = true; z.kind = G(2) == "trap" ? CT.Trap : G(2) == "spell" ? CT.Spell : CT.SpellTrap; return Scope(G(1), z); }
            if (R(t, @"(neither player|your opponent|you|both players) can(?:not)? special summon(?: monsters)?") && (t.Contains("cannot") || t.StartsWith("neither"))) { Mk(SOp.NoSpecial).who = t.StartsWith("neither") || t.StartsWith("both") ? Who.Any : t.StartsWith("you ") ? Who.Me : Who.Opp; return true; }
            if (R(t, @"monsters cannot be special summoned|no monsters can be special summoned")) { Mk(SOp.NoSpecial); return true; }
            if (R(t, @"(?:you take no battle damage|(?:any )?battle damage (?:to you|you take)(?: from battles?)? (?:involving this card )?(?:is|becomes) 0|you do not take battle damage)(?: from (?:(?:battles?|attacks?) )?(?:involving|with) (.+))?")) return Fin(G(1) == "" ? "this card" : G(1), SOp.NoBattleDamage);
            if (R(t, @"(.+?) must attack(?:,? if (?:able|possible))?")) return Fin(G(1), SOp.MustAttack);
            if (R(t, @"(.+?) cannot (?:change their battle positions?|change its battle position)|the battle positions? of (.+?) cannot be changed")) return Fin(G(1) + G(2), SOp.NoPosChange);
            if (R(t, @"(?:the )?attributes? of (.+?) (?:is|becomes?|are) (dark|light|earth|water|fire|wind)|(.+?) (?:is|are)(?: also)? treated as (dark|light|earth|water|fire|wind)(?: attribute| monsters?)?|(.+?) (?:becomes?) (dark|light|earth|water|fire|wind)")) { var z = Mk(SOp.Attribute); z.text = (G(2) + G(4) + G(6)).ToUpperInvariant(); return Scope(G(1) + G(3) + G(5), z); }
            if (R(t, @"you can normal summon 1 (?:additional|extra) monster(?: each turn| during each of your turns)?|once per turn, you can normal summon 1 additional monster|you can conduct 2 normal summon/sets? (?:this|each) turn")) { Mk(SOp.ExtraNormal); return true; }
            if (R(t, @"(?:reduce|decrease) the levels? of (.+?) by (\d+)|(?:the )?levels? of (.+?) (?:is|are) (?:reduced|decreased) by (\d+)")) { var z = Mk(SOp.Level); z.atk = -int.Parse(G(2) + G(4)); if (!Scope(G(1) + G(3), z)) return false; return true; }
            if (s.statics.Count >= 0 && R(t, "destroy (?:this card|it)|this card is destroyed") && condsSeen) { Mk(SOp.SelfDestroy); return true; }
            // own wording, only used in Lesarten.txt
            if (R(t, @"each time 1 (.+? monster) is summoned, this card gains (\d) (.+? counter)s?(?:, up to (\d+))?")) { var z = Mk(SOp.SummonCounter); z.versus = Np(G(1)); z.max = G(4) == "" ? 99 : int.Parse(G(4)); z.counter = G(3).ToLowerInvariant(); z.atk = int.Parse(G(2)); return z.versus != null; }
            if (R(t, @"this card lends kinship worth (\d+) atk")) { Mk(SOp.Kinship).max = int.Parse(G(1)); return true; }
            if (R(t, @"each time (?:1 )?spell is activated, place (\d) (spell counter)s? on (?:this card|it)(?: when that (?:spell|card) resolves)?")) { var z = Mk(SOp.CounterOnSpell); z.counter = G(2); if (G(1) != "1") z.atk = int.Parse(G(1)); z.max = MaxCounter(); return true; }
            if (R(t, @"you can substitute this card for any 1 fusion material monster(?: whose name is specifically listed on the fusion monster card)?(?:,? but the other (?:fusion material )?(?:monster|material)s?(?:\(s\))? must be correct)?")) { Mk(SOp.FusionSub); return true; }
            if (R(t, @"if this card would be destroyed(?: by battle)?,? you can (destroy|tribute) (.+?) instead")) { var z = Mk(SOp.Substitute); z.versus = Np(G(2)); return z.versus != null; }
            if (R(t, @"(?:this card )?cannot attack the turn it is (?:special |normal )?summoned|this card cannot attack during the turn (?:that )?it is (?:normal or special |normal |special |flip )?summoned|this card cannot attack the turn it is (?:normal |special )?summoned")) { Mk(SOp.CannotAttack).conds.Add(C(CondKind.SummonedNow)); return true; }
            if (R(t, @"you must pay (\d+) lp to declare 1? ?attack with this card")) { Mk(SOp.AttackCost).max = int.Parse(G(1)); return true; }
            if (R(t, @"when (?:this card|you normal summon this card|this card is normal summoned)(?: is normal summoned)?,? (?:no )?(trap|spell/trap|spell)(?: cards)? can(?:not)? be activated")) { var z = Mk(SOp.QuietSummon); z.kind = G(1) == "trap" ? CT.Trap : G(1) == "spell" ? CT.Spell : CT.SpellTrap; return true; }
            if (R(t, "this card can attack directly, unless they control 1 toon monster, in which case this card must target 1 toon monster for its attacks|can attack directly, unless they control 1 toon monster, in which case this card must target 1 toon monster for its attacks")) { var z = Mk(SOp.Direct); var f = new Filter { loc = Loc.Mon, who = Who.Opp, need = Duell.Rules.Sub.Toon }; z.conds.Add(C(CondKind.NotExists, f, 1)); return true; }
            if (R(t, "control of this card cannot (?:switch|change)")) { Mk(SOp.NoControl); return true; }
            if (R(t, "the battle damage this card inflicts to your opponent is halved")) { Mk(SOp.HalfDamage); return true; }
            if (R(t, @"if there is no face-up field spell on the field, destroy this card|if there are no face-up field spells?(?: cards)? on the field, destroy this card")) { Mk(SOp.LoseIfNoField); return true; }
            if (R(t, @"if (?:this card|it) is in (?:face-up )?defense position, destroy it|when this card is in defense position, destroy (?:it|this card)")) { Mk(SOp.SelfDestroy).conds.Add(C(CondKind.SelfDef)); return true; }
            if (R(t, @"(?:when|if) (§\d+§) is (?:not (?:face-up )?on the field|(?:destroyed or )?removed from the field), destroy this card|if (?:there is no )?(?:face-up )?(§\d+§) (?:is not |on the field is destroyed|on the field), ?destroy this card")) { var z = Mk(SOp.SelfDestroy); var f = new Filter { loc = Loc.Field, faceUp = true }; f.names.Add(Name(G(1) + G(2))); z.conds.Add(C(CondKind.NotExists, f, 1)); return true; }
            if (R(t, @"destroy this card when it is targeted by (?:1 |the |card )?.*effects?(?: monster)?|(?:if|when) this card is targeted (?:by|for) (?:1 |the )?.*effects?.*, destroy (?:it|this card)")) { Mk(SOp.DestroyIfTargeted); return true; }
            if (R(t, @"this card can be treated as 2 tributes for the tribute summon of 1 (.+?)|when tribute summoning 1 (.+?), you can treat this 1 monster as 2 tributes")) { var z = Mk(SOp.DoubleTribute); z.versus = Np("1 " + G(1) + G(2)); return z.versus != null; }
            if (R(t, @"this card cannot be tributed(?: for 1 tribute summon)?")) { Mk(SOp.NoTribute); return true; }
            return false;
        }
    }
}
