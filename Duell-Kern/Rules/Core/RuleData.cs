using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Duell.Rules
{
    /// <summary>One card as the rules core wants to know it.</summary>
    public class CoreCard { public uint code, alias, type, level, attribute, lscale, rscale, link; public ulong race; public int atk, def; public ushort[] sets; }

    /// <summary>
    /// Resources/Regeln.bytes: scripts, card data and texts of EDOPro, packed by Werkstatt~/regelkern/packen.py. Which version of a card
    /// is played depends on the format: the texts of 2010 for Edison, those of 2005 for Goat.
    /// </summary>
    public class RuleData
    {
        public static RuleData Now;
        public readonly Dictionary<uint, CoreCard> cards = new Dictionary<uint, CoreCard>();
        public readonly Dictionary<string, byte[]> scripts = new Dictionary<string, byte[]>();
        readonly Dictionary<int, uint>[] code = { new Dictionary<int, uint>(), new Dictionary<int, uint>() };
        readonly Dictionary<uint, int>[] back = { new Dictionary<uint, int>(), new Dictionary<uint, int>() };
        readonly Dictionary<ulong, (string en, string de)> texts = new Dictionary<ulong, (string, string)>();
        readonly Dictionary<int, (string en, string de)> counters = new Dictionary<int, (string, string)>();
        public readonly Dictionary<uint, string> names = new Dictionary<uint, string>();

        public RuleData(byte[] packed)
        {
            var raw = new MemoryStream(); using (var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress)) z.CopyTo(raw); raw.Position = 0;
            var r = new BinaryReader(raw); string S() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                var c = new CoreCard { code = r.ReadUInt32(), alias = r.ReadUInt32(), type = r.ReadUInt32(), level = r.ReadUInt32(), attribute = r.ReadUInt32(), race = r.ReadUInt64(), atk = r.ReadInt32(), def = r.ReadInt32(), lscale = r.ReadUInt32(), rscale = r.ReadUInt32(), link = r.ReadUInt32() };
                c.sets = new ushort[r.ReadByte()]; for (int i = 0; i < c.sets.Length; i++) c.sets[i] = r.ReadUInt16(); cards[c.code] = c;
            }
            for (int n = r.ReadInt32(); n > 0; n--) { var f = S(); scripts[f] = r.ReadBytes(r.ReadInt32()); }
            for (int k = 0; k < 2; k++) for (int n = r.ReadInt32(); n > 0; n--) { int id = r.ReadInt32(); uint c = r.ReadUInt32(); code[k][id] = c; if (!back[k].ContainsKey(c)) back[k][c] = id; }
            for (int n = r.ReadInt32(); n > 0; n--) { uint c = r.ReadUInt32(); for (int m = r.ReadByte(); m > 0; m--) { int i = r.ReadByte(); var en = S(); texts[(ulong)c << 20 | (uint)i] = (en, S()); } }
            for (int n = r.ReadInt32(); n > 0; n--) { bool counter = r.ReadByte() == 1; int i = r.ReadInt32(); var en = S(); var de = S(); if (counter) counters[i] = (en, de); else texts[(uint)i] = (en, de); }
            for (int n = r.ReadInt32(); n > 0; n--) { uint c = r.ReadUInt32(); names[c] = S(); }
        }
        /// <summary>The card of the core for a card of this game, 0 if there is none.</summary>
        public uint Code(int id, bool goat) => code[goat ? 1 : 0].TryGetValue(id, out var c) ? c : 0;
        /// <summary>The card of this game for one of the core; also for another print or version of it. 0 if there is none.</summary>
        public int Id(uint c, bool goat)
        {
            for (int i = 0; i < 3 && c != 0; i++) { if (back[goat ? 1 : 0].TryGetValue(c, out int id) || back[goat ? 0 : 1].TryGetValue(c, out id)) return id; c = cards.TryGetValue(c, out var d) ? d.alias : 0; }
            return 0;
        }
        /// <summary>A text by its number: up to 20 bits below, the card above. "" if there is none.</summary>
        public string Text(ulong desc, bool german) => texts.TryGetValue(desc, out var t) ? german && t.de != "" ? t.de : t.en : "";
        public string Counter(int type) => counters.TryGetValue(type, out var t) ? t.en : "Counter";
    }
}
