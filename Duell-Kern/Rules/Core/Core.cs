using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Duell.Rules
{
    /// <summary>The rules core of EDOPro (Project Ignis, AGPL): it runs the scripts of the cards and knows alone what is allowed. One object is one duel.</summary>
    public interface ICore : IDisposable
    {
        void Create(ulong[] seed, ulong flags, uint lp, uint hand, uint draw);
        void Add(int team, uint code, int player, uint loc, uint seq, uint pos);
        void Start();
        /// <summary>0 = over, 1 = waits for an answer, 2 = there is more to do.</summary>
        int Process(out byte[] messages);
        void Answer(byte[] a);
        byte[] QueryLocation(uint flags, int player, uint loc);
        /// <summary>Runs a few lines of script in the duel; what they print with Debug.Message comes back.</summary>
        List<string> Run(string lua);
        /// <summary>What the scripts complained about since the last time.</summary>
        List<string> Errors();
    }

    /// <summary>Tells IL2CPP which methods are called from outside (it looks for the name only).</summary>
    class MonoPInvokeCallbackAttribute : Attribute { public MonoPInvokeCallbackAttribute(Type t) { } }

    /// <summary>The core as a library in the same program (Android arm64, and 32 bit Windows for tests).</summary>
    public class NativeCore : ICore
    {
        const string Dll = "ocgcore"; const CallingConvention C = CallingConvention.Cdecl;
        [StructLayout(LayoutKind.Sequential)] struct CardData { public uint code, alias; public IntPtr setcodes; public uint type, level, attribute; public ulong race; public int attack, defense; public uint lscale, rscale, link; }
        [StructLayout(LayoutKind.Sequential)] struct Team { public uint lp, hand, draw; }
        [StructLayout(LayoutKind.Sequential)] struct Options { public ulong s0, s1, s2, s3, flags; public Team a, b; public IntPtr cardReader, p1, scriptReader, p2, log, p3, done, p4; public byte unsafeLibs; }
        [StructLayout(LayoutKind.Sequential)] struct NewCard { public byte team, duelist; public uint code; public byte con; public uint loc, seq, pos; }
        [StructLayout(LayoutKind.Sequential)] struct Query { public uint flags; public byte con; public uint loc, seq, overlay; }
        [DllImport(Dll, CallingConvention = C)] static extern void OCG_GetVersion(out int major, out int minor);
        // up to version 10 the options come by value. On 64 bit both ways are the same: a structure of this size is handed over as its address
        [DllImport(Dll, CallingConvention = C, EntryPoint = "OCG_CreateDuel")] static extern int CreateByValue(out IntPtr duel, Options o);
        [DllImport(Dll, CallingConvention = C, EntryPoint = "OCG_CreateDuel")] static extern int CreateByRef(out IntPtr duel, ref Options o);
        [DllImport(Dll, CallingConvention = C)] static extern void OCG_DestroyDuel(IntPtr duel);
        [DllImport(Dll, CallingConvention = C, EntryPoint = "OCG_DuelNewCard")] static extern void NewCardByValue(IntPtr duel, NewCard c);
        [DllImport(Dll, CallingConvention = C, EntryPoint = "OCG_DuelNewCard")] static extern void NewCardByRef(IntPtr duel, ref NewCard c);
        [DllImport(Dll, CallingConvention = C)] static extern int OCG_StartDuel(IntPtr duel);
        [DllImport(Dll, CallingConvention = C)] static extern int OCG_DuelProcess(IntPtr duel);
        [DllImport(Dll, CallingConvention = C)] static extern IntPtr OCG_DuelGetMessage(IntPtr duel, out uint length);
        [DllImport(Dll, CallingConvention = C)] static extern void OCG_DuelSetResponse(IntPtr duel, byte[] buffer, uint length);
        [DllImport(Dll, CallingConvention = C)] static extern int OCG_LoadScript(IntPtr duel, byte[] buffer, uint length, [MarshalAs(UnmanagedType.LPStr)] string name);
        [DllImport(Dll, CallingConvention = C, EntryPoint = "OCG_DuelQueryLocation")] static extern IntPtr QueryByValue(IntPtr duel, out uint length, Query q);
        [DllImport(Dll, CallingConvention = C, EntryPoint = "OCG_DuelQueryLocation")] static extern IntPtr QueryByRef(IntPtr duel, out uint length, ref Query q);
        [UnmanagedFunctionPointer(C)] delegate void CardReader(IntPtr payload, uint code, IntPtr data);
        [UnmanagedFunctionPointer(C)] delegate int ScriptReader(IntPtr payload, IntPtr duel, IntPtr name);
        [UnmanagedFunctionPointer(C)] delegate void LogHandler(IntPtr payload, IntPtr text, int type);

        static readonly Dictionary<int, NativeCore> all = new Dictionary<int, NativeCore>(); static int count;
        static readonly CardReader onCard = OnCard; static readonly ScriptReader onScript = OnScript; static readonly LogHandler onLog = OnLog; static readonly CardReader onDone = OnDone;
        readonly RuleData data; readonly int key; IntPtr duel; readonly bool byValue; readonly Dictionary<uint, IntPtr> sets = new Dictionary<uint, IntPtr>(); List<string> said, errors = new List<string>();
        public NativeCore(RuleData data)
        {
            this.data = data; OCG_GetVersion(out int major, out int minor); byValue = major < 11 && IntPtr.Size == 4; lock (all) { key = ++count; all[key] = this; }
        }
        static NativeCore Of(IntPtr p) { lock (all) return all.TryGetValue((int)p, out var c) ? c : null; }
        [MonoPInvokeCallback(typeof(CardReader))] static void OnCard(IntPtr p, uint code, IntPtr at)
        {
            var me = Of(p); var o = new CardData(); if (me != null && me.data.cards.TryGetValue(code, out var c))
            {
                if (c.sets.Length > 0 && !me.sets.TryGetValue(code, out o.setcodes)) { o.setcodes = me.sets[code] = Marshal.AllocHGlobal(c.sets.Length * 2 + 2); for (int i = 0; i <= c.sets.Length; i++) Marshal.WriteInt16(o.setcodes, i * 2, (short)(i < c.sets.Length ? c.sets[i] : 0)); }
                o.code = c.code; o.alias = c.alias; o.type = c.type; o.level = c.level; o.attribute = c.attribute; o.race = c.race; o.attack = c.atk; o.defense = c.def; o.lscale = c.lscale; o.rscale = c.rscale; o.link = c.link;
            }
            Marshal.StructureToPtr(o, at, false);
        }
        [MonoPInvokeCallback(typeof(CardReader))] static void OnDone(IntPtr p, uint code, IntPtr at) { }
        [MonoPInvokeCallback(typeof(ScriptReader))] static int OnScript(IntPtr p, IntPtr duel, IntPtr name) => Of(p)?.Load(duel, Marshal.PtrToStringAnsi(name)) ?? 0;
        [MonoPInvokeCallback(typeof(LogHandler))] static void OnLog(IntPtr p, IntPtr text, int type)
        {
            var me = Of(p); if (me == null) return; var s = Utf8(text); if (type == 0) { if (me.errors.Count < 100) me.errors.Add(s); } else me.said?.Add(s);
        }
        static string Utf8(IntPtr p) { int n = 0; while (Marshal.ReadByte(p, n) != 0) n++; var b = new byte[n]; Marshal.Copy(p, b, 0, n); return Encoding.UTF8.GetString(b); }
        int Load(IntPtr d, string name)
        {
            var file = Path.GetFileName(name); if (!data.scripts.TryGetValue(file, out var b)) return 0; if (quick) b = Ready(d, file, b); return OCG_LoadScript(d, b, (uint)b.Length, name);
        }
        /// <summary>For duels that are only imagined: the scripts are translated once and kept, which is most of the work of starting a duel.</summary>
        public bool quick; static readonly Dictionary<string, byte[]> ready = new Dictionary<string, byte[]>();
        byte[] Ready(IntPtr d, string file, byte[] text)
        {
            lock (ready) if (ready.TryGetValue(file, out var had)) return had; var was = said; said = new List<string>(); var r = text;
            var all = Encoding.UTF8.GetBytes("local f=load([=====[\n").Concat(text).Concat(Encoding.UTF8.GetBytes("]=====],'" + file + "') if f then local h={} for i=0,255 do h[string.char(i)]=string.format('%02x',i) end Debug.Message((string.gsub(string.dump(f,true),'[%z\\1-\\255]',h))) end")).ToArray();
            OCG_LoadScript(d, all, (uint)all.Length, "fertig"); if (said.Count == 1 && said[0].Length > 20 && said[0].StartsWith("1b4c7561")) { var h = said[0]; r = new byte[h.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = (byte)(Digit(h[i * 2]) << 4 | Digit(h[i * 2 + 1])); }
            said = was; lock (ready) ready[file] = r; return r;
        }
        static int Digit(char c) => c <= '9' ? c - '0' : c - 'a' + 10;

        /// <summary>Keeps the ways of Synchro Summoning that the scripts give to a card (duell_syn), for Duel.Materials_. Card.IsSynchroSummonable must never be called from outside of an effect: the core then takes the player "nobody" (2)
        /// and reads behind the end of its list for two, where the cards used once per turn are noted: that crashed the whole game after Instant Fusion.</summary>
        const string Remember = "duell_syn=setmetatable({},{__mode='k'}) local old=Card.RegisterEffect Card.RegisterEffect=function(c,e,...) if e:GetCode()==EFFECT_SPSUMMON_PROC and e:GetValue()==SUMMON_TYPE_SYNCHRO then local t=duell_syn[c] or {} t[#t+1]=e duell_syn[c]=t end return old(c,e,...) end";
        public void Create(ulong[] seed, ulong flags, uint lp, uint hand, uint draw)
        {
            var t = new Team { lp = lp, hand = hand, draw = draw }; var id = (IntPtr)key; var o = new Options { s0 = seed[0], s1 = seed[1], s2 = seed[2], s3 = seed[3], flags = flags, a = t, b = t, cardReader = Marshal.GetFunctionPointerForDelegate(onCard), p1 = id, scriptReader = Marshal.GetFunctionPointerForDelegate(onScript), p2 = id, log = Marshal.GetFunctionPointerForDelegate(onLog), p3 = id, done = IntPtr.Zero, p4 = id };
            int r = byValue ? CreateByValue(out duel, o) : CreateByRef(out duel, ref o); if (r != 0 || duel == IntPtr.Zero) throw new Exception("Regelkern: " + r);
            if (quick) Run("if collectgarbage then collectgarbage('setpause',400) end");      // it lives for a moment only, tidying up seldom pays; never at all would let a long search eat all the memory
            foreach (var f in new[] { "constant.lua", "utility.lua" }) if (Load(duel, f) == 0) throw new Exception("Regelkern: " + f + " " + string.Join(" ", errors));
            if (!quick) Run(Remember);
        }
        public void Add(int team, uint code, int player, uint loc, uint seq, uint pos) { var c = new NewCard { team = (byte)team, code = code, con = (byte)player, loc = loc, seq = seq, pos = pos }; if (byValue) NewCardByValue(duel, c); else NewCardByRef(duel, ref c); }
        public void Start() => OCG_StartDuel(duel);
        public int Process(out byte[] m) { int s = OCG_DuelProcess(duel); var p = OCG_DuelGetMessage(duel, out uint n); m = Copy(p, n); return s; }
        static byte[] Copy(IntPtr p, uint n) { var b = new byte[p == IntPtr.Zero ? 0 : n]; if (b.Length > 0) Marshal.Copy(p, b, 0, b.Length); return b; }
        public void Answer(byte[] a) => OCG_DuelSetResponse(duel, a, (uint)a.Length);
        public byte[] QueryLocation(uint flags, int player, uint loc) { var q = new Query { flags = flags, con = (byte)player, loc = loc }; uint n; var p = byValue ? QueryByValue(duel, out n, q) : QueryByRef(duel, out n, ref q); return Copy(p, n); }
        public List<string> Run(string lua) { said = new List<string>(); var b = Encoding.UTF8.GetBytes(lua); OCG_LoadScript(duel, b, (uint)b.Length, "frage"); var l = said; said = null; return l; }
        public List<string> Errors() { var l = errors; errors = new List<string>(); return l; }
        public void Dispose() { if (duel != IntPtr.Zero) OCG_DestroyDuel(duel); duel = IntPtr.Zero; lock (all) all.Remove(key); foreach (var p in sets.Values) Marshal.FreeHGlobal(p); sets.Clear(); }
    }
}
