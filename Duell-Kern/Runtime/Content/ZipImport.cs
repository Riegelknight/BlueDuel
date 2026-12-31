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
    /// Takes Duell-Artworks*.zip and Duell-Models-Quest*.zip (or -Pico) out of the headset's Download folder: checks them,
    /// unpacks them into the game's own folder and only then deletes the ZIP. Any other file is never touched.
    /// </summary>
    public static class ZipImport
    {
        public class Pack { public string title, folder, what; public string[] names, ext; }
        public static readonly Pack Artworks = new Pack { title = "Duell-Artworks", what = "files.pics", names = new[] { "duell-artworks", "riftduel-artworks" }, folder = "Karten/", ext = new[] { ".jpg", ".png" } };
        /// <summary>Packs made by Unity: Quest and Pico have different versions, so each has its own. The one of the PC program (Packer~, Duell-Models-BlueDuel) fits both.</summary>
        public static readonly Pack Models = new Pack { title = "Duell-Models-" + Headset.Kind, what = "files.mons", names = new[] { "duell-models-" + Headset.Kind.ToLowerInvariant(), "duell-models-blueduel" }, folder = "Modelle/", ext = new[] { ".bundle", RawModel.Ext, ".txt" } };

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
            var n = Path.GetFileName(file).ToLowerInvariant();
            var start = p.names.FirstOrDefault(n.StartsWith); if (start == null || !n.EndsWith(".zip")) return false;
            char next = n[start.Length];
            return next == '.' || next == '-' || next == '_' || next == ' ' || next == '(';
        }
        public static List<string> Find(Pack p)
        {
            var l = new List<string>();
            foreach (var d in Folders())
                try { if (Directory.Exists(d)) l.AddRange(Directory.GetFiles(d).Where(f => NameFits(p, f))); }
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
            float part = 0f; string error = null; bool finished = false, removed = false;
            var t = new Thread(() =>
            {
                try { Unpack(p, zip, root, x => part = x); try { File.Delete(zip); removed = !File.Exists(zip); } catch (Exception e) { Debug.LogWarning("[Duell] ZIP bleibt liegen: " + e.Message); } }
                catch (Exception e) { error = e.Message; Debug.LogWarning("[Duell] " + zip + ": " + e); }
                finished = true;
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
            t.Start();
            while (!finished) { Part = part; Now = Txt.Of("files.unpack", Txt.Of(p.what), Mathf.FloorToInt(part * 100)); yield return null; }
            if (error != null) say(Txt.Of("files.bad", Path.GetFileName(zip), error)); else if (!removed) say(Txt.Of("files.kept", p.title + ".zip"));
            done(error == null);
        }

        /// <summary>Everything lands in a side folder first; the game's files change only after every entry was checked.</summary>
        public static void Unpack(Pack p, string zip, string root, Action<float> progress)
        {
            string side = Path.Combine(root, "_neu_" + p.folder.TrimEnd('/')), goal = Path.Combine(root, p.folder.TrimEnd('/'));
            if (Directory.Exists(side)) Directory.Delete(side, true);
            Directory.CreateDirectory(side);
            try
            {
                using (var z = ZipFile.OpenRead(zip))
                {
                    var take = new List<(ZipArchiveEntry e, string name)>(); var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); long total = 0;
                    foreach (var e in z.Entries)
                    {
                        var full = e.FullName.Replace('\\', '/'); var name = Path.GetFileName(full);
                        if (name == "" || !p.ext.Contains(Path.GetExtension(name).ToLowerInvariant())) continue;
                        if (("/" + full).IndexOf("/" + p.folder, StringComparison.OrdinalIgnoreCase) < 0 || !names.Add(name)) continue;
                        take.Add((e, name)); total += e.Length;
                    }
                    if (take.Count == 0) throw new InvalidDataException("Kein Ordner " + p.folder + " mit " + string.Join("/", p.ext));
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
                Directory.CreateDirectory(goal); if (p == Models) Merge(side, goal);
                foreach (var f in Directory.GetFiles(side))
                {
                    var to = Path.Combine(goal, Path.GetFileName(f));
                    if (File.Exists(to)) File.Delete(to); string other = to.EndsWith(".bundle") ? Path.ChangeExtension(to, RawModel.Ext) : to.EndsWith(RawModel.Ext) ? Path.ChangeExtension(to, ".bundle") : null; if (other != null && File.Exists(other)) File.Delete(other);      // a card has one model: the one that came last
                    File.Move(f, to);
                }
            }
            finally { try { Directory.Delete(side, true); } catch (IOException) { } }
        }
        /// <summary>A pack with only a few new models must not lose the list of the ones already there: old lines stay, except for the models this pack brings.</summary>
        static void Merge(string side, string goal)
        {
            string a = Path.Combine(goal, "lokal.txt"), b = Path.Combine(side, "lokal.txt"); if (!File.Exists(a)) return;
            var fresh = File.Exists(b) ? File.ReadAllLines(b) : new string[0]; bool New(string l) { var n = l.Split(' ')[0]; return File.Exists(Path.Combine(side, n + ".bundle")) || File.Exists(Path.Combine(side, n + RawModel.Ext)) || fresh.Any(x => x.Split(' ')[0] == n); }
            File.WriteAllLines(b, File.ReadAllLines(a).Where(l => l != "" && !New(l)).Concat(fresh).ToArray());
        }
        static long FreeBytes(string dir)
        {
            try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dir))).AvailableFreeSpace; }
            catch (Exception) { return -1; }
        }
    }
}
