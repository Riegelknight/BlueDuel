using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Takes what lies in the headset's Download folder, just as it came from the net or the PC: the archive with the 3D models of Cross Duel, the hologram folders of YGO Omega, a single file named like a card (its monster or its picture),
    /// and BlueDuel-Inhalt*.zip, the whole content of another headset. Only what the game really has in its own folder is deleted from Download, any other file is never touched.
    /// </summary>
    public static class ZipImport
    {
        public class Pack { public string title, what; public string[] names = new string[0], ext = new string[0]; }
        /// <summary>Folders Karten (.jpg, .png) and Modelle (.bdm, lokal.txt), as the game itself keeps them.</summary>
        public static readonly Pack Content = new Pack { title = "BlueDuel-Inhalt", what = "files.all", names = new[] { "blueduel-inhalt", "blueduel-content" } };
        /// <summary>The models of Cross Duel as they come from the net, "Cross Duel Models (2.0).rar": the game makes its own files out of them.</summary>
        public static readonly Pack Cross = new Pack { title = "Cross Duel Models", what = "files.mons", names = new[] { "crossduel" } };
        /// <summary>The folders "holograms0" and so on out of an installed YGO Omega, see Cutout.</summary>
        public static readonly Pack Holos = new Pack { title = "YGO Omega", what = "files.holos" };
        /// <summary>One file for one card: "Dark Magician.glb" (.fbx, or a .zip/.rar with the model and its pictures) is its monster, "46986414.jpg" (.png) its picture.</summary>
        public static readonly Pack Own = new Pack { title = "", what = "files.mons", ext = new[] { ".glb", ".fbx", ".zip", ".rar" } };
        static bool IsPicture(string n) => n.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
        /// <summary>A duel is on: making models waits for its end, unpacking a ZIP does not.</summary>
        public static Func<bool> InDuel = () => false;

        public static IEnumerable<string> Folders()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            yield return "/storage/emulated/0/Download";
#endif
            yield return Application.persistentDataPath;
        }

        /// <summary>The name must start with the pack name, then nothing or "-", "_", " ", "(" and end with .zip.</summary>
        public static bool NameFits(Pack p, string file)
        {
            var n = Path.GetFileName(file).ToLowerInvariant(); if (p == Own) return (p.ext.Contains(Path.GetExtension(n)) || IsPicture(n)) && Library.CardOf(file, IsPicture(n)) != 0; if (p == Cross) return (n.EndsWith(".rar") || n.EndsWith(".zip")) && new string(n.Where(char.IsLetterOrDigit).ToArray()).Contains(p.names[0]);
            if (p == Holos) return false; var start = p.names.FirstOrDefault(n.StartsWith); if (start == null || !n.EndsWith(".zip")) return false;
            char next = n[start.Length];
            return next == '.' || next == '-' || next == '_' || next == ' ' || next == '(';
        }
        public static List<string> Find(Pack p)
        {
            var l = new List<string>();
            foreach (var d in Folders())
                try { if (p == Holos) { if (Cutout.Find(d).Count > 0) l.Add(d); } else if (Directory.Exists(d)) l.AddRange(Directory.GetFiles(d).Where(f => NameFits(p, f))); }
                catch (Exception e) { Debug.LogWarning("[Duell] Ordner " + d + ": " + e.Message); }
            return l;
        }

        // ------------------------------------------------------------------ permission for the Download folder
        static int android;
        /// <summary>Android API level: Quest 3 has 34, Pico 4 has 29. Older versions ask for other permissions.</summary>
        public static int Android { get { if (android == 0) { try { using var v = new AndroidJavaClass("android.os.Build$VERSION"); android = v.GetStatic<int>("SDK_INT"); } catch (Exception) { android = 34; } } return android; } }
        /// <summary>For the tests.</summary>
        public static bool? FakeAccess;
        public static bool Access
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (Android < 30) return UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.ExternalStorageWrite);
                try { using var env = new AndroidJavaClass("android.os.Environment"); return env.CallStatic<bool>("isExternalStorageManager"); }
                catch (Exception e) { Debug.LogWarning("[Duell] Dateizugriff: " + e.Message); return false; }
#else
                return FakeAccess ?? true;
