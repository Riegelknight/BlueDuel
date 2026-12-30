using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Duell.Rules;

namespace Duell
{
    /// <summary>What one player may know about one card. This is all that travels over Bluetooth (18 bytes). turns: how many it has counted for itself, 7 at most.</summary>
    public struct Rec : IEquatable<Rec>
    {
        public int uid, id; public Loc loc; public byte seq, owner, ctrl, level, counters, turns; public bool faceUp, defPos, negated; public int atk, def, equip;
        public bool Equals(Rec o) => uid == o.uid && id == o.id && loc == o.loc && seq == o.seq && owner == o.owner && ctrl == o.ctrl && level == o.level && counters == o.counters && turns == o.turns && faceUp == o.faceUp && defPos == o.defPos && negated == o.negated && atk == o.atk && def == o.def && equip == o.equip;
        public bool OnField => (loc & Loc.Field) != 0;

        public void Write(BinaryWriter w)
        {
            w.Write((ushort)uid); w.Write(id); w.Write((byte)loc); w.Write(seq); w.Write((byte)(owner | ctrl << 1 | (faceUp ? 4 : 0) | (defPos ? 8 : 0) | (negated ? 16 : 0) | turns << 5));
            w.Write((ushort)Math.Min(atk, 65535)); w.Write((ushort)Math.Min(def, 65535)); w.Write(level); w.Write(counters); w.Write((short)equip);
        }
        public static Rec Read(BinaryReader r)
        {
            var c = new Rec { uid = r.ReadUInt16(), id = r.ReadInt32(), loc = (Loc)r.ReadByte(), seq = r.ReadByte() }; int f = r.ReadByte();
            c.owner = (byte)(f & 1); c.ctrl = (byte)(f >> 1 & 1); c.faceUp = (f & 4) != 0; c.defPos = (f & 8) != 0; c.negated = (f & 16) != 0; c.turns = (byte)(f >> 5);
            c.atk = r.ReadUInt16(); c.def = r.ReadUInt16(); c.level = r.ReadByte(); c.counters = r.ReadByte(); c.equip = r.ReadInt16(); return c;
        }
    }

    /// <summary>One thing that happened, with the state after it.</summary>
    public class Frame
    {
        public bool full, hasNote; public NoteKind kind; public int player, a = -1, b = -1, aId, bId, n; public string text = "";
        public int[] lp = new int[2]; public int turn, active; public Phase phase; public List<Rec> cards = new List<Rec>(); public List<CardDef> tokens = new List<CardDef>();

        public byte[] Bytes() => Proto.Make(Msg.Frame, w =>
        {
            w.Write((byte)((full ? 1 : 0) | (hasNote ? 2 : 0)));
            if (hasNote) { w.Write((byte)kind); w.Write((byte)player); w.Write((short)a); w.Write((short)b); w.Write(aId); w.Write(bId); w.Write(n); w.Write(text ?? ""); }
            w.Write(lp[0]); w.Write(lp[1]); w.Write((ushort)turn); w.Write((byte)active); w.Write((byte)phase);
            w.Write((byte)tokens.Count); foreach (var t in tokens) { w.Write(t.id); w.Write(t.by); w.Write(t.name); w.Write(t.type); w.Write(t.attr); w.Write((byte)t.level); w.Write(t.atk); w.Write(t.def); }
            w.Write((ushort)cards.Count); foreach (var c in cards) c.Write(w);
        });
        public static Frame Read(BinaryReader r)
        {
            var f = new Frame(); int x = r.ReadByte(); f.full = (x & 1) != 0; f.hasNote = (x & 2) != 0;
            if (f.hasNote) { f.kind = (NoteKind)r.ReadByte(); f.player = r.ReadByte(); f.a = r.ReadInt16(); f.b = r.ReadInt16(); f.aId = r.ReadInt32(); f.bId = r.ReadInt32(); f.n = r.ReadInt32(); f.text = r.ReadString(); }
            f.lp[0] = r.ReadInt32(); f.lp[1] = r.ReadInt32(); f.turn = r.ReadUInt16(); f.active = r.ReadByte(); f.phase = (Phase)r.ReadByte();
            for (int n = r.ReadByte(); n > 0; n--) f.tokens.Add(new CardDef { id = r.ReadInt32(), by = r.ReadInt32(), name = r.ReadString(), type = r.ReadString(), attr = r.ReadString(), level = r.ReadByte(), atk = r.ReadInt32(), def = r.ReadInt32(), frame = "token" });
            for (int n = r.ReadUInt16(); n > 0; n--) f.cards.Add(Rec.Read(r));
            return f;
        }
    }

    public class AskOption { public int uid = -1, id, n; public Act act; public string text = ""; }
    /// <summary>A question as the asked player sees it.</summary>
    public class AskMsg
    {
        public int nr, min, max, source = -1, sourceId; public Ask kind; public string key = "", arg = ""; public bool cancel; public List<AskOption> options = new List<AskOption>();
        public byte[] Bytes() => Proto.Make(Msg.Ask, w =>
        {
            w.Write(nr); w.Write((byte)kind); w.Write(key); w.Write(arg ?? ""); w.Write((byte)min); w.Write((byte)max); w.Write(cancel); w.Write((short)source); w.Write(sourceId); w.Write((ushort)options.Count);
            foreach (var o in options) { w.Write((short)o.uid); w.Write(o.id); w.Write((byte)o.act); w.Write(o.n); w.Write(o.text ?? ""); }
        });
        public static AskMsg Read(BinaryReader r)
        {
            var q = new AskMsg { nr = r.ReadInt32(), kind = (Ask)r.ReadByte(), key = r.ReadString(), arg = r.ReadString(), min = r.ReadByte(), max = r.ReadByte(), cancel = r.ReadBoolean(), source = r.ReadInt16(), sourceId = r.ReadInt32() };
            for (int n = r.ReadUInt16(); n > 0; n--) q.options.Add(new AskOption { uid = r.ReadInt16(), id = r.ReadInt32(), act = (Act)r.ReadByte(), n = r.ReadInt32(), text = r.ReadString() });
            return q;
        }
    }

    /// <summary>The duel as this player sees it. Same class on both headsets.</summary>
    public class Board
    {
        public readonly Dictionary<int, Rec> cards = new Dictionary<int, Rec>(); public readonly int[] lp = { 8000, 8000 }; public int turn, active; public Phase phase;
        public void Apply(Frame f)
        {
            if (f.full) cards.Clear();
            foreach (var t in f.tokens) Library.AddToken(t);
            lp[0] = f.lp[0]; lp[1] = f.lp[1]; turn = f.turn; active = f.active; phase = f.phase;
            foreach (var c in f.cards) if (c.loc == Loc.None) cards.Remove(c.uid); else cards[c.uid] = c;
        }
        public IEnumerable<Rec> In(Loc l, int player) => cards.Values.Where(c => (c.loc & l) != 0 && (c.OnField ? c.ctrl : c.owner) == player);
        public int Count(Loc l, int player) => In(l, player).Count();
    }
}
