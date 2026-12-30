using System;
using System.Collections.Generic;

namespace Duell.Rules
{
    [Flags] public enum Loc { None = 0, Deck = 1, Hand = 2, Mon = 4, Sp = 8, Grave = 16, Banish = 32, Extra = 64, Field = Mon | Sp }
    [Flags] public enum CT { None = 0, Monster = 1, Spell = 2, Trap = 4, SpellTrap = 6, Any = 7 }
    [Flags] public enum Sub
    {
        None = 0, Normal = 1, Effect = 2, Fusion = 4, Synchro = 8, Ritual = 16, Tuner = 32, Gemini = 64, Union = 128, Spirit = 256, Toon = 512, Flip = 1024, Token = 2048,
        Continuous = 1 << 12, Equip = 1 << 13, Field = 1 << 14, Quick = 1 << 15, Counter = 1 << 16, NonTuner = 1 << 17, NonEffect = 1 << 18
    }

    /// <summary>One printed card. The first block is read straight from karten.json.</summary>
    [Serializable]
    public class CardDef
    {
        public int id, atk, def, level; /// <summary>Tokens only: the card that brings them.</summary>
        public int by;
        public string name = "", nameDe = "", desc = "", descDe = "", type = "", attr = "", frame = "", sub = "", group = "", treated = "", color = "";

        [NonSerialized] CT kind;
        [NonSerialized] Sub subs;
        public CT Kind { get { Classify(); return kind; } }
        public Sub Subs { get { Classify(); return subs; } }
        public bool IsMonster => Kind == CT.Monster;
        public bool IsSpell => Kind == CT.Spell;
        public bool IsTrap => Kind == CT.Trap;
        public bool Is(Sub s) => (Subs & s) != 0;
        public bool InExtra => Is(Sub.Fusion | Sub.Synchro);
        public string NameIn(bool german) => german && !string.IsNullOrEmpty(nameDe) ? nameDe : name;
        public string TextIn(bool german) => german && !string.IsNullOrEmpty(descDe) ? descDe : desc;

        void Classify()
        {
            if (kind != CT.None) return;
            var s = Sub.None;
            string t = (sub ?? "") + " ";
            switch (frame)
            {
                case "spell": case "trap":
                    switch (type)
                    {
                        case "Continuous": s = Sub.Continuous; break;
                        case "Equip": s = Sub.Equip; break;
                        case "Field": s = Sub.Field; break;
                        case "Quick-Play": s = Sub.Quick; break;
                        case "Counter": s = Sub.Counter; break;
                        case "Ritual": s = Sub.Ritual; break;
                    }
                    subs = s; kind = frame == "spell" ? CT.Spell : CT.Trap; return;
                case "normal": s = Sub.Normal; break;
                case "fusion": s = Sub.Fusion; break;
                case "synchro": s = Sub.Synchro; break;
                case "ritual": s = Sub.Ritual; break;
                case "token": s = Sub.Token | Sub.Normal; break;
            }
            foreach (var (w, f) in words) if (t.Contains(w)) s |= f;
            if (frame == "effect") s |= Sub.Effect;
            // extra deck and ritual monsters: more than the material line / summon line means effects
            if ((s & (Sub.Fusion | Sub.Synchro | Sub.Ritual)) != 0 && desc != null && desc.IndexOf('\n') > 0) s |= Sub.Effect;
            if ((s & Sub.Tuner) == 0) s |= Sub.NonTuner;
            if ((s & Sub.Effect) == 0) s |= Sub.NonEffect;
            subs = s; kind = CT.Monster;
        }
        static readonly (string, Sub)[] words =
        {
            ("Tuner ", Sub.Tuner), ("Gemini ", Sub.Gemini), ("Union ", Sub.Union), ("Spirit ", Sub.Spirit), ("Toon ", Sub.Toon), ("Flip ", Sub.Flip), ("Effect ", Sub.Effect)
        };
        public override string ToString() => name;
    }

    /// <summary>All known cards by id and name.</summary>
    public class CardPool
    {
        public readonly Dictionary<int, CardDef> byId = new Dictionary<int, CardDef>();
        readonly Dictionary<string, CardDef> byName = new Dictionary<string, CardDef>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<int, Script> scripts = new Dictionary<int, Script>();
        public readonly Dictionary<int, string> readings = new Dictionary<int, string>();
        public CardPool(IEnumerable<CardDef> cards)
        {
            foreach (var c in cards) { byId[c.id] = c; byName[c.name] = c; }
        }
        public CardDef Get(int id) => byId.TryGetValue(id, out var c) ? c : null;
        public CardDef Named(string n) => byName.TryGetValue(n, out var c) ? c : null;
        public bool IsCardName(string n) => byName.ContainsKey(n);

        /// <summary>Lines "id = text": a clearer wording for cards whose printed text the reader does not follow.</summary>
        public void AddReadings(string text)
        {
            foreach (var raw in (text ?? "").Split('\n'))
            {
                var l = raw.Trim(); int i = l.IndexOf('=');
                if (l.StartsWith("#") || i < 0) continue;
                var key = l.Substring(0, i).Trim();
                if (!int.TryParse(key, out int id)) id = Named(key)?.id ?? 0;
                if (id != 0) readings[id] = l.Substring(i + 1).Trim().Replace("\\n", "\n");
            }
        }
        public Script ScriptOf(CardDef d)
        {
            lock (scripts)
            {
                if (!scripts.TryGetValue(d.id, out var s)) scripts[d.id] = s = new TextReader(this).Read(d);
                return s;
            }
        }
    }
}