#endif
            }
        }
        public static void AskAccess()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Android < 30) { UnityEngine.Android.Permission.RequestUserPermissions(new[] { UnityEngine.Android.Permission.ExternalStorageRead, UnityEngine.Android.Permission.ExternalStorageWrite }); return; }
            using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var act = up.GetStatic<AndroidJavaObject>("currentActivity");
            using var uri = new AndroidJavaClass("android.net.Uri").CallStatic<AndroidJavaObject>("parse", "package:" + Application.identifier);
            foreach (var name in new[] { "android.settings.MANAGE_APP_ALL_FILES_ACCESS_PERMISSION", "android.settings.MANAGE_ALL_FILES_ACCESS_PERMISSION" })
                try
                {
                    using var i = name.Contains("_APP_") ? new AndroidJavaObject("android.content.Intent", name, uri) : new AndroidJavaObject("android.content.Intent", name);
                    act.Call("startActivity", i); return;
                }
                catch (Exception e) { Debug.LogWarning("[Duell] " + name + ": " + e.Message); }
#endif
        }

        // ------------------------------------------------------------------ unpacking
        /// <summary>What is being unpacked right now and how much of it is done, 0 to 1.</summary>
        public static string Now { get; private set; } = ""; public static float Part { get; private set; }
        /// <summary>Unpacks one ZIP in the background, behind everything the game itself has to do. say is only called when something was not right.</summary>
        public static IEnumerator Take(Pack p, string zip, string root, Action<string> say, Action<bool> done)
        {
            string called = p == Holos ? p.title : Path.GetFileName(zip); float part = 0f; string error = null; bool finished = false, removed = false, wait = false; var codes = p == Cross ? Codes() : null; int card = p == Own ? Library.CardOf(zip) : 0; var mons = p == Holos ? Figures() : null; if (p == Cross || p == Own) ModelMaker.Decode = Decode;
            var t = new Thread(() =>
            {
                try { if (p == Cross) Convert_(zip, root, codes, x => part = x, () => Volatile.Read(ref wait)); else if (p == Own) Single(zip, card, root); else if (p == Holos) { Holos_(zip, root, mons, x => part = x, () => Volatile.Read(ref wait)); removed = true; return; } else Unpack(zip, root, x => part = x); try { File.Delete(zip); removed = !File.Exists(zip); } catch (Exception e) { Debug.LogWarning("[Duell] ZIP bleibt liegen: " + e.Message); } }
                catch (Exception e) { error = e.Message; Debug.LogWarning("[Duell] " + zip + ": " + e); }
                finally { finished = true; }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
            t.Start();
            while (!finished) { Decode_(); Volatile.Write(ref wait, InDuel()); Part = part; Now = Txt.Of("files.unpack", Txt.Of(p.what), Mathf.FloorToInt(part * 100)); yield return null; }
            if (error != null) say(Txt.Of("files.bad", called, error)); else if (!removed) say(Txt.Of("files.kept", called));
            done(error == null);
        }

        /// <summary>Everything lands in a side folder first; the game's files change only after every entry was checked.</summary>
        public static void Unpack(string zip, string root, Action<float> progress)
        {
            string side = Path.Combine(root, "_neu_Inhalt"); var folders = new[] { "Karten", "Modelle" };
            if (Directory.Exists(side)) Directory.Delete(side, true);
            foreach (var d in folders) Directory.CreateDirectory(Path.Combine(side, d));
            try
            {
                using (var z = ZipFile.OpenRead(zip))
                {
                    var take = new List<(ZipArchiveEntry e, string name)>(); var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); long total = 0;
                    foreach (var e in z.Entries)
                    {
                        var full = e.FullName.Replace('\\', '/'); var name = Path.GetFileName(full);
                        string end = Path.GetExtension(name).ToLowerInvariant(); var d = folders.FirstOrDefault(x => ("/" + full).IndexOf("/" + x + "/", StringComparison.OrdinalIgnoreCase) >= 0); if (name == "" || d == null || !(d == "Karten" ? end == ".jpg" || end == ".png" : end == RawModel.Ext || name == "lokal.txt") || !names.Add(d + "/" + name)) continue;
                        take.Add((e, d + "/" + name)); total += e.Length;
                    }
                    if (take.Count == 0) throw new InvalidDataException("Kein Ordner Karten oder Modelle");
                    long free = FreeBytes(root);
                    if (free >= 0 && free < total + (100L << 20)) throw new IOException(Txt.Of("files.space", (total >> 20) + 100));
                    var buf = new byte[1 << 17]; long sum = 0;
                    foreach (var (e, name) in take)
                    {
                        long n = 0;
                        using (var a = e.Open()) using (var b = File.Create(Path.Combine(side, name)))
                            for (int k; (k = a.Read(buf, 0, buf.Length)) > 0;) { b.Write(buf, 0, k); n += k; }
                        if (n != e.Length) throw new InvalidDataException(name + " ist unvollstaendig");
                        sum += n; progress(total == 0 ? 1f : (float)((double)sum / total));
                    }
                }
                foreach (var d in folders) if (Directory.GetFiles(Path.Combine(side, d)).Length > 0) Settle(d == "Modelle", Path.Combine(side, d), Path.Combine(root, d));
            }
            finally { try { Directory.Delete(side, true); } catch (IOException) { } }
        }
        static void Settle(bool models, string side, string goal)
        {
            Directory.CreateDirectory(goal); if (models) Merge(side, goal);
            foreach (var f in Directory.GetFiles(side))
            {
                var to = Path.Combine(goal, Path.GetFileName(f));
                if (File.Exists(to)) File.Delete(to); File.Move(f, to);
            }
        }
        /// <summary>One monster or one picture, it takes the place of the one the card had.</summary>
        public static void Single(string file, int card, string root)
        {
            if (IsPicture(file))
            {
                var d = File.ReadAllBytes(file); bool jpg = d.Length > 100 && d[0] == 0xFF && d[1] == 0xD8, png = d.Length > 100 && d[0] == 0x89 && d[1] == 'P'; if (!jpg && !png) throw new InvalidDataException("kein Bild"); string art = Path.Combine(root, "Karten"), to = Path.Combine(art, card + (jpg ? ".jpg" : ".png")); Directory.CreateDirectory(art);
                File.WriteAllBytes(to + ".neu", d); foreach (var e in new[] { ".jpg", ".png" }) File.Delete(Path.Combine(art, card + e)); File.Move(to + ".neu", to); return;
            }
            string side = Path.Combine(root, "_neu_Eigen"); if (Directory.Exists(side)) Directory.Delete(side, true); Directory.CreateDirectory(side);
            try { string line = ModelMaker.One(file, card, side, x => Debug.LogWarning("[Duell] " + x)); File.WriteAllLines(Path.Combine(side, "lokal.txt"), new[] { line }); Settle(true, side, Path.Combine(root, "Modelle")); } finally { try { Directory.Delete(side, true); } catch (IOException) { } }
        }
        /// <summary>Whose holograms are wanted: of every picture that does not belong to a spell or trap.</summary>
        public static HashSet<int> Figures() { Cutout.Jpg = (c, w, h) => ImageConversion.EncodeArrayToJPG(Turned(c, w, h), UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8_SRGB, (uint)w, (uint)h, 0, 79); Cutout.Png = (c, w, h) => ImageConversion.EncodeArrayToPNG(Turned(c, w, h), UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8_SRGB, (uint)w, (uint)h); return new HashSet<int>(ArtLoad.Ids.Where(i => !(Library.Get(i) is Rules.CardDef d) || d.IsMonster)); }
        /// <summary>Unity counts the rows from below.</summary>
        static byte[] Turned(byte[] c, int w, int h) { var r = new byte[c.Length]; for (int y = 0; y < h; y++) Buffer.BlockCopy(c, y * w * 3, r, (h - 1 - y) * w * 3, w * 3); return r; }
        /// <summary>One bundle after the other; each is deleted as soon as its figures are there, so the next start goes on where it was.</summary>
        public static void Holos_(string folder, string root, HashSet<int> wanted, Action<float> progress, Func<bool> hold)
        {
            string art = Path.Combine(root, "Karten"); Directory.CreateDirectory(art); var files = Cutout.Find(folder); int done = 0; Exception bad = null; long free = FreeBytes(root), need = 300L << 20; if (free >= 0 && free < need) throw new IOException(Txt.Of("files.space", need >> 20));
            foreach (var f in files)
            {
                try { Cutout.Make(f, wanted, art, 3, x => progress((done + x) / files.Count), hold, x => Debug.LogWarning("[Duell] Hologramm " + x)); string d = Path.GetDirectoryName(f), up = Path.GetDirectoryName(d); File.Delete(f); File.Delete(Path.Combine(d, "__info")); foreach (var x in new[] { d, up, Path.GetDirectoryName(up) }) if (x.Length > folder.Length && Directory.Exists(x) && !Directory.EnumerateFileSystemEntries(x).Any()) Directory.Delete(x); }
                catch (IOException e) when (!(e is EndOfStreamException)) { throw; } catch (Exception e) { bad = e; Debug.LogWarning("[Duell] " + f + ": " + e); } progress(++done / (float)files.Count);
            }
            if (bad != null) throw bad;
        }
        /// <summary>Models from before there was one file for all headsets: no version of the game reads them any more.</summary>
        public static void Tidy(string root) { var d = Path.Combine(root, "Modelle"); try { if (Directory.Exists(d)) foreach (var f in Directory.GetFiles(d, "*.bundle")) File.Delete(f); } catch (Exception e) { Debug.LogWarning("[Duell] " + e.Message); } }
        // a JPEG can only be read by Unity, on its main thread: the thread that makes the model asks, Take answers
        static byte[] asked; static Picture answer; static readonly AutoResetEvent ready = new AutoResetEvent(false);
        static Picture Decode(byte[] d) { ready.Reset(); answer = null; Volatile.Write(ref asked, d); return ready.WaitOne(20000) ? answer : null; }
        static void Decode_()
        {
            var d = Volatile.Read(ref asked); if (d == null) return; asked = null; var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try { if (!t.LoadImage(d)) return; var c = t.GetPixels32(); var p = new Picture(t.width, t.height); for (int y = 0, o = 0; y < p.h; y++) for (int x = 0; x < p.w; x++) { var q = c[(p.h - 1 - y) * p.w + x]; p.rgb[o++] = q.r; p.rgb[o++] = q.g; p.rgb[o++] = q.b; } answer = p; }
            catch (Exception e) { Debug.LogWarning("[Duell] Bild: " + e.Message); } finally { UnityEngine.Object.Destroy(t); ready.Set(); }
        }
        public static Dictionary<string, int> Codes() => Resources.Load<TextAsset>("CrossDuel").text.Split('\n').Select(l => l.Trim().Split(' ')).Where(x => x.Length > 1 && x[0].Length == 5 && int.TryParse(x[0], out _)).ToDictionary(x => x[0], x => int.Parse(x[1]));
        /// <summary>Cross Duel: the side folder belongs to this one archive and stays when the game is closed meanwhile, the next start goes on where it was.</summary>
        public static void Convert_(string archive, string root, Dictionary<string, int> codes, Action<float> progress, Func<bool> hold)
        {
            string side = Path.Combine(root, "_neu_CrossDuel_1_" + new FileInfo(archive).Length), goal = Path.Combine(root, "Modelle"); Directory.CreateDirectory(root); foreach (var d in Directory.GetDirectories(root, "_neu_CrossDuel_*")) if (d != side) Directory.Delete(d, true);
            long free = FreeBytes(root), need = 300L << 20; if (free >= 0 && free < need) throw new IOException(Txt.Of("files.space", need >> 20)); Directory.CreateDirectory(side);
            var own = ModelMaker.Make(archive, codes, side, progress, hold, x => Debug.LogWarning("[Duell] Cross Duel " + x)); foreach (var f in Directory.GetFiles(side, "*.halb")) File.Delete(f); File.WriteAllLines(Path.Combine(side, "lokal.txt"), own.ToArray()); Settle(true, side, goal); Directory.Delete(side, true);
        }
        /// <summary>A pack with only a few new models must not lose the list of the ones already there: old lines stay, except for the models this pack brings.</summary>
        static void Merge(string side, string goal)
        {
            string a = Path.Combine(goal, "lokal.txt"), b = Path.Combine(side, "lokal.txt"); if (!File.Exists(a)) return;
            var fresh = File.Exists(b) ? File.ReadAllLines(b) : new string[0]; bool New(string l) { var n = l.Split(' ')[0]; return File.Exists(Path.Combine(side, n + RawModel.Ext)) || fresh.Any(x => x.Split(' ')[0] == n); }
            File.WriteAllLines(b, File.ReadAllLines(a).Where(l => l != "" && !New(l)).Concat(fresh).ToArray());
        }
        static long FreeBytes(string dir)
        {
            try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dir))).AvailableFreeSpace; }
            catch (Exception) { return -1; }
        }
    }
}
