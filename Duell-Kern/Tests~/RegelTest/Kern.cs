using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Duell.Rules;

/// <summary>
/// The rules core of EDOPro on this PC: its library is a 32 bit one, so this program has to run with the 32 bit dotnet.
/// "kern" makes it a server for the Unity editor (64 bit): commands come in through the standard input, see Editor/PipeCore.cs.
/// </summary>
static class Kern
{
    public const string Dll = @"C:\ProjectIgnis\repositories\delta-puppet\bin\ocgcore.dll";
    public static void Ready(string root)
    {
        NativeLibrary.SetDllImportResolver(typeof(NativeCore).Assembly, (n, a, s) => n == "ocgcore" ? NativeLibrary.Load(Dll) : IntPtr.Zero);
        Duel.Log = x => { lock (Seen) { Seen.TryGetValue(x, out int n); Seen[x] = n + 1; } };
        RuleData.Now = new RuleData(File.ReadAllBytes(Path.Combine(root, "Resources", "Regeln.bytes")));
    }
    public static readonly Dictionary<string, int> Seen = new Dictionary<string, int>();
    public static void Report() { foreach (var x in Seen.OrderByDescending(x => x.Value).Take(40)) Console.WriteLine($"KERN {x.Value}x {x.Key}"); }
    public static int Serve()
    {
        var r = new BinaryReader(Console.OpenStandardInput()); var w = new BinaryWriter(new BufferedStream(Console.OpenStandardOutput(), 1 << 16)); using var c = new NativeCore(RuleData.Now);
        void Lines(List<string> l) { w.Write(l.Count); foreach (var s in l) w.Write(s); }
        try
        {
            while (true)
                switch (r.ReadByte())
                {
                    case 1: { var s = new ulong[4]; for (int i = 0; i < 4; i++) s[i] = r.ReadUInt64(); c.Create(s, r.ReadUInt64(), r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt32()); break; }
                    case 2: c.Add(r.ReadInt32(), r.ReadUInt32(), r.ReadInt32(), r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt32()); break;
                    case 3: c.Start(); break;
                    case 4: { int s = c.Process(out var m); w.Write(s); w.Write(m.Length); w.Write(m); Lines(c.Errors()); w.Flush(); break; }
                    case 5: c.Answer(r.ReadBytes(r.ReadInt32())); break;
                    case 6: { var b = c.QueryLocation(r.ReadUInt32(), r.ReadInt32(), r.ReadUInt32()); w.Write(b.Length); w.Write(b); w.Flush(); break; }
                    case 7: Lines(c.Run(r.ReadString())); w.Flush(); break;
                }
        }
        catch (EndOfStreamException) { return 0; }
    }
    public static void Probe()
    {
        var d = RuleData.Now; Console.WriteLine($"{d.cards.Count} Karten, {d.scripts.Count} Skripte"); using var c = new NativeCore(d);
        c.Create(new ulong[] { 1, 2, 3, 4 }, 0xD0700, 8000, 5, 1); var ids = new uint[] { d.Code(98045062, false), 23205979, 5318639, 97017120 };
        for (int t = 0; t < 2; t++) for (int i = 0; i < 40; i++) c.Add(t, ids[i % 4], t, 1, 0, 8); c.Start();
        for (int i = 0; i < 40; i++) { int s = c.Process(out var m); Console.WriteLine(s + ": " + BitConverter.ToString(m).Substring(0, Math.Min(300, Math.Max(0, m.Length * 3 - 1)))); if (s != 2) break; }
        Console.WriteLine(BitConverter.ToString(c.QueryLocation(0x1 | 0x100 | 0x200, 0, 2))); Console.WriteLine(string.Join("|", c.Run("Debug.Message(Duel.GetFieldGroupCount(0,LOCATION_HAND,0))"))); string Deck() => string.Join(",", c.Run("local t={} for i=0,39 do local c=Duel.GetFieldCard(0,LOCATION_DECK,i) if c then t[#t+1]=c:GetCode()%1000 end end Debug.Message(table.concat(t,','))")); Console.WriteLine(Deck());
        Console.WriteLine(string.Join("|", c.Run("local c=Duel.GetFieldCard(0,LOCATION_DECK,3) Duel.MoveToDeckTop(c) Debug.Message('oben')")) + " " + string.Join(" ", c.Errors())); Console.WriteLine(Deck()); c.Answer(BitConverter.GetBytes(7)); c.Process(out var after); Console.WriteLine("danach " + BitConverter.ToString(after));
        var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 20; i++) { using var k = new NativeCore(d); k.Create(new ulong[] { 1, 2, 3, 4 }, 0xD0700, 8000, 5, 1); } Console.WriteLine("leeres Duell: " + w.ElapsedMilliseconds / 20.0 + " ms");
        w.Restart(); for (int i = 0; i < 20; i++) { using var k = new NativeCore(d); k.Create(new ulong[] { 1, 2, 3, 4 }, 0xD0700, 8000, 5, 1); for (int t = 0; t < 2; t++) for (int j = 0; j < 40; j++) k.Add(t, ids[j % 4], t, 1, 0, 8); k.Start(); k.Process(out _); } Console.WriteLine("mit Karten: " + w.ElapsedMilliseconds / 20.0 + " ms");
        Console.WriteLine("Fehler: " + string.Join("\n", c.Errors()));
    }
}
