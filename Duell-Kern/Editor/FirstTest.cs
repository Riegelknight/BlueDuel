using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Duell.Rules;
using UnityEditor;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>The very first start: "-nur laden". The ZIPs lie in Download, nothing is unpacked yet, and the player does not wait for it.</summary>
    public static partial class PlayTest
    {
        [MenuItem("Duell/Erster Start")]
        public static void First() { SessionState.SetBool(OnlyShows, false); SessionState.SetBool(OnlyGrips, false); SessionState.SetBool(OnlyModels, true); Begin(); }
        static IEnumerator First_(Transform cam)
        {
            const BindingFlags all = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static; IEnumerator i; soft = true; bool Busy() => (bool)Get(game.menu, "busy"); string Note_() => ((FileNote)Get(game.menu, "note"))?.Shown ?? ""; string data = Application.persistentDataPath; double end = EditorApplication.timeSinceStartup + 30;
            Must(!Library.HasModels && !Library.HasArt, "Erster Start: es ist noch nichts entpackt"); while (!Busy() && EditorApplication.timeSinceStartup < end) yield return null; i = Frames(3); while (i.MoveNext()) yield return null;
            Must(Busy() && game.menu.Page == Page.Closed && Note_().Contains("%"), "Es lädt, kein Fenster davor, über der Disk steht: " + Note_()); Must(game.arm.root.gameObject.activeInHierarchy && game.arm.menu.root.gameObject.activeInHierarchy, "Duel Disk und Menü sind sofort da"); look = 34; i = Frames(3); while (i.MoveNext()) yield return null; Shot("laden"); look = 14;
            i = Poke(game.arm.menu, "Menü beim Laden"); while (i.MoveNext()) yield return null; Must(game.menu.Page == Page.Main, "Menü geht beim Laden auf" + (Busy() ? "" : " (Laden war schon fertig)")); look = 34; i = Wait(.7f); while (i.MoveNext()) yield return null; Shot("laden-menue"); look = 14; game.menu.Show(Page.Closed);
            end = EditorApplication.timeSinceStartup + 90; while (Busy() && EditorApplication.timeSinceStartup < end) yield return null; i = Frames(3); while (i.MoveNext()) yield return null; Must(!Busy() && Library.HasArt && Library.HasModels && Note_() == Txt.Of("files.ready"), "Fertig geladen: " + Note_()); Must(game.menu.Page == Page.Closed, "Nichts muss weggedrückt werden"); look = 34; i = Frames(3); while (i.MoveNext()) yield return null; Shot("laden-fertig"); look = 14; i = Wait(5.5f); while (i.MoveNext()) yield return null; Must(Note_() == "", "Die Meldung geht von selbst weg");

            // a duel while the large pack is still being unpacked: it begins, goes on, and at the end nothing stands before the eyes
            var big = Path.Combine(data, "Duell-Artworks-Edison.zip"); var copy = System.Threading.Tasks.Task.Run(() => { File.Delete(big); long sum = 0; using (var from = System.IO.Compression.ZipFile.OpenRead(DuellBuild.Out + "/Duell-Artworks-Edison.zip")) using (var to = System.IO.Compression.ZipFile.Open(big, System.IO.Compression.ZipArchiveMode.Create)) foreach (var e in from.Entries.Where(e => e.FullName.EndsWith(".jpg"))) { if ((sum += e.Length) > 220L << 20) break; using (var a = e.Open()) using (var b = to.CreateEntry(e.FullName, System.IO.Compression.CompressionLevel.NoCompression).Open()) a.CopyTo(b); } }); while (!copy.IsCompleted) yield return null; game.OpenRival(); i = Wait(1.2f); while (i.MoveNext()) yield return null; game.menu.CheckFiles(false); i = Frames(4); while (i.MoveNext()) yield return null; Must(Busy() && Note_().Contains("%"), "Auch im Raum lädt es weiter: " + Note_()); look = 34; i = Wait(.5f); while (i.MoveNext()) yield return null; Shot("laden-raum"); look = 14;
            game.SetReady(true); i = Wait(1); while (i.MoveNext()) yield return null; Must(game.InDuel && Busy(), "Duell gegen die KI beginnt, während es lädt"); Must(Note_() == "", "Im Duell steht nichts über der Disk"); end = EditorApplication.timeSinceStartup + 90; while (Busy() && EditorApplication.timeSinceStartup < end) yield return null; i = Wait(1); while (i.MoveNext()) yield return null; Must(!Busy() && game.InDuel && game.menu.Page == Page.Closed && !File.Exists(big), "Fertig geladen mitten im Duell: es geht einfach weiter"); game.Disconnect(); i = Wait(7); while (i.MoveNext()) yield return null; game.menu.Show(Page.Closed);

            // something is missing: two cards on the disk and why
            string Aside(string d) { var to = d + "-weg"; if (Directory.Exists(to)) Directory.Delete(to, true); Directory.Move(d, to); Library.FilesChanged(); return to; } var away = Aside(Library.ModelDir); game.menu.CheckFiles(false); i = Wait(1.2f); while (i.MoveNext()) yield return null; Must(game.menu.Page == Page.Files && Note_().Contains(ZipImport.Models.title), "Modelle fehlen: " + Note_().Replace("\n", " | ")); look = 34; i = Frames(3); while (i.MoveNext()) yield return null; Shot("laden-fehlt"); look = 14;
            i = Poke(Key(Txt.Of("files.search")), "Erneut suchen"); while (i.MoveNext()) yield return null; i = Wait(1); while (i.MoveNext()) yield return null; Must(game.menu.Page == Page.Files, "Immer noch nichts da: die Frage steht wieder da"); i = Poke(Key(Txt.Of("files.skip")), "Ohne weiter"); while (i.MoveNext()) yield return null; Must(game.menu.Page == Page.Closed && Note_() == "", "Ohne weiter: alles weg"); game.menu.CheckFiles(false); i = Wait(1); while (i.MoveNext()) yield return null; Rig.FakeButton = Btn.B; i = Frames(4); while (i.MoveNext()) yield return null; Rig.FakeButton = null; i = Frames(4); while (i.MoveNext()) yield return null; Must(game.menu.Page == Page.Closed, "B heißt auch ohne weiter");
            // no access yet; allowed in the system's window, it goes on by itself
            ZipImport.FakeAccess = false; game.menu.CheckFiles(false); i = Wait(1.2f); while (i.MoveNext()) yield return null; Must(game.menu.Page == Page.Files && Note_() == Txt.Of("files.access"), "Kein Zugriff: " + Note_()); look = 34; i = Frames(3); while (i.MoveNext()) yield return null; Shot("laden-zugriff"); look = 14; i = Poke(Key(Txt.Of("files.allow")), "Zugriff erlauben"); while (i.MoveNext()) yield return null; game.menu.Show(Page.Closed); i = Wait(1); while (i.MoveNext()) yield return null; Directory.Move(away, Library.ModelDir); Library.FilesChanged(); ZipImport.FakeAccess = true; i = Wait(3); while (i.MoveNext()) yield return null; Must((bool)Get(game.menu, "hadAccess") && game.menu.Page == Page.Closed && Note_() == Txt.Of("files.none"), "Zugriff erlaubt, auch bei geschlossenem Menü bemerkt: " + Note_()); ZipImport.FakeAccess = null;
            // a broken file says so and does not stop anything
            File.WriteAllText(big, "kaputt"); game.menu.CheckFiles(false); i = Wait(1); while (i.MoveNext()) yield return null; Must(game.menu.Page == Page.Closed && Note_().Contains("Duell-Artworks-Edison.zip") && File.Exists(big), "Kaputte ZIP: Hinweis, Datei bleibt, nichts steht im Weg"); look = 34; i = Frames(3); while (i.MoveNext()) yield return null; Shot("laden-kaputt"); look = 14; File.Delete(big);
        }
    }
}
