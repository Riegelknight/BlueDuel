using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Duell.Rules
{
    /// <summary>
    /// Reads the English card text from karten.json and turns it into effects the engine can play.
    /// It is strict: a sentence is only taken when every word of it is understood, the rest goes to Script.rest
    /// and is carried out by the player. Part 1: sentences, triggers and conditions. Part 2: phrases and clauses.
    /// </summary>
    public partial class TextReader
    {
        readonly CardPool pool;
        readonly List<string> nm = new List<string>();
        readonly List<CardDef> tokens = new List<CardDef>();
        CardDef d; Script s; Match m;
        SelKind it = SelKind.Self;
        Effect doing;                                // the effect whose clauses are being read
        Effect cur;                                  // sentences without a trigger continue this effect
        bool gemini; Loc fromHint;
        static readonly Dictionary<string, Regex> cache = new Dictionary<string, Regex>();
        static Regex Rx(string p) { lock (cache) { if (!cache.TryGetValue(p, out var r)) cache[p] = r = new Regex(p, RegexOptions.CultureInvariant); return r; } }
        bool R(string t, string p) { m = Rx("^(?:" + p + ")$").Match(t); return m.Success; }
        static string Sub(string t, string p, string r) => Rx(p).Replace(t, r);
        string G(int i) => m.Groups[i].Value;

        public TextReader(CardPool pool) { this.pool = pool; }

        public Script Read(CardDef def)
        {
            d = def; s = new Script { card = d };
            string t = (pool.readings.TryGetValue(d.id, out var own) ? own : d.desc) ?? "";
            t = t.Replace("\r", "").Replace('“', '"').Replace('”', '"').Replace('’', '\'').Replace("''", "\"").Replace('×', 'x').Replace('–', '-');
            s.raw = t;
            if (d.Is(Duell.Rules.Sub.Token)) return s;
            var lines = t.Split('\n').Select(x => x.Trim()).Where(x => x != "").ToList();
            if (d.IsMonster && d.InExtra && lines.Count > 0) { Materials(lines[0]); lines.RemoveAt(0); }
            else if (d.IsMonster && !d.Is(Duell.Rules.Sub.Effect | Duell.Rules.Sub.Ritual)) return s;
            if (d.IsMonster && d.Is(Duell.Rules.Sub.Normal) && !d.Is(Duell.Rules.Sub.Effect)) return s;

            if (!d.IsMonster) { cur = new Effect { kind = EKind.Card, from = Loc.Hand | Loc.Sp, text = t }; s.effects.Add(cur); }
            for (int i = 0; i < lines.Count; i++)
            {
                var bullets = new List<string>();
                while (!lines[i].StartsWith("●") && i + 1 + bullets.Count < lines.Count && lines[i + 1 + bullets.Count].StartsWith("●")) bullets.Add(lines[i + 1 + bullets.Count].Substring(1).Trim());
                string line = lines[i];
                if (bullets.Count == 0 && line.Contains("●") && !line.StartsWith("●"))
                {
                    var parts = line.Split('●'); line = parts[0].Trim(); bullets.AddRange(parts.Skip(1).Select(x => x.Trim()));
                }
                else i += bullets.Count;
                if (line.StartsWith("●")) { foreach (var b in line.Split('●').Select(x => x.Trim()).Where(x => x != "")) Paragraph(b, null); continue; }
                Paragraph(line, bullets);
            }
            Finish();
            return s;
        }

        void Finish()
        {
            bool old = !Rx(";|: |:$").IsMatch(Sub(s.raw, "FLIP: ?|\\([^)]*\\)", ""));
            for (int i = 0; i < s.effects.Count; i++)
            {
                var e = s.effects[i]; e.index = i; if (old) { if (e.modes == null) Printed(e); else foreach (var m in e.modes) Printed(m); }
                if (e.kind == EKind.Card && s.rest.Count > 0 && e.steps.Count == 0 && e.targets.Count == 0 && !d.Is(Duell.Rules.Sub.Continuous | Duell.Rules.Sub.Equip | Duell.Rules.Sub.Field)) e.manual = true;
                if (e.kind == EKind.Card && d.Is(Duell.Rules.Sub.Ritual) && s.ritualOf.Count == 0 && e.steps.Count == 0) e.manual = true;
            }
            if (s.union && s.unionTo != null)
            {
                var a = new Effect { kind = EKind.Ignition, from = Loc.Mon, perTurn = 1, slot = 98, text = s.raw, index = s.effects.Count, targets = { s.unionTo } }; a.steps.Add(new Step { op = Op.Equip, sel = Sel.Targets }); s.effects.Add(a);
                var b = new Effect { kind = EKind.Ignition, from = Loc.Sp, perTurn = 1, slot = 98, text = s.raw, index = s.effects.Count }; b.steps.Add(new Step { op = Op.Summon, sel = Sel.Self, atkPos = true }); s.effects.Add(b);
            }
            foreach (var e in s.effects) if (e.modes != null) { e.modes = e.modes.Select(e.With).ToList(); if (e.modes.Select(m => m.label).Distinct().Count() < e.modes.Count) foreach (var m in e.modes) m.label = m.text; }
            if (d.Is(Duell.Rules.Sub.Spirit) && !d.IsSpell) { s.noSpecial = true; s.spiritReturn = true; }
        }

        /// <summary>Cards printed before 2011 do not mark what is a cost and what is a target. Paying comes first in their text, and "1 monster on the field" is chosen when the card is activated.</summary>
        void Printed(Effect e)
        {
            if (e.targets.Count > 0 || e.steps.Count == 0) return;
            bool Pays(Step k) => !k.optional && !k.needPrev && !k.needNotPrev && k.who == Who.Me && (k.op == Op.PayLp || k.op == Op.PayHalf || (k.op == Op.Discard || k.op == Op.Tribute) && (k.sel.kind == SelKind.None || k.sel.kind == SelKind.Choose && k.sel.f.who == Who.Me)
                || (k.op == Op.Banish || k.op == Op.ToGrave) && k.sel.kind == SelKind.Choose && k.sel.f.who == Who.Me && (k.sel.f.loc == Loc.Grave || k.sel.f.loc == Loc.Hand || k.sel.f.loc == Loc.Mon && k.op == Op.ToGrave));
            if (e.trig == null || e.optional) while (e.steps.Count > 1 && Pays(e.steps[0])) { e.cost.Add(e.steps[0]); e.steps.RemoveAt(0); }
            if (e.kind == EKind.Card && d.Is(Duell.Rules.Sub.Equip)) return; var l = e.steps.Where(k => k.sel.kind == SelKind.Choose).ToList(); if (l.Count != 1) return; var p = l[0]; var f = p.sel.f;
            if (p.optional || p.needPrev || p.needNotPrev || f.all || f.random || f.maxNum != null || f.highestAtk || f.lowestAtk || f.highestDef || f.lowestDef || f.levelSum > 0 || (f.loc & (Loc.Deck | Loc.Hand | Loc.Extra)) != 0) return;
            bool field = (f.loc & (Loc.Grave | Loc.Banish)) == 0; if (f.loc == 0) { if (f.kind == 0) return; f.loc = f.kind == CT.Monster ? Loc.Mon : Loc.Sp; }
            switch (p.op)
            {
                case Op.Destroy: case Op.ToHand: case Op.ToDeck: case Op.ToDeckTop: case Op.ToDeckBottom: case Op.Banish: break;
                case Op.Summon: if (field) return; break;
                case Op.Control: case Op.PosChange: case Op.ToDef: case Op.ToAtk: case Op.FaceUp: case Op.FaceDown: case Op.AddCounter: case Op.Atk: case Op.Def: case Op.SwapStats: case Op.Equip: if (!field) return; break;
                default: return;
            }
            e.targets.Add(f); p.sel = Sel.Targets;
        }

        // ------------------------------------------------------------------ wording
        string Norm(string t)
        {
            if (t.Contains("your opponent") || t.Contains("Your opponent")) if (!Rx("[Bb]oth players|[Ee]ach player").IsMatch(t)) t = Sub(Sub(Sub(t, "for each (card|monster|Spell/Trap(?: Card)?|Spell and Trap Card)s? they control", "for each $1 your opponent controls"), "(cards?) in their hand", "$1 in your opponent's hand"), "monsters? they control", "monsters your opponent controls");
            t = Rx("(\"[^\"]*Tokens?\")( monsters?)? ?\\((?:Type: )?([A-Za-z -]+?)(?:-Type)?/(?:Attribute: )?([A-Z]+)/Level ?(\\d+)/ATK ?(\\d+)/DEF ?(\\d+)\\)").Replace(t, x =>
            {
                tokens.Add(new CardDef { id = 0, by = d.id, name = x.Groups[1].Value.Trim('"').Replace("Tokens", "Token"), frame = "token", type = x.Groups[3].Value.Trim(), attr = x.Groups[4].Value, level = int.Parse(x.Groups[5].Value), atk = int.Parse(x.Groups[6].Value), def = int.Parse(x.Groups[7].Value), color = "#C0C0C0" });
                return "<tok" + (tokens.Count - 1) + ">";
            });
            t = Rx("as an? (?:Effect |Normal )?Monster \\(([A-Za-z -]+?)(?:-Type)?/([A-Z]+)/Level ?(\\d+)/ATK ?(\\d+)/DEF ?(\\d+)\\)").Replace(t, x =>
            {
                tokens.Add(new CardDef { id = d.id, name = d.name, nameDe = d.nameDe, desc = d.desc, descDe = d.descDe, frame = "effect", type = x.Groups[1].Value.Trim(), attr = x.Groups[2].Value, level = int.Parse(x.Groups[3].Value), atk = int.Parse(x.Groups[4].Value), def = int.Parse(x.Groups[5].Value), color = d.color });
                return "as <mon" + (tokens.Count - 1) + ">";
            });
            t = Rx("\"([^\"]+)\"").Replace(t, x => { nm.Add(x.Groups[1].Value.Trim()); return "§" + (nm.Count - 1) + "§"; });
            t = t.ToLowerInvariant();
            foreach (var (p, r) in norm) t = Sub(t, p, r);
            return Sub(t, @"\s+", " ").Trim();
        }
        static readonly (string, string)[] norm =
        {
            (@"\ba-counters?\b", "alien counter"), (@"\(this is a quick effect\)", "~quick~"), (@"\(quick effect\)", "~quick~"), (@"\((from|in) ((?:your|either|the)[^)]*)\)", "$1 $2"),
            (@"monster\(s\)", "monster"), (@"card\(s\)", "card"), (@"\((?:e)?s\)", ""), (@"\([^)]*\)", ""),
            ("graveyard", "gy"), ("fusion deck", "extra deck"), ("life points", "lp"), ("life point", "lp"), ("fusion-material", "fusion material"), (@"(\w)-type\b", "$1"), (@"\btypes?\b(?= monster)", ""),
            (@"remove(?:d)? from the game", "banish"), ("(?:currently )?removed from play", "banished"), ("remove from play", "banish"), ("removing from play", "banishing"), (@"\bremove ([^.;:]*?) from play", "banish $1"),
            ("(?:that are |which are )?on your opponent's side of the field", "your opponent controls"), ("(?:that are |which are )?on your side of the field", "you control"), ("to your side of the field", "to your field"),
            ("(?:that |which )your opponent controls", "your opponent controls"), ("(?:that |which )you control", "you control"), ("in your opponent's possession", "your opponent controls"),
            ("as a result of (?:a )?battle", "by battle"), ("in battle", "by battle"), (@"to (?:the|its|their|his/her|the respective) owners?'?s?'? (hand|deck|gy)s?", "to the $1"), ("to their respective owners' hands", "to the hand"),
            ("to its owner's side of the field", "to its owner"), ("his/her", "their"), ("his or her", "their"), ("he/she", "they"), (@"\bselects?\b", "target"), (@"\bselected\b", "targeted"), ("choose", "target"),
            ("spell or trap cards?", "spell/trap"), ("spells? (?:and|or|&) traps?(?: cards?)?", "spell/trap"), (@"spell(?: cards?)?(?: and/or| and|,| or| &|/) ?trap cards?", "spell/trap"), ("spell/traps", "spell/trap"),
            (@"\b(spell|trap)s? cards?\b", "$1"), (@"\b(spell|trap)s\b", "$1"), (@"spell/trap cards?", "spell/trap"), (@"magic cards?", "spell"), ("equip cards?", "equip spell"), ("effect monster'?s effects?", "monster effect"),
            (@"\ba\b|\ban\b|\bone\b", "1"), (@"\btwo\b", "2"), (@"\bthree\b", "3"), (@"\bfour\b", "4"), (@"\bfive\b", "5"), ("six-sided die", "die"), ("sided die", "die"),
            ("inflicts? (\\d+) points of (?:direct |battle )?damage", "inflict $1 damage"), (@"(\d+) points? of damage", "$1 damage"), ("to your opponent's lp", "to your opponent"), ("your opponent's lp directly", "directly"), ("your opponent directly", "directly"),
            (@"(\d+) points?\b", "$1"), ("increase your lp by (\\d+)", "gain $1 lp"), ("gain (\\d+) lp", "gain $1 lp"), ("successfully ", ""), ("immediately ", ""), ("automatically ", ""), ("in face-up (attack|defense) position", "in $1 position"),
            ("face-up (attack|defense) position", "$1 position"), ("card effects?", "card effect"), ("effects? of (?:1 )?card", "card effect"), ("attack directly even if [^.,;]*", "attack directly"),
            ("fusion summoned", "fusion summoned"), ("summoned or special summoned", "summoned"), ("as 1 result of", "by"), ("a total of ", ""), ("and/or", "or"), (@"\bmay\b", "can"), ("specials? summons?", "special summon"),
            ("normal summon(?:ed)? or set", "normal summon/set"), ("normal summoned/set", "normal summon/set"), ("in the same turn", "this turn"), ("during the turn (?:this card|it) is activated", "this turn"), ("during this turn", "this turn"),
            ("until the end of (?:the|this) turn", "until end phase"), ("until the end phase(?: of this turn)?", "until end phase"), ("until (?:the )?end phase", "until end phase"), ("\\bprior to\\b", "before"), ("each time", "each time"), ("whenever", "each time"),
            ("the monster equipped with this card", "the equipped monster"), ("the monster this card is equipped to", "the equipped monster"), ("1 monster equipped with this card", "the equipped monster"), ("(?:the )?equipped monster's", "its"), ("during the end phase of (?:this|the) turn", "during the end phase"), ("destroys 1 opponent's", "destroys 1"), (" once per turn during your main phase$", " once per turn"), ("atk and def", "atk/def"), ("atk & def", "atk/def"),
            ("face-up on the field", "face-up on the field"), ("of the opponent", "of your opponent"), ("your opponent's monsters?", "1 monster your opponent controls"), ("1 opponent's monster", "1 monster your opponent controls"), ("opponent's monster", "monster your opponent controls"),
            ("your cards on the field", "cards you control"), ("activate only when", "when"), ("you can only activate this card when", "when"), ("you can activate this card only when", "when"), ("this card can only be activated when", "when"), ("this card can be activated only when", "when"),
            ("activate only (?:if|while)", "if"), ("you can only activate this card (?:if|while)", "if"), ("you can activate this card only if", "if"), ("this card can only be activated if", "if"), ("(?:only )?during your main phase(?: 1)?,? you can", "you can"),
            ("tribute summon(?:ed)?/set", "tribute summon"), ("the top (\\d+) cards?", "top $1"), ("the top card", "top 1"), ("the bottom card", "bottom 1"), ("offer (.*?) as 1 tribute", "tribute $1"), ("from the top of your deck", "top"), ("(\\d+) times", "$1 times"),
            ("this card's controller", "you"), ("the controller of this card", "you"), ("this card owner's", "your"), ("inflicts? piercing battle damage(?: to your opponent)?", "inflict piercing"),
            ("during battle between this attacking card and 1 defense position monster whose def is lower than (?:the atk of this card|this card's atk), inflict the difference as battle damage(?: to your opponent)?", "if this card attacks 1 defense position monster, inflict piercing"),
            ("when this card attacks with an atk that is higher than the def of your opponent's defense position monster, inflict the difference as battle damage[^.]*", "if this card attacks 1 defense position monster, inflict piercing"),
            ("if this card attacks a monster in defense position", "if this card attacks 1 defense position monster"), ("send(?:s)? it to the gy by battle", "by battle"), ("destroyed by battle and sent to the gy", "destroyed by battle"), ("destroyed and sent to the gy by battle", "destroyed by battle"), ("sent to the gy by battle", "destroyed by battle"),
            ("destroys (.*?) by battle and sends it to the gy", "destroys $1 by battle"), ("this monster", "this card"), ("another", "1 other"), (@"\bcards? in your opponent's hand\b", "card in your opponent's hand"), ("(?:controlled by|of) your opponent's? on the field", "your opponent controls"), ("monsters?'s? battle positions?", "battle position"),
            ("until your opponent's next end phase", "until the end of your opponent's next turn"), ("(?:1 |the )?effect of (?:1 )?monster", "monster effect"), ("discards? 1 card randomly", "discard 1 random card"), ("(?:is|are) controlled by your opponent", "your opponent controls"), ("you own", "you control"), ("this card is successfully ", "this card is "),
            ("equal or more than", "of"), (", but you cannot activate cards, or the card effects?, with that name for the rest of this turn", ""), ("the (destroyed|tributed|discarded) monster(?: in the gy)?'s", "its"), ("(atk|def|level) of the (?:destroyed|tributed|discarded) monster(?: (?:in|on) the (?:gy|field))?", "$1 of it"), ("its (level|atk|original atk|original def|def) (?:in the gy|on the field)", "its $1"), ("that monster's (original )?(atk|def|level)(?: in the gy| on the field)?", "its $1$2"),
            ("for every", "for each"), ("in any gy", "in either gy"), ("on the field and in the gy", "on the field/gy"), (@"(\d+) (\w+) and (\d+) (\w+) monsters? from (your gy|your hand|your hand or gy|either gy)", "$1 $2 monster from $5 and $3 $4 monster from $5"), ("(?:but|and) (?:it has its|its|their|that monster's) effects? (?:is |are )?negated(?: by this card)?", "but its effects are negated"),
            ("activate this card by targeting ([^;]+)", "target $1"), ("activate (?:this card )?by paying (\\d+) lp", "pay $1 lp"), ("activate this card by paying (\\d+) lp, then target", "pay $1 lp, then target"), ("negate the spell/trap activation", "negate the activation"), ("negate all other (trap|spell)( effects)? on the field", "negate all $1$2 on the field"), ("whose atk is less than or equal to", "whose atk is at most"),
            ("the 1 (face-up .*?) that has the (highest|lowest) (atk|def)", "1 $1 with the $2 $3"), ("while it is on the field", ""), ("while they are face-up on the field", ""), ("1 monster card\\b", "1 monster"), ("does not have to", "need not"), ("declare 1 attack or be tributed", "attack"), ("control of it until end phase", "control of it until end phase"), ("its effects are negated, also they are", "its effects are negated, also it is"), ("(tribute|discard|pay|send|banish|return) ([^;:.]+?) to target ", "$1 $2, then target "), (", face-up$", ""), ("shuffle all \\d+ into", "shuffle them into"), ("as many of your banished monsters as possible", "all your banished monsters"), ("exist(?:s|ing)? ", ""), ("you currently control", "you control"), ("up to a maximum of", "up to"), (@"\btribute(?:s|d)? this card as a tribute", "tribute this card"), ("if this card is face-up on the field, ", ""), ("is no longer on the field", "leaves the field"), ("is removed from the field", "leaves the field"),
            (@"during damage calculation,? if this card (?:is attacked|battles|attacks)[^:,]*[:,]", "during damage calculation:"), ("in either player's gy", "in either gy"), ("your or your opponent's gy", "either gy"), ("either player's or your opponent's", "either"), ("from the field to the gy", "from the field to the gy"), ("(?:is|are) sent from your side of the field", "is sent from the field"), ("that monster your opponent controls", "that monster"), ("from hand", "from your hand"), ("on the field or in the gy", "on the field/gy"),
        };

        void Materials(string line)
        {
            line = Sub(line, @"\((?:\d+|This)[^)]*\)", "");
            var parts = Norm(line.TrimEnd('.')).Split(new[] { " + " }, StringSplitOptions.RemoveEmptyEntries);
            bool syn = d.Is(Duell.Rules.Sub.Synchro);
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim(); bool more = false;
                if (Rx(@"^\d+(?:\+| or more) ").IsMatch(p)) { more = true; p = Sub(p, @"^(\d+)(?:\+| or more) ", "$1 "); }
                var f = Np(p) ?? Np(p + " monster");
                if (f == null) { s.rest.Add(line); return; }
                if (syn && i == 0) s.tuner = f;
                else if (syn) { s.materials.Add(f); if (!more) s.nonTunerMin = -f.max; else s.nonTunerMin = f.min; f.not |= Duell.Rules.Sub.Tuner; }
                else for (int k = 0; k < Math.Max(1, f.min); k++) { var g = f.Clone(); g.min = g.max = 1; s.materials.Add(g); }
            }
        }

        // ------------------------------------------------------------------ sentences
        static IEnumerable<string> Sentences(string t) => Rx(@"(?<=[.!])\s+").Split(t).Select(x => x.Trim().TrimEnd('.', '!', ',').Trim()).Where(x => x != "");

        void Paragraph(string text, List<string> bullets)
        {
            var (aka, _) = (Rx("\\((?:This card(?:'s name)? is )?(?:always )?treated as an? \"([^\"]+)\"").Match(text), 0);
            if (aka.Success) s.alsoNamed.Add(aka.Groups[1].Value);
            string n = Norm(text);
            var list = Sentences(n).ToList();
            for (int i = 0; i < list.Count; i++)
            {
                bool last = i == list.Count - 1;
                if (last && bullets != null && bullets.Count > 0) { if (!WithBullets(list[i].TrimEnd(':', ';'), bullets)) { Miss(list[i]); foreach (var b in bullets) Miss(b); } }
                else if (!Sentence(list[i])) Miss(list[i]);
            }
        }
        void Miss(string t) => s.rest.Add(Rx("§(\\d+)§").Replace(t, x => "\"" + nm[int.Parse(x.Groups[1].Value)] + "\""));

        bool WithBullets(string head, List<string> bullets)
        {
            if (head.Contains("have it (?:become|be treated)") || head.Contains("effect monster with th"))
            {
                gemini = true;
                foreach (var b in bullets) foreach (var x in Sentences(Norm(b))) if (!Sentence(x)) Miss(x);
                gemini = false; return true;
            }
            var st = new Step { op = Op.ChooseOne, branches = new List<List<Step>>(), labels = new List<string>() };
            bool coin = Rx("toss 1 coin|flip 1 coin").IsMatch(head), die = head.Contains("roll 1 die") || head.Contains("roll 1 six");
            string h = Sub(head, @"(?:,|;|:)? ?(?:you can )?(?:activate|apply|use|target) (?:either|1) of (?:these|the following) effects?(?: by [^:]*)?|,? ?you can either|(?:,|;)? ?toss 1 coin(?: and [^:]*)?|(?:,|;)? ?(?:you can )?roll 1 die(?: and [^:]*)?", "~").Trim();
            if (!h.Contains("~")) return false;
            var e = cur; bool fresh = false;
            h = h.Replace("~", "").Trim(' ', ',', ':', ';', '.');
            if (d.IsMonster || (cur != null && cur.steps.Count > 0)) { e = new Effect { kind = EKind.Ignition, text = s.raw }; fresh = true; }
            if (h != "" && !Header(h + ":", e, out _)) return false;
            if (coin) st.op = Op.Coin; else if (die) { st.op = Op.Die; st.n = 6; }
            if (die) return false;
            if (!coin) { st.text = "mode"; e.modes = new List<Effect>(); }
            foreach (var b in bullets)
            {
                string x = Norm(b);
                if (coin) x = Sub(x, "^(heads|tails): ", "");
                var br = new List<Step>(); var hold = new Effect();
                var keep = cur; cur = hold; it = SelKind.Self; bool ok = true;
                foreach (var y in Sentences(x)) if (!Body(y, hold)) { ok = false; break; }
                cur = keep;
                if (!ok || hold.trig != null) return false;
                if (!coin) { br.AddRange(hold.cost); br.AddRange(hold.steps); hold.text = Rx("§(\\d+)§").Replace(b, y => ""); e.modes.Add(hold); st.branches.Add(br); st.labels.Add(hold.text); continue; }
                foreach (var f in hold.targets) br.Insert(0, new Step { op = Op.Search, sel = Sel.From(f), text = "target" });
                foreach (var c in hold.cost) br.Add(c);
                br.AddRange(hold.steps);
                foreach (var q in br) if (q.sel.kind == SelKind.Targets) q.sel = Sel.Prev;
                st.branches.Add(br); st.labels.Add(Rx("§(\\d+)§").Replace(b, y => ""));
            }
            e.steps.Add(st);
            if (fresh) Add(e);
            return true;
        }

        void Add(Effect e)
        {
            e.gemini = gemini; if (e.text == "") e.text = s.raw;
            s.effects.Add(e); cur = e;
        }

        bool Sentence(string t)
        {
            t = t.Trim(); if (t == "" || t == ".") return true;
            if (Rules(t)) return true;
            if (Linked(t)) return true;
            if (Statics(t)) return true;
            it = SelKind.Self;
            bool spellMain = !d.IsMonster && !d.Is(Duell.Rules.Sub.Continuous | Duell.Rules.Sub.Equip | Duell.Rules.Sub.Field);
            // spells and traps that leave the field: everything is one effect
            if (spellMain && !Rx("^if this card (?:is|was) (?:sent|destroyed|discarded)|^you can banish this card|in your gy, you can|^if this set card|^any (?:card|monster)|^(?:if|when) you have .* win the duel").IsMatch(t))
            {
                if (cur.steps.Count > 0 || cur.targets.Count > 0) it = cur.steps.Count > 0 ? SelKind.Prev : SelKind.Targets;
                return Body(t, cur);
            }
            // a sentence that only goes on with what the effect before does
            if (cur != null && (cur.steps.Count > 0 || cur.targets.Count > 0) && !Rx("^(?:when|if this|if a|each time|during|flip:|once per|you can|at the|either player|if you control|after)").IsMatch(t))
            {
                it = cur.steps.Count > 0 && cur.targets.Count == 0 ? SelKind.Prev : SelKind.Targets;
                var tmp = new Effect { targets = new List<Filter>(cur.targets) }; int had = tmp.targets.Count;
                if (Clauses(t, tmp.steps, tmp, false) && tmp.targets.Count == had) { cur.steps.AddRange(tmp.steps); return true; }
                it = SelKind.Self;
            }
            var e = new Effect { kind = EKind.Ignition }; fromHint = 0;
            if (!Body(t, e)) return false; if (fromHint != 0) e.from = fromHint;
            if (e.trig == null && !e.optional && e.kind == EKind.Ignition && !Rx("you can|once per turn").IsMatch(t))
            {
                // "Equip/Continuous: do X" without any trigger happens when the card is activated
                if (!d.IsMonster && s.effects.Count > 0 && s.effects[0].kind == EKind.Card && s.effects[0].steps.Count == 0) { var c = s.effects[0]; c.steps = e.steps; c.targets = e.targets; c.cost = e.cost; c.conds.AddRange(e.conds); cur = c; return true; }
                return false;
            }
            Add(e); return true;
        }

        static bool Harmless(string t) => Rx("^(?:they|these tokens|this token|those tokens) cannot be tributed for 1 tribute summon.*$|^then shuffle.*$|^otherwise, nothing.*$").IsMatch(t);
        /// <summary>Continuous traps and equips that hang on one monster, and other loose ends.</summary>
        bool Linked(string t)
        {
            if (R(t, "when (?:that monster|that target|the equipped monster|it|the monster special summoned by this effect|the targeted monster) (?:is destroyed|leaves the field|is destroyed or leaves the field),? destroy this card") && !d.IsMonster) return s.linkedTo = true;
            if (R(t, "when this card (?:leaves the field|is destroyed|is destroyed or leaves the field),? (?:destroy (?:that monster|that target|it|the equipped monster|the monster special summoned by this effect)|the equipped monster is destroyed)") && !d.IsMonster) return s.linkedKills = true;
            if (Harmless(t)) return true;
            if (R(t, "you cannot (?:special )?summon other monsters (?:during )?the turn you activate this (?:card|effect)(?:, but you can normal set)?")) { if (cur == null) return false; cur.cost.Insert(0, new Step { op = Op.NoSummon }); return true; }
            if (R(t, "you cannot declare 1 attack (?:during )?the turn you activate this (?:effect|card)")) { if (cur == null) return false; cur.cost.Insert(0, new Step { op = Op.SkipBattle }); return true; }
            if (R(t, "neither player can activate cards or effects in response to this card's activation")) { if (cur == null) return false; return cur.noResponse = true; }
            if (R(t, "(?:you can only activate this card|this card can only be activated|activate this card only) at the start of (?:the|your) main phase 1")) { if (cur == null) return false; cur.conds.Add(C(CondKind.FirstAct)); return true; }
            if (R(t, "this effect can only be used once per duel")) { if (cur == null) return false; return cur.onceEver = true; }
            if (R(t, "this effect applies only if this card was special summoned by the effect of (1 .+)")) { var bf = Np(G(1)); if (bf == null || cur == null) return false; cur.conds.Add(C(CondKind.BornBy, bf)); return true; }
            if (R(t, "you cannot normal summon/set the turn you (?:special summon this card|activate this effect)")) { if (s.procs.Count > 0 && t.Contains("this card")) return s.procs[s.procs.Count - 1].noNormal = true; if (cur == null) return false; cur.cost.Insert(0, new Step { op = Op.Code, text = "no normal" }); return true; }
            if (R(t, "if 1 monster special summoned by this effect leaves the field, destroy this card")) return s.broodKills = true;
            if (R(t, "if that monster is changed to defense position, destroy it and this card")) { s.statics.Add(new Static { op = SOp.LinkInAttack }); return true; }
            if (R(t, "this card can only be normal set")) return s.setOnly = true;
            if (R(t, "you can tribute summon this card by tributing (1 .+)")) return (s.oneTribute = Np(G(1))) != null;
            if (R(t, "either player can (?:activate|use) this effect")) { if (cur == null) return false; return cur.anyPlayer = true; }
            if (R(t, "(?:both of these|these|the above) effects share the same turn limit")) { foreach (var e in s.effects) if (e.perTurn > 0) e.slot = 99; return true; }
            if (R(t, "you can only special summon §\\d+§ once per turn this way")) return s.procs.Count > 0;
            if (R(t, "must be special summoned by 1 card effect")) return s.noNormal = true;
            if (R(t, "you can normal summon/set this card without tributing, but its original atk becomes (\\d+)")) { s.freeAtk = int.Parse(G(1)); return s.freeTribute = true; }
            if (R(t, "if this card would be destroyed while equipped with 1 equip spell, you can send 1 of those cards to the gy instead")) { s.statics.Add(new Static { op = SOp.Substitute, versus = new Filter { loc = Loc.Sp, equippedToSelf = true } }); return true; }
            if (R(t, "if (.+), you can normal summon(?:/set)? this card without tributing")) { var o = new List<Cond>(); if (!Conds(G(1), o)) return false; s.freeIf = o; return true; }
            if (R(t, "you can tribute 3 monsters to tribute summon this card")) return s.triple = true;
            if (R(t, "if this card leaves the field, destroy all (?:.+ )?monsters special summoned by this effect")) return s.brood = true;
            if (R(t, "if this face-up card is destroyed in 1 monster zone, you can place it face-up in your spell(?: & |/)trap zone as 1 continuous spell, instead of sending it to the gy")) return s.crystal = true;
            if (R(t, "if (.+), you can activate this card from your hand")) { var o = new List<Cond>(); if (!Conds(G(1), o) || o.Count != 1) return false; s.fromHand = o[0]; return true; }
            if (R(t, "must (?:first )?be special summoned from your extra deck by sending the above cards from either field to the gy")) { s.onlyBy = true; s.procs.Add(new Proc { from = Loc.Extra, chimera = true }); return true; }
            if (R(t, "the original atk of this card (?:becomes|is) (\\d+) x the number of fusion materials used for its special summon")) { s.statics.Add(new Static { op = SOp.SetAtk, atk = new Num { k = int.Parse(G(1)), of = NumOf.MatCount } }); return true; }
            if (R(t, "cannot be used as fusion material")) return true;
            if (R(t, "you must also send normal monsters from your deck to the gy whose total levels equal the level of that ritual monster")) return s.ritualDeck = true;
            var la = Rx("^during your (\\d)(?:st|nd|rd|th) standby phase after (?:this card's )?activation[,:] (.+)$").Match(t);
            if (la.Success) { if (cur == null) return false; var o = new List<Step>(); it = SelKind.Prev; var e = new Effect(); if (!Clauses(la.Groups[2].Value, o, e, false) || e.targets.Count > 0) return false; cur.steps.Add(new Step { op = Op.Later, n = int.Parse(la.Groups[1].Value), later = o }); return true; }
            if (!d.IsMonster && (la = Rx("^when this card (?:resolves|is activated)[,:] (.+)$").Match(t)).Success && s.effects.Count > 0) { it = SelKind.Self; var e = s.effects[0]; return BodyOnly(la.Groups[1].Value, e); }
            if (R(t, "(?:if|when) (?:it is |this card is )?summoned this way, banish it when it leaves the field") || R(t, "banish (?:it|this card) (?:if|when) it leaves the field")) { if (cur == null) { if (s.procs.Count == 0) return false; s.banishAfterProc = true; return true; } cur.steps.Add(new Step { op = Op.MarkBanish, sel = Sel.Prev }); return true; }
            if (R(t, "if this (?:face-up )?card would leave the field, banish it instead")) return s.banishAlways = true;
            if (R(t, "(?:this card must be .+|you must (?:control|have) .+) to activate and to resolve this effect"))
            {
                var x = Rx("^you must (.+) to activate").Match(t); if (!x.Success) return true; if (cur == null) return false;
                return Conds("you " + x.Groups[1].Value, cur.conds);
            }
            if (R(t, "this effect can (?:also )?be (?:activated|used) during either player's turn|you can (?:activate|use) this effect during either player's turn")) { if (cur == null || cur.kind != EKind.Ignition) return false; cur.kind = EKind.Quick; cur.anyTurn = true; return true; }
            if (R(t, "you (?:cannot conduct|must skip) your battle phase (?:during )?the turn you activate this (?:effect|card)|you cannot attack (?:during )?the turn you activate this (?:effect|card)")) { if (cur == null) return false; cur.oath = true; cur.cost.Insert(0, new Step { op = Op.SkipBattle }); return true; }
            if (R(t, "activate only as chain link (\\d+) or higher")) { if (cur == null) return false; cur.conds.Add(C(CondKind.ChainMin, null, int.Parse(G(1)))); return true; }
            if (R(t, "(?:you cannot activate this card|this effect cannot (?:be )?activated?) if multiple cards/effects with the same name (?:are|were activated) in that chain")) { if (cur == null) return false; cur.conds.Add(C(CondKind.ChainNoSame)); return true; }
            if (R(t, "(?:activate|you can activate this card|you can only activate this card|activate this card)(?: only)? during (?:the|your) (end|battle|standby|main) phase(?: 1)?")) { if (cur == null) return false; string p = G(1); cur.conds.Add(C(p == "end" ? CondKind.EndPhase : p == "battle" ? CondKind.BattlePhase : CondKind.MainPhase)); return p != "standby"; }
            if (R(t, "you pays? (\\d+) lp during each of (?:your|their) standby phases?") || R(t, "during (?:each of )?your standby phases?[,:] (?:you )?(?:must )?pays? (\\d+) lp")) { Add(new Effect { kind = EKind.Trigger, optional = false, trig = new Trig { self = false, turn = Who.Me, on = { Evt.Standby } }, steps = { new Step { op = Op.PayLp, n = int.Parse(G(1)) } } }); return true; }
            if (R(t, "(?:once per turn, )?during (?:each of )?your standby phases?[,:] pay (\\d+) lp or destroy this card|during each of your standby phases[,:] destroy this card unless you pay (\\d+) lp"))
            { Add(new Effect { kind = EKind.Trigger, optional = false, trig = new Trig { self = false, turn = Who.Me, on = { Evt.Standby } }, steps = { new Step { op = Op.PayLp, n = int.Parse(G(1) + G(2)), optional = true }, new Step { op = Op.Destroy, sel = Sel.Self, needNotPrev = true } } }); return true; }
            var y = Rx("^during each of your end phases[,:] destroy this card unless you (.+)$").Match(t);
            if (y.Success)
            {
                var e = new Effect { kind = EKind.Trigger, optional = false, trig = new Trig { self = false, turn = Who.Me, on = { Evt.EndPhase } } }; var list = new List<List<Step>>(); 
                foreach (var part in Rx(" or (?=reveal|send|discard|pay|banish)").Split(y.Groups[1].Value)) { var o = new List<Step>(); it = SelKind.Self; if (!Clauses(part, o, e, true) || e.targets.Count > 0) return false; list.Add(o); }
                e.steps.Add(new Step { op = Op.ChooseOne, optional = true, branches = list, labels = Rx(" or (?=reveal|send|discard|pay|banish)").Split(y.Groups[1].Value).Select(z => Rx("§(\\d+)§").Replace(z, q => nm[int.Parse(q.Groups[1].Value)])).ToList() });
                e.steps.Add(new Step { op = Op.Destroy, sel = Sel.Self, needNotPrev = true }); Add(e); return true;
            }
            if (Rx("^if you cannot, ").IsMatch(t)) { if (cur == null || cur.steps.Count == 0) return false; int n = cur.steps.Count; it = SelKind.Prev; if (!Clauses(t.Substring(15), cur.steps, cur, false)) return false; for (int i = n; i < cur.steps.Count; i++) cur.steps[i].needNotPrev = true; return true; }
            if (R(t, "if (?:you )?(?:do not|cannot|don't),? (?:destroy (?:it|this card)|this card is destroyed)")) { if (cur == null || cur.steps.Count == 0) return false; cur.steps.Add(new Step { op = Op.Destroy, sel = Sel.Self, needNotPrev = true }); return true; }
            if (R(t, "you can normal summon(?:/set)? this card without tribut(?:ing|e)(?:, but (?:if you do, )?its original atk (?:is|becomes) .+)?") && !t.Contains(", but")) return s.freeTribute = true;
            if (R(t, "(?:this card )?cannot be (?:normal |special )?summoned unless you (control .+|have .+)")) { var o = new List<Cond>(); if (!Conds("you " + G(1), o) || o.Count != 1) return false; s.needToSummon = o[0].f; return true; }
            if (R(t, "when you do this, the other fusion material monster must be the correct 1")) return true;
            if (R(t, "this card cannot be special summoned from the gy|cannot be special summoned from the gy")) return s.notFromGrave = true;
            if (R(t, "you cannot (?:normal )?summon (?:or set )?other monsters the turn you activate this card|you cannot (?:special )?summon (?:other )?monsters? the turn you activate this (?:card|effect).*")) return false;
            if (R(t, "at the end of the battle phase, if this card (attacked or was attacked|attacked|battled)[:,] (?:you can )?(.+)"))
            {
                bool any = G(1) != "attacked"; string b = G(2); bool may = t.Contains("you can"); var e = new Effect { kind = EKind.Trigger, trig = new Trig { self = false, on = { Evt.BattleEnd } } }; e.conds.Add(C(any ? CondKind.SelfBattled : CondKind.SelfAttacked)); it = SelKind.Self;
                e.optional = may; var keep = e.trig; e.trig = null; bool ok = BodyOnly(b, e); e.trig = keep; if (!ok) return false; Add(e); return true;
            }
            if (R(t, "if this card attacks, (?:it is changed|change it) to defense position at the end of the (?:battle phase|damage step)(,? and its battle position cannot be changed until (?:the end|end phase) of your next turn(?:, except (?:by|with) .+)?)?"))
            {
                var e = new Effect { kind = EKind.Trigger, optional = false, trig = new Trig { self = false, on = { Evt.BattleEnd } }, conds = { C(CondKind.SelfAttacked) }, steps = { new Step { op = Op.ToDef, sel = Sel.Self } } };
                if (G(1) != "") e.steps.Add(new Step { op = Op.Grant, grant = SOp.NoPosChange, sel = Sel.Self, until = Until.EndOfNextTurn }); Add(e); return true;
            }
            if (R(t, "(?:this card's|its) battle position cannot be changed until (?:the end|end phase) of your next turn(?:, except (?:by|with) .+)?")) { if (cur == null) return false; cur.steps.Add(new Step { op = Op.Grant, grant = SOp.NoPosChange, sel = Sel.Self, until = Until.EndOfNextTurn }); return true; }
            if (R(t, "destroy this card during your (\\d)(?:st|nd|rd|th) standby phase after activation")) { s.statics.Add(new Static { op = SOp.Expire, max = int.Parse(G(1)), who = Who.Me }); return true; }
            if (R(t, "(?:this card|it) remains on the field for (\\d) of your opponent's turns|destroy this card (?:after|during) (?:the|your opponent's) (\\d)(?:st|nd|rd|th)? (?:of your opponent's )?end phases?(?: after activation)?|after activation, this card remains on the field for (\\d) of your opponent's turns")) { s.statics.Add(new Static { op = SOp.Expire, max = int.Parse(G(1) + G(2) + G(3)), who = Who.Opp }); return true; }
            return false;
        }
        bool BodyOnly(string b, Effect e)
        {
            int semi = b.IndexOf(';');
            if (semi > 0) { if (!Clauses(b.Substring(0, semi), e.cost, e, true)) return false; it = e.targets.Count > 0 ? SelKind.Targets : SelKind.Prev; return Clauses(b.Substring(semi + 1), e.steps, e, false); }
            if (Clauses(b, e.steps, e, false)) return true; e.steps.Clear(); e.targets.Clear();
            var x = Rx("^(.+?) to (special summon .+|draw .+|destroy .+|add .+)$").Match(b); it = SelKind.Self;
            if (!x.Success || !Clauses(x.Groups[1].Value, e.cost, e, true)) return false; it = e.targets.Count > 0 ? SelKind.Targets : SelKind.Prev; return Clauses(x.Groups[2].Value, e.steps, e, false);
        }

        /// <summary>[when X:] [you can] [costs and targets;] what happens</summary>
        bool Body(string t, Effect e)
        {
            int nt = e.targets.Count, nc = e.cost.Count, ns = e.steps.Count, nd = e.conds.Count; var trig = e.trig;
            bool Fail() { e.targets.RemoveRange(nt, e.targets.Count - nt); e.cost.RemoveRange(nc, e.cost.Count - nc); e.steps.RemoveRange(ns, e.steps.Count - ns); e.conds.RemoveRange(nd, e.conds.Count - nd); e.trig = trig; return false; }
            bool cont = ns > 0 || nt > 0;
            bool quick = t.Contains("~quick~"); if (quick) t = Sub(Sub(t, " ?~quick~", ""), " +", " ").Trim();
            if (!cont) { bool isCard = e.kind == EKind.Card; if (Header(t, e, out var rest)) t = rest; else return Fail(); if (isCard) e.kind = EKind.Card; else if (quick && (e.kind == EKind.Ignition || e.kind == EKind.Trigger && !e.trig.self)) e.kind = EKind.Quick; }
            else if (Rx("^(?:if|when) ").IsMatch(t) && !Rx("^if you do|^if (?:it|that)").IsMatch(t)) return Fail();
            if (t == "") return !d.IsMonster || e.kind != EKind.Ignition;
            if (t.StartsWith("you can ") && !(e.trig != null && e.trig.on.Contains(Evt.Flipped) && t.IndexOf(';') < 0)) { t = t.Substring(8); e.optional = true; } else if (!cont) e.optional = e.kind == EKind.Card;
            if (t.Contains("~quick~")) { t = t.Replace("~quick~", "").Trim(); if (e.kind == EKind.Ignition) e.kind = EKind.Quick; }
            t = t.Trim(' ', ',', ':');
            int semi = t.IndexOf(';');
            if (semi > 0)
            {
                string left = t.Substring(0, semi).Trim(), right = t.Substring(semi + 1).Trim();
                if (!Clauses(left, e.cost, e, true)) return Fail();
                if (e.targets.Count > nt) it = SelKind.Targets; else if (e.cost.Count > nc && !(e.trig != null && !e.trig.self && e.cost.Skip(nc).All(k => k.sel.kind == SelKind.Self || k.sel.kind == SelKind.None))) it = SelKind.Prev;
                if (right.StartsWith("you can ")) right = right.Substring(8);
                if (!Clauses(right, e.steps, e, false)) return Fail();
                return true;
            }
            if (Clauses(t, e.steps, e, false)) return true;
            Fail2();
            // old wording: "discard 1 card to destroy 1 monster", "by discarding 1 card, destroy ..."
            foreach (Match x in Rx(" (?:to|and) ").Matches(t))
            {
                string left = t.Substring(0, x.Index), right = t.Substring(x.Index + x.Length);
                if (x.Value == " and " && !Rx("^(?:discard|pay|tribute|banish|send)").IsMatch(left)) continue;
                if (Clauses(left, e.cost, e, true) && (e.cost.Count > nc || e.targets.Count > nt)) { it = e.targets.Count > nt ? SelKind.Targets : SelKind.Prev; if (Clauses(right, e.steps, e, false)) return true; }
                Fail2();
            }
            var by = Rx(@"^(?:by (\w+ing) ([^,]+), (?:you can )?(.+)|(.+?),? by (\w+ing) ([^,]+))$").Match(t);
            if (by.Success)
            {
                bool first = by.Groups[1].Success;
                string cost = Verb(by.Groups[first ? 1 : 5].Value) + " " + by.Groups[first ? 2 : 6].Value, what = by.Groups[first ? 3 : 4].Value;
                if (Clauses(cost, e.cost, e, true) && Clauses(what, e.steps, e, false)) return true;
            }
            void Fail2() { e.targets.RemoveRange(nt, e.targets.Count - nt); e.cost.RemoveRange(nc, e.cost.Count - nc); e.steps.RemoveRange(ns, e.steps.Count - ns); it = cont ? it : e.trig != null && !e.trig.self ? SelKind.Event : SelKind.Self; }
            return Fail();
        }
        static string Verb(string ing)
        {
            switch (ing) { case "banishing": return "banish"; case "discarding": return "discard"; case "sending": return "send"; case "paying": return "pay"; case "tributing": return "tribute"; case "returning": return "return"; case "revealing": return "reveal"; case "shuffling": return "shuffle"; case "removing": return "remove"; case "destroying": return "destroy"; case "targeting": return "target"; case "offering": return "tribute"; }
            return ing;
        }

        // ------------------------------------------------------------------ when, if, during
        bool Header(string t, Effect e, out string rest)
        {
            rest = t;
            for (int guard = 0; guard < 6; guard++)
            {
                Match x;
                if ((x = Rx(@"^(?:you can activate this effect )?once per turn(?:,|:)? ?").Match(rest)).Success) { e.perTurn = 1; rest = rest.Substring(x.Length); continue; }
                if ((x = Rx(@"^(?:you can )?(?:only )?(?:activate|use) this effect only once per turn[,:]? ?").Match(rest)).Success) { e.perTurn = 1; rest = rest.Substring(x.Length); continue; }
                if ((x = Rx(@"^flip: ?").Match(rest)).Success) { e.kind = EKind.Trigger; e.optional = false; e.trig = new Trig { on = { Evt.Flipped } }; rest = rest.Substring(x.Length); it = SelKind.Self; continue; }
                if ((x = Rx(@"^(?:only )?during (?:your|the) main phase(?: 1)?(?: only)?[,:] ?").Match(rest)).Success) { rest = rest.Substring(x.Length); continue; }
                if ((x = Rx(@"^(?:only )?during (?:either player's|your opponent's) (?:turn|main phase)[,:] ?").Match(rest)).Success) { if (e.kind == EKind.Ignition) e.kind = EKind.Quick; if (x.Value.Contains("opponent")) e.conds.Add(new Cond { kind = CondKind.OppTurn }); e.anyTurn = true; rest = rest.Substring(x.Length); continue; }
                if ((x = Rx(@"^((?:at the start of the damage step|after damage calculation|at the end of the damage step|during damage calculation|before damage calculation|during the damage step), (?:if|when) [^:]+?)(?: ~quick~)?: ?").Match(rest)).Success && e.trig == null)
                { if (!Trigger(x.Groups[1].Value, e)) return false; if (x.Value.Contains("~quick~") && !e.trig.self && e.kind != EKind.Card) e.kind = EKind.Quick; rest = rest.Substring(x.Length); continue; }
                if (d.IsMonster && e.trig == null && (x = Rx("^during damage calculation: ?").Match(rest)).Success) { e.trig = new Trig { on = { Evt.DamageCalc }, inBattle = true }; e.kind = EKind.Trigger; it = SelKind.Self; rest = rest.Substring(x.Length); continue; }
                if ((x = Rx(@"^(?:~quick~) ?").Match(rest)).Success) { if (e.kind == EKind.Ignition) e.kind = EKind.Quick; rest = rest.Substring(x.Length); continue; }
                if ((x = Rx(@"^(?:at the (?:start|beginning|end) of|during) (your next|your|each player's|each|your opponent's|your opponent's next|the next|the|both players'|either player's|each of your|each of your opponent's) (standby|end|draw|battle|damage) (?:phases?|steps?)(?: of (?:the|this) turn)?(?: only)?(, (?:if|while) [^:,]+)?[,:]? ?").Match(rest)).Success && e.trig == null)
                {
                    string who = x.Groups[1].Value, ph = x.Groups[2].Value; bool end = x.Value.StartsWith("at the end");
                    if (ph == "damage") return false;
                    e.trig = new Trig { self = false, turn = who.StartsWith("your opponent") || who.StartsWith("each of your opp") ? Who.Opp : who.StartsWith("your") || who == "each of your" ? Who.Me : Who.Any };
                    e.trig.on.Add(ph == "standby" ? Evt.Standby : ph == "draw" ? Evt.DrawPhase : ph == "battle" ? end ? Evt.BattleEnd : Evt.BattleStart : Evt.EndPhase);
                    if (e.kind != EKind.Card) { e.kind = EKind.Trigger; e.perTurn = 1; }
                    rest = rest.Substring(x.Length);
                    if (x.Groups[3].Success && !Conds(Sub(x.Groups[3].Value, "^, (?:if|while) ", ""), e.conds)) return false;
                    continue;
                }
                if ((x = Rx(@"^(?:when|if|each time|while|as long as|after) ").Match(rest)).Success)
                {
                    if (rest.StartsWith("if you do")) return true;
                    // the header ends at the colon, or (old wording) at one of the commas
                    var cuts = new List<int>(); int colon = rest.IndexOf(": ", StringComparison.Ordinal); if (colon < 0 && rest.EndsWith(":")) colon = rest.Length - 1;
                    if (colon > 0) cuts.Add(colon); for (int i = 0; i < rest.Length; i++) if (rest[i] == ',' && (colon < 0 || i < colon)) cuts.Add(i);
                    bool ok = false; bool when = !x.Value.StartsWith("if");
                    foreach (int c in cuts)
                    {
                        string h = rest.Substring(x.Length, c - x.Length).Trim(); bool q = h.Contains("~quick~"); h = h.Replace("~quick~", "").Trim();
                        if (h == "") continue;
                        if (e.trig == null && !x.Value.StartsWith("while") && Trigger(h, e)) { e.missable = when && !x.Value.StartsWith("each"); ok = true; if (q && e.kind == EKind.Trigger) e.kind = EKind.Quick; }
                        else if (Conds(h, e.conds)) ok = true;
                        if (ok) { rest = rest.Substring(Math.Min(rest.Length, c + 1)).Trim(); break; }
                    }
                    if (!ok && cuts.Count == 0 && !d.IsMonster && Conds(rest.Substring(x.Length).Trim(), e.conds)) { rest = ""; return true; }
                    if (!ok) return false;
                    continue;
                }
                break;
            }
            rest = rest.Trim();
            // nearly every trigger names its own turn limit at the end
            var y = Rx(@"^(.*?),? (?:once per turn|this effect can only be used once per turn)$").Match(rest);
            if (y.Success) { e.perTurn = 1; rest = y.Groups[1].Value; }
            return true;
        }

        Trig T(Evt a, bool self = true, Filter f = null) { var t = new Trig { self = self, f = f }; t.on.Add(a); it = self ? SelKind.Self : SelKind.Event; return t; }

        bool Trigger(string h, Effect e)
        {
            Trig t = null; Filter f;
            if (h == "1 monster is normal or special summoned, except by this card's effect") { t = T(Evt.NormalSummon, false); t.on.Add(Evt.TributeSummon); t.on.Add(Evt.SpecialSummon); t.notSelf = true; e.trig = t; if (e.kind != EKind.Card) e.kind = EKind.Trigger; return true; }
            var sent = Rx("^1 card is sent from your deck to your gy by the effect of (1 .+)$").Match(h); if (sent.Success) { f = Np(sent.Groups[1].Value); if (f == null) return false; f.loc = 0; t = T(Evt.ToGrave, false, new Filter { who = Who.Me }); t.from = Loc.Deck; t.by = f; e.trig = t; e.kind = EKind.Trigger; return true; }
            if (h == "this card is normal summoned or flipped face-up") { t = T(Evt.NormalSummon); t.on.Add(Evt.TributeSummon); t.on.Add(Evt.Flipped); e.trig = t; e.kind = EKind.Trigger; return true; }
            Match z1 = Rx("^(at the start of the damage step|after damage calculation|at the end of the damage step|during damage calculation|before damage calculation|during the damage step), (?:if|when) (.+)$").Match(h);
            if (z1.Success)
            {
                string when = z1.Groups[1].Value, w0 = z1.Groups[2].Value; if (when == "during the damage step") when = "during damage calculation"; var own = Rx("^1 (.*?)monster you control (?:battles|is attacking or being attacked)(?: 1 monster(?: your opponent controls)?)?$").Match(w0);
                if (own.Success) { f = Np("1 " + own.Groups[1].Value + "monster"); if (f == null) return false; t = T(when.StartsWith("during") ? Evt.DamageCalc : when.StartsWith("at the start") || when.StartsWith("before") ? Evt.DamageStepStart : Evt.DamageStepEnd, false, f); t.battler = true; it = SelKind.OwnBattler; e.trig = t; if (e.kind != EKind.Card) e.kind = EKind.Quick; return true; }
                if (Rx("^this card is destroyed by battle(?: with 1 monster your opponent controls)?$").IsMatch(w0)) { t = T(Evt.Destroyed); t.why = Why.Battle; it = SelKind.Battled; e.trig = t; if (e.kind != EKind.Card) e.kind = EKind.Trigger; return true; }
                if (w0 == "this face-down card is attacked") { t = T(Evt.DamageStepEnd); t.attacked = true; e.conds.Add(C(CondKind.WasDown)); e.trig = t; e.kind = EKind.Trigger; return true; } if (!Trigger(w0 + (when.StartsWith("a") && !when.StartsWith("at the start") ? ", after damage calculation" : ""), e)) return false; if (e.trig.on.Contains(Evt.AttackDeclared) || e.trig.on.Contains(Evt.DamageStepStart) || e.trig.on.Contains(Evt.DamageStepEnd)) { if (e.trig.on.Contains(Evt.AttackDeclared) && e.trig.self) { it = SelKind.Battled; } e.trig.on.Clear(); e.trig.on.Add(when.StartsWith("a") && !when.StartsWith("at the start") ? Evt.DamageStepEnd : when.StartsWith("during") ? Evt.DamageCalc : Evt.DamageStepStart); }
                return true;
            }
            if ((z1 = Rx("^1 card or effect is activated that would destroy (?:1 |2 or more )?(?:card|monster)s?(?: on the field| you control)?$").Match(h)).Success || (z1 = Rx("^your opponent activates .* that would destroy .*$").Match(h)).Success) { t = T(Evt.Activated, false); t.activated = CT.Any; t.wouldDestroy = true; if (h.StartsWith("your")) t.who = Who.Opp; it = SelKind.Link; e.trig = t; if (e.kind != EKind.Card) e.kind = EKind.Quick; return true; }
            if ((z1 = Rx("^(?:1 )?(.+?) is activated that targets (?:exactly )?(1 .+)$").Match(h)).Success && Acts(z1.Groups[1].Value, out var ct0, out var sb0)) { f = Np(z1.Groups[2].Value); if (f == null) return false; if (f.loc == 0) f.loc = Loc.Mon; t = T(Evt.Activated, false); t.activated = ct0; t.activatedSub = sb0; t.targetsOne = f; it = SelKind.Link; e.trig = t; if (e.kind != EKind.Card) e.kind = EKind.Quick; return true; }
            if ((z1 = Rx("^(?:you tribute summon this card|this card is tribute summoned) by tributing (?:(\\d) monsters|(1 .+))$").Match(h)).Success) { t = T(Evt.TributeSummon); if (z1.Groups[1].Success) t.tributeN = int.Parse(z1.Groups[1].Value); else if ((t.tributeOf = Np(z1.Groups[2].Value)) == null) return false; e.trig = t; e.kind = EKind.Trigger; return true; }
            if ((z1 = Rx("^1 monster would be special summoned, or 1 effect that special summons? 1 monster is activated$").Match(h)).Success) { t = T(Evt.Activated, false); t.activated = CT.Any; t.summonResponse = t.wouldSummon = t.specialOnly = true; it = SelKind.Link; e.trig = t; e.kind = EKind.Quick; return true; }
            if (Rx("^you take damage from 1 card your opponent controls$").IsMatch(h)) { t = T(Evt.BattleDamage, false); t.on.Add(Evt.Damaged); t.who = Who.Me; t.why = Why.ByOpp; e.trig = t; e.kind = EKind.Trigger; return true; }
            if (Rx("^this card is targeted by (?:1 |the effect of 1 )?(?:monster effect|monster your opponent controls|card effect|monster).*$").IsMatch(h)) { t = T(Evt.Targeted); if (h.Contains("opponent")) t.why = Why.ByOpp; e.trig = t; e.kind = EKind.Trigger; return true; }
            if ((z1 = Rx("^this card (?:is|was) special summoned by the effect of (1 .+)$").Match(h)).Success) { f = Np(z1.Groups[1].Value); if (f == null) return false; t = T(Evt.SpecialSummon); t.by = f; e.trig = t; e.kind = EKind.Trigger; return true; }
            string extra = null; var w = Rx(@"^(.*?)(?:, | and |,? )((?:while |if )(?:you|your opponent|this card|there) .*)$").Match(h);
            if (w.Success) { h = w.Groups[1].Value; extra = Sub(w.Groups[2].Value, "^(?:while|if) ", ""); }
            if (R(h, @"this card is (normal|special|flip|tribute|synchro|fusion|ritual)?(?: or (special|flip|normal|flip or special))? ?summon(?:ed)?(?: or set)?(?: by the effect of (?:1 )?(.+))?|this card is normal, (flip), or (special) summoned|this card is (flip)ped face-up|this card is (summoned)"))
            {
                t = T(Evt.None); t.on.Clear();
                string all = string.Join(" ", Enumerable.Range(1, 7).Where(i => i != 3).Select(G));
                if (G(3) != "") return false;
                if (all.Contains("normal")) { t.on.Add(Evt.NormalSummon); t.on.Add(Evt.TributeSummon); }
                if (all.Contains("tribute")) t.on.Add(Evt.TributeSummon);
                if (all.Contains("special")) t.on.Add(Evt.SpecialSummon);
                if (all.Contains("synchro") || all.Contains("fusion") || all.Contains("ritual")) t.on.Add(Evt.SpecialSummon);
                if (all.Contains("flip")) t.on.Add(h.Contains("flipped") ? Evt.Flipped : Evt.FlipSummon);
                if (all.Trim() == "" || all.Contains("summoned")) t.on.AddRange(new[] { Evt.NormalSummon, Evt.TributeSummon, Evt.SpecialSummon, Evt.FlipSummon });
            }
            else if (R(h, @"this card(?: on the field| you control)? is destroyed(?: and sent (?:from the field )?to (?:the|your) gy)?") || R(h, "this card (?:you control )?is destroyed(?: on the field)?")) t = T(Evt.Destroyed);
            else if (R(h, @"this card(?: you control| in your possession)? is destroyed by (battle|battle or card effect|1? ?card effect|your opponent's card effect|1 card effect your opponent controls|1? ?spell/trap effects?)(?: controlled by your opponent)?(?: and sent to (?:your|the) gy)?"))
            { t = T(Evt.Destroyed); t.from = Loc.Field; if (!G(1).Contains("battle or")) t.why = G(1) == "battle" ? Why.Battle : Why.Effect; if (h.Contains("opponent")) t.why |= Why.ByOpp; }
            else if (R(h, @"this card is sent (?:(from the field|from your hand|from your deck|from your hand or deck|from your side of the field) )?to (?:the|your) gy(?: (by battle|by 1? ?card effect|for 1 synchro summon|by your opponent's card effect|by the effect of (1 .+)))?"))
            {
                t = T(Evt.ToGrave); t.from = G(1).Contains("field") ? Loc.Field : G(1).Contains("hand or deck") ? Loc.Hand | Loc.Deck : G(1).Contains("hand") ? Loc.Hand : G(1).Contains("deck") ? Loc.Deck : 0;
                if (G(3) != "") { var bf = Np(G(3)); if (bf == null) return false; t.by = bf; e.trig = t; if (e.kind != EKind.Card) e.kind = EKind.Trigger; return true; } if (G(2).Contains("battle")) t.why = Why.Battle; if (G(2).Contains("effect")) t.why = Why.Effect; if (G(2).Contains("synchro")) t.why = Why.Material; if (G(2).Contains("opponent")) t.why |= Why.ByOpp;
            }
            else if (R(h, @"this (?:face-up )?card (?:leaves the field|is removed from the field)")) t = T(Evt.LeftField);
            else if (R(h, @"this card is discarded(?: from your hand)?(?: to the gy)?(?: by (?:1 )?(card effect|the effect of 1 card|your opponent's card effect|card effect controlled by your opponent))?")) { t = T(Evt.Discarded); if (G(1) != "") t.why = Why.Effect; if (G(1).Contains("opponent")) t.why |= Why.ByOpp; }
            else if (R(h, "this card is banished")) t = T(Evt.Banished);
            else if (R(h, "this card is tributed")) t = T(Evt.Tributed);
            else if (R(h, "this card declares 1? ?attack|this card attacks")) t = T(Evt.AttackDeclared);
            else if (R(h, "this card is (?:targeted (?:for|by) 1 attack|attacked|targeted as an attack target)")) { t = T(Evt.AttackDeclared); t.attacked = true; }
            else if (R(h, @"this card inflicts battle damage(?: to your opponent)?(?: by (?:1 )?(direct attack))?|this card (?:successfully )?attacks (directly)|this card inflicts battle damage to your opponent with 1 (direct attack)")) { t = T(Evt.BattleDamage); t.direct = G(1) + G(2) + G(3) != ""; }
            else if (R(h, @"(this card|the equipped monster|1 monster equipped with this card|it) destroys 1 (?:(.+) )?monster(?: your opponent controls)?(?: \w+)? by battle") || R(h, @"(this card) destroys (?:1 |an )?()monster by battle"))
            { string sub = G(2); t = T(Evt.BattleDestroys); it = SelKind.EventOther; if (G(1) != "this card") t.otherSelf = true; if (sub != "") { t.other = Np("1 " + sub + " monster"); if (t.other == null) return false; } }
            else if (R(h, @"(?:the )?equipped monster (?:declares 1? ?attack|attacks)")) { t = T(Evt.AttackDeclared); t.otherSelf = true; }
            else if (R(h, @"(?:the )?equipped monster inflicts battle damage(?: to your opponent)?")) { t = T(Evt.BattleDamage); t.otherSelf = true; }
            else if (R(h, @"1 (?:monster your opponent controls|attack|monster) (?:declares 1? ?(?:direct )?attack|attacks)(?: directly)?|your opponent declares 1 (?:direct )?attack")) { t = T(Evt.AttackDeclared, false, h.StartsWith("1 monster declares") ? null : new Filter { who = Who.Opp }); t.direct = h.Contains("direct"); it = SelKind.Attacker; }
            else if (R(h, @"1 (.*?)monster you control (?:is targeted for (?:1 |an )?attack|is attacked)")) { f = Np("1 " + G(1) + "monster you control"); if (f == null) return false; t = T(Evt.AttackDeclared, false, f); t.attacked = true; }
            else if (R(h, "1 (.+?) monster declares 1 attack") && (f = Np("1 " + G(1) + " monster")) != null) { t = T(Evt.AttackDeclared, false, f); it = SelKind.Attacker; }
            else if (R(h, "you draw 1 card")) t = T(Evt.Drawn, false, new Filter { who = Who.Me });
            else if (R(h, "you draw 1 monster during your draw phase")) { t = T(Evt.Drawn, false, new Filter { who = Who.Me, kind = CT.Monster }); t.turn = Who.Me; }
            else if (R(h, @"1 (.*?)monster you control (?:declares 1? ?attack|attacks)")) { f = Np("1 " + G(1) + "monster you control"); if (f == null) return false; t = T(Evt.AttackDeclared, false, f); it = SelKind.Attacker; }
            else if (R(h, @"your opponent (normal |special |flip |normal or flip |normal or special )?summons (.+)") || R(h, @"(?:your opponent (?:controls ))?()(.+?) (?:is|are) ((?:normal|special|flip|tribute|normal or flip|normal or special|flip or special)? ?)summoned(?: (?:to your opponent's|to your opponent's side of the|to your) field)?"))
            {
                string kind = G(1) + (m.Groups.Count > 3 ? G(3) : ""); string np = G(2);
                f = Np(np); if (f == null) return false; if (h.StartsWith("your opponent")) f.who = Who.Opp; else if (h.EndsWith("to your field")) f.who = Who.Me; f.loc = 0;
                t = T(Evt.None, false, f); t.on.Clear();
                if (kind.Contains("normal")) { t.on.Add(Evt.NormalSummon); t.on.Add(Evt.TributeSummon); }
                if (kind.Contains("special")) t.on.Add(Evt.SpecialSummon); if (kind.Contains("flip")) t.on.Add(Evt.FlipSummon); if (kind.Contains("tribute")) t.on.Add(Evt.TributeSummon);
                if (t.on.Count == 0) t.on.AddRange(new[] { Evt.NormalSummon, Evt.TributeSummon, Evt.SpecialSummon, Evt.FlipSummon });
            }
            else if (R(h, @"(?:your opponent activates |)(?:1 |an? )?(.*?)(?: is)?(?: activated)?(?: by your opponent)?") && (h.StartsWith("your opponent activates") || h.EndsWith("activated") || h.EndsWith("activated by your opponent")) && Acts(G(1), out var ct, out var asub))
            { t = T(Evt.Activated, false); t.activated = ct; t.activatedSub = asub; t.f = null; t.who = h.Contains("opponent") ? Who.Opp : Who.Any; it = SelKind.Link; }
            else if (R(h, @"(?:1 )?monster would be summoned,? or (.+?) (?:is|are) activated") && Acts(G(1), out ct, out asub)) { t = T(Evt.Activated, false); t.activated = ct; t.summonResponse = true; it = SelKind.Link; }
            else if (R(h, @"(?:1 )?monster would be (?:normal |special |flip )?summoned|your opponent would (?:normal |special |flip )?summon (?:exactly )?1 monster")) { t = T(Evt.Activated, false); t.activated = CT.None; t.summonResponse = true; t.specialOnly = h.Contains("special") && !h.Contains("normal"); if (h.StartsWith("your")) t.who = Who.Opp; it = SelKind.Link; }
            else if (R(h, @"(.+?) (?:is|are) destroyed(?: and sent to (?:the|your) gy)?(?: (by battle|by 1? ?card effect|by your opponent's card effect|by battle or by card effect))?(?: and sent to (?:the|your) gy)?"))
            { f = Np(G(1)); if (f == null) return false; string by = G(2); t = T(Evt.Destroyed, false, f); t.from = Loc.Field; if (by == "by battle") t.why = Why.Battle; else if (by.Contains("effect") && !by.Contains("battle")) t.why = Why.Effect; if (by.Contains("opponent")) t.why |= Why.ByOpp; }
            else if (R(h, @"(.+?) (?:is|are) sent (from the field |from your hand |from your deck )?to (?:the|your|your opponent's|their) gy(?: (by battle))?")) { f = Np(G(1)); string fr = G(2), b = G(3); if (f == null) return false; f.loc = 0; t = T(Evt.ToGrave, false, f); t.from = fr.Contains("field") ? Loc.Field : fr.Contains("hand") ? Loc.Hand : fr.Contains("deck") ? Loc.Deck : 0; if (b != "") t.why = Why.Battle; }
            else if (R(h, @"your opponent draws (?:1 |)cards?")) t = T(Evt.Drawn, false, new Filter { who = Who.Opp });
            else if (R(h, @"your opponent discards (?:1 |)cards?|1 card is discarded from your opponent's hand")) t = T(Evt.Discarded, false, new Filter { who = Who.Opp });
            else if (R(h, @"you (?:take (?:battle )?damage)(?: from 1 (.+))?")) { string dm = G(1); if (dm != "" && dm != "card your opponent controls") return false; t = T(h.Contains("battle") || dm != "" ? Evt.BattleDamage : Evt.Damaged, false); if (dm != "") { t.on.Add(Evt.Damaged); t.why = Why.ByOpp; } t.who = Who.Me; }
            else if (R(h, "your opponent takes damage from 1 card effect")) { t = T(Evt.Damaged, false); t.who = Who.Opp; }
            else if (R(h, "1 monster inflicts battle damage by 1 direct attack")) t = T(Evt.BattleDamage, false);
            else if (R(h, "1 equip spell is equipped to this card")) t = T(Evt.Equipped, false);
            else if (R(h, "you gain lp|your lp increase")) { t = T(Evt.Healed, false); t.who = Who.Me; }
            else if (R(h, "your opponent gains lp")) { t = T(Evt.Healed, false); t.who = Who.Opp; }
            else if (R(h, "this card is changed (?:from .* )?to (attack|defense) position|this card's battle position is changed")) { t = T(Evt.PosChanged); t.f = G(1) == "" ? null : new Filter { def = G(1) == "defense" }; }
            else if (R(h, "this card is activated")) { if (d.IsMonster || s.effects.Count == 0) return false; if (e.kind == EKind.Card) return true; return false; }
            else if (R(h, "this (?:face-up )?card is equipped to 1? ?monster")) t = T(Evt.Equipped);
            else if (R(h, @"this card (battles|attacks) 1 (.+? monster|monster)(?: your opponent controls)?(?:, (?:at the (?:end|start) of the damage step|after damage calculation|before damage calculation))?|this card (is attacked) by 1 (.+)"))
            {
                string np = G(2) != "" ? G(2) : G(4); bool atk = G(1) == "attacks", batt = G(1) == "battles"; f = np == "monster" ? null : Np("1 " + np); if (f == null && np != "monster") return false;
                t = T(h.Contains("after damage") || h.Contains("end of the damage") ? Evt.DamageStepEnd : Evt.DamageStepStart); t.other = f; if (atk) t.attacked = false; else if (!batt) t.attacked = true; it = SelKind.Battled;
                if (h.Contains("after damage")) t.on[0] = Evt.DamageStepEnd;
            }
            if (t == null) return false;
            if (extra != null && !Conds(extra, e.conds)) return false;
            e.trig = t; if (e.kind != EKind.Card) e.kind = t.on.Contains(Evt.Activated) && t.activated != 0 ? EKind.Quick : EKind.Trigger;
            return true;
        }

        static bool Acts(string x, out CT ct, out Sub sub)
        {
            ct = 0; sub = 0;
            foreach (var p in Rx(", or |, | or |/").Split(x))
            {
                string q = Sub(p.Trim(), "^(?:1 |an? |the )", "");
                if (Rx("^spell(?: or effect|'s effect)?$").IsMatch(q)) ct |= CT.Spell; else if (Rx("^trap(?: or effect)?$").IsMatch(q)) ct |= CT.Trap;
                else if (Rx("^(?:monster|effect monster|monster's|monster effect|effect monster's effect|monster's effect)$").IsMatch(q)) ct |= CT.Monster; else if (q == "card" || q == "card effect") ct |= CT.Any; else if (q == "effect" && ct != 0) { }
                else if (q == "normal spell") { ct |= CT.Spell; sub = Duell.Rules.Sub.Normal; } else if (q == "normal trap") { ct |= CT.Trap; sub = Duell.Rules.Sub.Normal; } else if (q == "equip spell") { ct |= CT.Spell; sub = Duell.Rules.Sub.Equip; } else if (q == "field spell") { ct |= CT.Spell; sub = Duell.Rules.Sub.Field; }
                else return false;
            }
            return ct != 0;
        }

        /// <summary>"you control a face-up X and your opponent controls no monsters"</summary>
        bool Conds(string t, List<Cond> o)
        {
            t = Sub(t, "^only (?:if|while) ", ""); var one = Cond1(t);
            if (one != null) { o.Add(one); return true; }
            foreach (Match x in Rx(@",? and (?:if |while )?|, (?:if|while) ").Matches(t))
            {
                var a = Cond1(t.Substring(0, x.Index)); if (a == null) continue;
                int n = o.Count; o.Add(a); if (Conds(t.Substring(x.Index + x.Length), o)) return true; o.RemoveRange(n, o.Count - n);
            }
            return false;
        }
        Cond C(CondKind k, Filter f = null, int n = 0) => new Cond { kind = k, f = f, n = n };
        Cond Cond1(string t)
        {
            Filter f;
            if (R(t, @"you control no (?:other )?(.+)|there (?:is|are) no (.+)|you do not control (?:1 |any )?(.+)|you do not have (?:1 |any )?(.+ in your (?:gy|hand))|you have no (.+ in your .+)"))
            {
                string x = string.Concat(Enumerable.Range(1, 5).Select(G)); bool own = t.StartsWith("you c") || t.StartsWith("you do not c"); if (x == "cards in your hand") return C(CondKind.HandEmpty);
                if (Rx("^cards? in your hand$").IsMatch(x)) return C(CondKind.HandEmpty);
                f = Np("1 " + x + (own ? " you control" : "")); if (f == null) return null; if (t.Contains("no other")) f.other = true; return C(CondKind.NotExists, f, 1);
            }
            if (R(t, @"your opponent controls no (.+)|there are no (.+) your opponent controls")) { f = Np("1 " + G(1) + G(2) + " your opponent controls"); return f == null ? null : C(CondKind.NotExists, f, 1); }
            if (R(t, @"your opponent controls more monsters than you(?: do)?|you control fewer monsters than your opponent")) return C(CondKind.FewerMonsters);
            if (R(t, @"your opponent controls (.+)") && !t.EndsWith("more monsters than you")) { f = Np(G(1) + " your opponent controls"); return f == null ? null : C(CondKind.Exists, f, f.min); }
            if (R(t, @"you control (?:only )?(.+)")) { bool only = t.StartsWith("you control only"); f = Np(G(1) + " you control"); if (f == null || only) return null; return C(CondKind.Exists, f, f.min); }
            if (R(t, @"you have (?:exactly )?(\d+) or more (.+)")) { int n = int.Parse(G(1)); f = Np("1 " + G(2)); return f == null ? null : C(CondKind.Exists, f, n); }
            if (R(t, @"you have (?:exactly )?(\d+) or less cards? in your hand")) return new Cond { kind = CondKind.HandMin, n = 0, max = int.Parse(G(1)) };
            if (R(t, @"you have (.+)") && !G(1).Contains("no card")) { f = Np(G(1)); return f == null ? null : C(CondKind.Exists, f, f.min); }
            if (R(t, @"there (?:is|are) (.+)")) { f = Np(G(1)); return f == null ? null : C(CondKind.Exists, f, f.min); }
            if (R(t, @"(§\d+§) is (?:face-up )?on the field")) { f = Np("1 face-up " + G(1) + " on the field"); return f == null ? null : C(CondKind.Exists, f, 1); }
            if (R(t, @"your lp (?:are|is) (\d+) or (less|more|higher|lower)|you have (\d+) or (less|more) lp")) { int n = int.Parse(G(1) + G(3)); return C((G(2) + G(4)).StartsWith("l") ? CondKind.LpMax : CondKind.LpMin, null, n); }
            if (R(t, @"your lp (?:are|is) higher than your opponent's")) return C(CondKind.LpHigher);
            if (R(t, "this card in your possession was destroyed by your opponent's card effect and sent to your gy last turn")) { fromHint = Loc.Grave; return C(CondKind.DiedByOpp); }
            if (R(t, "you control exactly (\\d+) (.+)")) { int n = int.Parse(G(1)); f = Np("1 " + Sub(G(2), "monsters$", "monster") + " you control"); if (f == null) return null; var k = C(CondKind.Exists, f, n); k.max = n; return k; }
            if (R(t, @"your lp (?:are|is) (?:lower|less) than your opponent's")) return C(CondKind.LpLower);
            if (R(t, "this card is in (?:face-up )?(attack|defense) position|(?:in )(attack|defense) position")) return C((G(1) + G(2)) == "attack" ? CondKind.SelfAtk : CondKind.SelfDef);
            if (R(t, "this card is face-up on the field|this card is on the field|this card remains? face-up on the field|this card is face-up")) return C(CondKind.SelfFaceUp);
            if (R(t, "only your opponent controls 1 monster|your opponent controls 1 monster and you control no (?:monsters?|cards?)")) return C(CondKind.OnlyOpp);
            if (R(t, "this card destroyed 1 monster by battle(?: this turn)?|this card destroyed 1 monster your opponent controls by battle(?: this turn)?")) return C(CondKind.SelfDestroyedMonster);
            if (R(t, "this card is in your gy")) { fromHint = Loc.Grave; return C(CondKind.InGrave); }
            if (R(t, "this effect was activated this turn ?")) { fromHint = Loc.Grave; return C(CondKind.UsedThisTurn); }
            if (R(t, @"your opponent has (\d+) or more cards? in your opponent's hand")) return C(CondKind.OppHandMin, null, int.Parse(G(1)));
            if (R(t, "it is your opponent's battle phase")) return C(CondKind.OppBattle);
            if (R(t, "this card was flipped face-up")) return C(CondKind.WasFlipped);
            if (R(t, "this card was normal summoned without tributing")) return C(CondKind.Cheap);
            if (R(t, "this card was banished this turn")) { fromHint = Loc.Banish; return C(CondKind.BanishedNow); }
            if (R(t, "this is the only card in your hand")) return C(CondKind.HandEmpty);
            if (R(t, @"your opponent's lp (?:are|is) higher than (\d+)")) return C(CondKind.FoeLpMin, null, int.Parse(G(1)));
            if (R(t, "your opponent controls at least 2 more monsters than you")) return C(CondKind.TwoMore);
            if (R(t, "this card was sent to the gy this turn")) { fromHint = Loc.Grave; return C(CondKind.BuriedNow); }
            if (R(t, "this card was destroyed by 1 card effect since your last standby phase")) { fromHint = Loc.Grave; return C(CondKind.PhoenixDue); }
            if (R(t, "this card was tributed this turn to tribute summon (1 .+)")) { fromHint = Loc.Grave; f = Np(G(1)); return f == null ? null : C(CondKind.TributedFor, f); }
            if (R(t, "it is your turn|during your turn")) return C(CondKind.MyTurn);
            if (R(t, "it is your opponent's turn|during your opponent's turn")) return C(CondKind.OppTurn);
            if (R(t, "you have no cards? in your hand|there are no cards in your hand|your hand is empty")) return C(CondKind.HandEmpty);
            if (R(t, @"your opponent has (\d+) or more cards in their hand")) return C(CondKind.OppHandMin, null, int.Parse(G(1)));
            return null;
        }
    }
}
