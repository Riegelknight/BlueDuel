using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Duell.Rules;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Checks the rules core on the headset itself, nobody has to wear it: started from a PC with "am start ... --ei probe 40" the game lets the AI play that many duels against itself, both formats, without a picture, and writes the result into its log.
    /// </summary>
    static class Probe
    {
        class Table : ITable { public Bot[] bots; public int[] Decide(Question q) => bots[q.player].Decide(q); public void Show(Note n) { } }
        public static IEnumerator Run(Action<string> log)
        {
            int games = Wanted("probe"); if (games <= 0) yield break; bool was = Library.Goat; var all = new List<(CardPool pool, DuelSetup[] sets)>();
            foreach (bool goat in new[] { false, true })
            {
                Settings.Now.goat = goat; var pool = Library.Pool; var sets = new DuelSetup[games]; for (int g = 0; g < games; g++) { var a = Deck.Foe(); var b = Deck.Foe(); sets[g] = new DuelSetup { goat = goat, seed = 100 + g, first = g & 1 }; sets[g].main[0] = a.main; sets[g].extra[0] = a.extra; sets[g].main[1] = b.main; sets[g].extra[1] = b.extra; }
                all.Add((pool, sets)); yield return null;
            }
            Settings.Now.goat = was; _ = Library.Pool;
            int hard = Wanted("denken");
            // goes on by itself when the headset falls asleep on the table
            new Thread(() => { foreach (var (pool, sets) in all) { var watch = System.Diagnostics.Stopwatch.StartNew(); string said = Play(pool, sets); log($"Regelkern {(sets[0].goat ? "Goat" : "Edison")}: {said}, {watch.ElapsedMilliseconds} ms"); if (hard > 0) log("Vorausdenken: " + Think(pool, sets, hard)); } }, 8 << 20) { IsBackground = true }.Start();
        }
        static string Play(CardPool pool, DuelSetup[] sets)
        {
            int won = 0, bad = 0, turns = 0; string first = "";
            foreach (var s in sets) try { var t = new Table(); var d = new Rules.Duel(pool, t, s); t.bots = new[] { new Bot(s.seed, false) { duel = d }, new Bot(s.seed + 1, false) { duel = d } }; d.Run(120); if (d.winner >= 0) won++; turns += d.turn; } catch (Exception e) { if (bad++ == 0) first = " (" + e + ")"; }
            return $"{sets.Length} Duelle, {won} mit Sieger, {bad} Fehler{first}, {turns / Mathf.Max(1, sets.Length)} Zuege im Schnitt";
        }
        /// <summary>"--ei probe 40 --ei denken 3": in that many duels one side thinks ahead as it does in the game. How long does one try take here, and how often does it win?</summary>
        static string Think(CardPool pool, DuelSetup[] sets, int games)
        {
            int won = 0, bad = 0, thought = 0, tries = 0; long spent = 0, longest = 0; string first = "";
            for (int g = 0; g < games && g < sets.Length; g++) try { var d = new Rules.Duel(pool, new Pair(), sets[g]); var m = new Mind(d, g) { time = 1600, workers = 2 }; var b = new Bot(g + 7, false) { duel = d }; ((Pair)d.table).pick = q => q.player == 0 ? m.Decide(q) : b.Decide(q); d.Run(60); if (d.winner == 0) won++; thought += m.thought; tries += m.tries; spent += m.spent; longest = Math.Max(longest, m.longest); bad += m.strayed; } catch (Exception e) { bad++; first = " (" + e + ")"; }
            return $"{won} von {games} gewonnen, {bad} Fehler{first}, {thought} Entscheidungen, je {tries / Math.Max(1, thought)} Versuche in {spent / Math.Max(1, thought)} ms, laengste {longest} ms";
        }
        class Pair : ITable { public Func<Question, int[]> pick; public int[] Decide(Question q) => pick(q); public void Show(Note n) { } }
        /// <summary>"--ei fall 1": loses a duel against the AI, looks down into the hole and writes down how many pictures per second there are, first second by second, then with one part of the scene after the other left out. Counts for no score.</summary>
        public static IEnumerator Fall(Game g, Action<string> log)
        {
            if (Wanted("fall") <= 0) yield break; var cam = g.rig.Cam; cam.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>().enabled = false; cam.transform.localPosition = new Vector3(0, 1.65f, 0); cam.transform.localRotation = Quaternion.Euler(12, 0, 0);
            // where the time goes: scripts, preparing the picture, and the rest is waiting for the graphics chip or the next picture
            var w = System.Diagnostics.Stopwatch.StartNew(); double at = 0, scripts = 0, draws = 0; var loop = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop(); for (int i = 0; i < loop.subSystemList.Length; i++) if (loop.subSystemList[i].type == typeof(UnityEngine.PlayerLoop.Update)) { var l = loop.subSystemList[i].subSystemList.ToList(); l.Insert(0, new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(Probe), updateDelegate = () => at = w.Elapsed.TotalMilliseconds }); loop.subSystemList[i].subSystemList = l.ToArray(); } UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop);
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += (c, l) => { double n = w.Elapsed.TotalMilliseconds; scripts += n - at; at = n; }; UnityEngine.Rendering.RenderPipelineManager.endContextRendering += (c, l) => { double n = w.Elapsed.TotalMilliseconds; draws += n - at; at = n; };
            string said = ""; IEnumerator Count(float time) { float t = 0; int n = 0; scripts = draws = 0; while (t < time) { yield return null; float d = Time.unscaledDeltaTime; if (d > .3f) continue; t += d; n++; } said = $"{n / t:0} Bilder/s, Skripte {scripts / n:0.0} ms, Zeichnen {draws / n:0.0} ms"; }
            yield return Count(2); log("Sturz, Menue: " + said); g.StartPractice(); if (!g.view) { log("Sturz: kein Duell"); yield break; } g.view.decided = null; yield return new WaitForSeconds(6); yield return Count(3); log("Sturz, Duell: " + said); g.GiveUp(); string blood = ""; while (!GameObject.Find("Abgrund")) { yield return Count(.5f); blood += " " + said.Split(' ')[0]; } log("Sturz, vorher mit Blut, Bilder je Sekunde alle 0,5 s:" + blood); cam.transform.localRotation = Quaternion.Euler(62, 0, 0);
            string line = ""; for (int i = 0; i < 18; i++) { yield return Count(1); line += " " + said.Split(' ')[0]; } log("Sturz, Bilder je Sekunde:" + line + ", zuletzt " + said);
            IEnumerator Without(string name, List<Renderer> l) { foreach (var r in l) r.enabled = false; yield return Count(1.5f); log($"Sturz ohne {name} ({l.Count}): {said}"); foreach (var r in l) if (r) r.enabled = true; } List<Renderer> All() => UnityEngine.Object.FindObjectsOfType<Renderer>().Where(r => r.enabled).ToList();
            foreach (var part in new[] { "Arme", "Schacht", "Bruchboden" }) yield return Without(part, All().Where(r => r.name == part).ToList()); if (GameObject.Find("Nebel") is GameObject fog && fog) { fog.SetActive(false); yield return Count(1.5f); log("Sturz ohne Nebel: " + said); yield return Without("alles", All()); fog.SetActive(true); }
            cam.enabled = false; yield return Count(1.5f); log("Sturz ohne Kamera: " + said); cam.enabled = true;
            yield return Count(1.5f); log("Sturz, alles wieder da: " + said);
        }
        /// <summary>"--ei wirkung 1": Torrential Tribute with ten monsters again and again, first whole, then with one part after the other left out: the longest picture of every tenth of a second. Counts for no score.</summary>
        public static IEnumerator Scene(Game g, Action<string> log)
        {
            if (Wanted("wirkung") <= 0) yield break; var cam = g.rig.Cam; cam.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>().enabled = false; cam.transform.localPosition = new Vector3(0, 1.65f, 0); cam.transform.localRotation = Quaternion.Euler(24, 0, 0);
            g.StartPractice(); var v = g.view; if (!v) { log("Wirkung: kein Duell"); yield break; } v.decided = null; yield return new WaitForSeconds(6); var def = Library.Pool.Named("Torrential Tribute"); var ids = Library.All.Where(c => c.id > 0 && c.IsMonster && Library.ModelIds.Contains(c.id)).Select(c => c.id).Where((c, n) => n % 23 == 0).Take(10).ToList();
            IEnumerator Once(string name, int[] without, bool leave)
            {
                for (int k = 0; k < 10; k++) v.board.cards[9100 + k] = new Rec { uid = 9100 + k, id = ids[k % ids.Count], loc = Loc.Mon, seq = (byte)(k % 5), ctrl = (byte)(k / 5), owner = (byte)(k / 5), faceUp = true, equip = -1 }; v.field.Sync(v.board); yield return new WaitForSeconds(4.5f);
                var cast = new Cast { uid = 9199, player = 0, def = def }; var act = Shows.Of(cast); var s = Stage.Make(v, v.field, cast, act, 1, act.size); bool done = false; IEnumerator Go() { yield return act.open(s); if (leave) for (int k = 0; k < 10; k++) { v.board.cards.Remove(9100 + k); if (v.field.Of(9100 + k) is FieldCard c && c) v.StartCoroutine(c.Leave(x => act.leave(s.Full, x))); } done = true; } s.StartCoroutine(Go());
                var bins = new float[26]; float t = 0; int n = 0, late = 0; while (t < 2.6f) { yield return null; float d = Time.unscaledDeltaTime; bins[Mathf.Min(25, (int)(t * 10))] = Mathf.Max(bins[Mathf.Min(25, (int)(t * 10))], d); t += d; n++; if (d > .02f) late++; foreach (var r in s.GetComponentsInChildren<Renderer>()) if (r.name == "Schein" && without.Contains((int)r.sharedMaterial.GetFloat("_Form"))) r.forceRenderingOff = true; }
                log($"Wirkung {name}: {n / t:0} Bilder/s, {late} ueber 20 ms, je Zehntel: {string.Join(" ", bins.Select(b => (b * 1000).ToString("0")))}{(done ? "" : " (nicht fertig)")}"); UnityEngine.Object.Destroy(s.gameObject); if (!leave) for (int k = 0; k < 10; k++) v.board.cards.Remove(9100 + k); v.field.Sync(v.board); yield return new WaitForSeconds(1);
            }
            var no = new int[0]; yield return Once("ganz", no, true); yield return Once("ganz, zum zweiten Mal", no, true); yield return Once("ohne Ball", new[] { Sheet.Fireball }, true); yield return Once("ohne Strahlen", new[] { Sheet.Jets }, true); yield return Once("ohne Wand", new[] { Sheet.Front }, true); yield return Once("ohne Risse und Glanz", new[] { Sheet.Crack, Sheet.Rays }, true); yield return Once("ohne alle Flaechen", new[] { Sheet.Fireball, Sheet.Jets, Sheet.Front, Sheet.Crack, Sheet.Rays }, true); yield return Once("Monster bleiben", no, false); log("Wirkung: fertig");
        }
        /// <summary>"--ei spiel 2": that many whole duels against the AI with everything there is to see, the player's side is answered by the AI as well. One line for every turn and one at the end. Counts for no score.</summary>
        public static IEnumerator Play(Game g, Action<string> log)
        {
            int games = Wanted("spiel"); if (games <= 0) yield break; var cam = g.rig.Cam; cam.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>().enabled = false; cam.transform.localPosition = new Vector3(0, 1.65f, 0); cam.transform.localRotation = Quaternion.Euler(18, 0, 0); yield return new WaitForSeconds(4);
            for (int n = 1; n <= games; n++)
            {
                g.StartPractice(); var v = g.view; var h = g.host; if (!v || h == null) { log("Spiel: kein Duell"); yield break; } v.decided = null; Settings.Now.autoDraw = true; /* nobody is here to draw; only in memory */ var bot = new Bot(n * 31, false) { duel = h.duel }; h.pilot = bot.Decide;
                int turn = 0, asks = 0, most = 0, last = 0, bins = 0, late = 0, all = 0, allLate = 0; float time = 0, sum = 0, worst = 0, longest = 0, still = 0, since = 0; string dead = "";
                void Line() { if (turn > 0 && time > 0) log($"Spiel {n}, Zug {turn}: {bins / time:0} Bilder/s, laengstes {worst * 1000:0} ms, {late} ueber 45 ms, LP {v.board.lp[0]} zu {v.board.lp[1]}, Monster {Count(v)}"); time = worst = 0; bins = late = 0; }
                while (!v.over)
                {
                    yield return null; if (!v) { dead = "Ansicht weg"; break; } float d = Time.unscaledDeltaTime; if (d > .5f) continue;      // the headset was asleep
                    time += d; sum += d; bins++; all++; worst = Mathf.Max(worst, d); longest = Mathf.Max(longest, d); if (d > .045f) { late++; allLate++; } still += d; if (v.board.turn != turn) { Line(); turn = v.board.turn; still = 0; most = Mathf.Max(most, Count(v)); }
                    if (h.error != null) { dead = h.error; break; } if (still > 60) { dead = "haengt seit 60 s, offene Frage " + v.OpenNr; break; }
                    int q = v.OpenNr; if (q == 0) { since = 0; continue; } since += d; var t = h.hint; if (since < .7f || t == null || t.Item1 != q || q == last) continue; last = q; asks++; still = since = 0; v.Say(t.Item2);
                }
                Line(); log($"Spiel {n} zu Ende: {(dead != "" ? "ABGEBROCHEN, " + dead : "Sieger " + h.duel.winner)}, {turn} Zuege, {asks} Antworten, hoechstens {most} Monster, {all / Mathf.Max(.1f, sum):0} Bilder/s in {sum:0} s, laengstes {longest * 1000:0} ms, {allLate} ueber 45 ms"); if (dead != "") h.Stop(); yield return new WaitForSeconds(6);
            }
            log("Spiel: fertig");
        }
        static int Count(DuelView v) => v.board.cards.Values.Count(c => c.loc == Loc.Mon);
        static int Wanted(string what)
        {
            if (Application.platform != RuntimePlatform.Android) return 0;
            using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); using var act = up.GetStatic<AndroidJavaObject>("currentActivity"); using var intent = act.Call<AndroidJavaObject>("getIntent"); return intent.Call<int>("getIntExtra", what, 0);
        }
    }
}
