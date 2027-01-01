using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace Duell
{
    /// <summary>
    /// The card pictures come from the net (YGOPRODeck) once, after the very first start. As soon as the whole list was gone through, that is written down and the game never goes online again: not when a picture is missing
    /// (some do not exist there), not after an update. Only uninstalling forgets it. Without a connection everything works as well, then the next start tries again. Duels never use it.
    /// </summary>
    public static class ArtLoad
    {
        const string Source = "https://images.ygoprodeck.com/images/cards_cropped/"; const float Pause = .13f; const int Enough = 90;      // at most 8 pictures a second, the site blocks above 20
        static string Done_ => Path.Combine(Library.Root, "bilder-fertig.txt"); static string Begun => Path.Combine(Library.Root, "bilder-angefangen.txt");      // the second one lists the cards without a picture there
        public static bool Running { get; private set; } public static float Part { get; private set; }
        /// <summary>For the tests: number of the card -> answer of the site (code as in HTTP, 0 = no connection). In the editor nothing is loaded without it.</summary>
        public static Func<int, (long code, byte[] data)> Fake; public static float FakePause = 0;
        static int[] ids; public static int[] Ids => ids ??= Resources.Load<TextAsset>("Bilder").text.Split('\n').Select(l => int.TryParse(l.Trim(), out int i) ? i : 0).Where(i => i > 0).ToArray();
        static string At(int id) => Path.Combine(Library.ArtDir, id + ".jpg"); static bool There(int id) => File.Exists(At(id)) || File.Exists(Path.Combine(Library.ArtDir, id + ".png"));

        /// <summary>Never again? Pictures that came by ZIP or were there before count, unless a download has begun: that one has to get to its end.</summary>
        public static bool Done
        {
            get
            {
                if (!Library.HasArt) return false; if (File.Exists(Done_)) return true; if (File.Exists(Begun)) return false;
                if (Ids.Count(There) * 100L < Ids.Length * (long)Enough) return false; Finish(); return true;
            }
        }
        static void Finish() { Directory.CreateDirectory(Library.Root); File.WriteAllText(Done_, "Alle Kartenbilder sind da. Das Spiel geht nie wieder ins Internet."); if (File.Exists(Begun)) File.Delete(Begun); }

        /// <summary>say: why it stopped, or "" when all is there. Nothing happens when it is done already or runs.</summary>
        public static void Start(Func<bool> inDuel, Action<string> say)
        {
#if UNITY_EDITOR
            if (Fake == null) return;
#endif
            try { if (Running || Done) return; Directory.CreateDirectory(Library.ArtDir); if (!File.Exists(Begun)) File.WriteAllText(Begun, ""); } catch (Exception e) { Debug.LogWarning("[Duell] Kartenbilder: " + e.Message); return; }
            Running = true; Part = 0; Runner.I.StartCoroutine(Load(inDuel, say));
        }
        class Job { public int id; public UnityWebRequest web; public long code; public byte[] data; }
        static IEnumerator Load(Func<bool> inDuel, Action<string> say)
        {
            var none = new HashSet<int>(); string stop = null; try { foreach (var l in File.ReadAllLines(Begun)) if (int.TryParse(l, out int i)) none.Add(i); } catch (Exception e) { stop = e.Message; }
            var first = new HashSet<int>(Deck.Samples.SelectMany(d => d.main.Concat(d.extra))); var open = new Queue<int>(Ids.Where(i => !none.Contains(i) && !There(i)).OrderBy(i => first.Contains(i) ? 0 : 1)); int all = Ids.Length, left = open.Count, bad = 0, shown = -1; var again = new List<int>(); var run = new List<Job>(); bool second = false; float next = 0;
            while (stop == null)
            {
                if (open.Count == 0 && run.Count == 0) { if (second || again.Count == 0) break; second = true; foreach (int i in again) open.Enqueue(i); again.Clear(); }      // what failed alone gets a second try, then it is as it is
                if (open.Count > 0 && run.Count < 4 && Time.unscaledTime >= next)
                {
                    int id = open.Dequeue(); next = Time.unscaledTime + (Fake != null ? FakePause : Pause); var j = new Job { id = id };
                    if (There(id)) { left--; continue; }      // a ZIP brought it meanwhile
                    if (Fake != null) (j.code, j.data) = Fake(id); else { j.web = UnityWebRequest.Get(Source + id + ".jpg"); j.web.timeout = 30; j.web.redirectLimit = 2; j.web.SendWebRequest(); } run.Add(j);
                }
                for (int i = run.Count - 1; i >= 0 && stop == null; i--)
                {
                    var j = run[i]; if (j.web != null) { if (!j.web.isDone) continue; j.code = j.web.responseCode; j.data = j.web.result == UnityWebRequest.Result.Success ? j.web.downloadHandler.data : null; j.web.Dispose(); j.web = null; } run.RemoveAt(i);
                    try
                    {
                        if (j.code == 200 && j.data != null && j.data.Length > 1000 && j.data[0] == 0xFF && j.data[1] == 0xD8) { File.WriteAllBytes(At(j.id) + ".neu", j.data); if (!There(j.id)) File.Move(At(j.id) + ".neu", At(j.id)); else File.Delete(At(j.id) + ".neu"); bad = 0; left--; }
                        else if (j.code == 404) { File.AppendAllText(Begun, j.id + "\n"); bad = 0; left--; }
                        else if (j.code == 403 || j.code == 429) stop = Txt.Of("art.busy");
                        else { Debug.LogWarning("[Duell] Kartenbild " + j.id + ": " + j.code); again.Add(j.id); if (++bad >= 4) stop = Txt.Of("art.offline"); else next = Time.unscaledTime + (Fake != null ? 0 : 3 * bad); }
                    }
                    catch (Exception e) { Debug.LogWarning("[Duell] Kartenbilder: " + e.Message); stop = Txt.Of("art.disk"); }
                }
                Part = 1 - left / (float)all; int step = (int)(Part * 10); if (step != shown && !inDuel()) { if (shown >= 0) Library.FilesChanged(); shown = step; } yield return null;
            }
            foreach (var j in run) if (j.web != null) { j.web.Abort(); j.web.Dispose(); }
            if (stop == null) try { if (Library.HasArt) Finish(); else stop = Txt.Of("art.offline"); } catch (Exception e) { Debug.LogWarning("[Duell] Kartenbilder: " + e.Message); stop = Txt.Of("art.disk"); }
            Running = false; Library.FilesChanged(); say(stop ?? "");
        }
    }
}
