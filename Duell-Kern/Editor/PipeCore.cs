using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Duell.Rules;
using UnityEditor;

namespace Duell.EditorTools
{
    /// <summary>
    /// The rules core in the Unity editor. For Windows it exists only as a 32 bit library, which the editor cannot load: Tests~/RegelTest ("kern") runs it as a small program of its own
    /// and is asked through its standard input. On a headset the game uses the library itself (NativeCore).
    /// </summary>
    public class PipeCore : ICore
    {
        [InitializeOnLoadMethod] static void Use() { Rules.Duel.Make = _ => new PipeCore(); Rules.Duel.Cheap = false; }
        static string Root => UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(PipeCore).Assembly).resolvedPath;
        static string root; readonly Process p; readonly BinaryWriter w; readonly BinaryReader r; readonly List<string> errors = new List<string>();
        [InitializeOnLoadMethod] static void Where() => root = Root;

        public PipeCore()
        {
            var dll = Path.Combine(Path.GetTempPath(), "duellregeltest", "bin", "net10.0", "RegelTest.dll"); if (!File.Exists(dll)) throw new FileNotFoundException("Erst bauen: dotnet build -c Release in Tests~/RegelTest", dll);
            p = System.Diagnostics.Process.Start(new ProcessStartInfo(@"C:\Program Files (x86)\dotnet\dotnet.exe", $"\"{dll}\" \"{root}\" kern") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true });
            w = new BinaryWriter(p.StandardInput.BaseStream); r = new BinaryReader(p.StandardOutput.BaseStream);
        }
        BinaryReader Ask() { w.Flush(); return r; }
        byte[] Bytes() => r.ReadBytes(r.ReadInt32());
        void Lines(List<string> l) { for (int n = r.ReadInt32(); n > 0; n--) l.Add(r.ReadString()); }
        public void Create(ulong[] seed, ulong flags, uint lp, uint hand, uint draw) { w.Write((byte)1); foreach (var s in seed) w.Write(s); w.Write(flags); w.Write(lp); w.Write(hand); w.Write(draw); }
        public void Add(int team, uint code, int player, uint loc, uint seq, uint pos) { w.Write((byte)2); w.Write(team); w.Write(code); w.Write(player); w.Write(loc); w.Write(seq); w.Write(pos); }
        public void Start() => w.Write((byte)3);
        public int Process(out byte[] m) { w.Write((byte)4); int s = Ask().ReadInt32(); m = Bytes(); Lines(errors); return s; }
        public void Answer(byte[] a) { w.Write((byte)5); w.Write(a.Length); w.Write(a); }
        public byte[] QueryLocation(uint flags, int player, uint loc) { w.Write((byte)6); w.Write(flags); w.Write(player); w.Write(loc); Ask(); return Bytes(); }
        public List<string> Run(string lua) { w.Write((byte)7); w.Write(lua); Ask(); var l = new List<string>(); Lines(l); return l; }
        public List<string> Errors() { var l = new List<string>(errors); errors.Clear(); return l; }
        public void Dispose() { try { p.Kill(); } catch (System.Exception) { } p.Dispose(); }
    }
}
