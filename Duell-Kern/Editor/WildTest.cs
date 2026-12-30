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
    /// <summary>
    /// Somebody who presses, grips and opens whatever is there, in the middle of everything: "-nur wild -teil seed". After every wild while it is quiet for a moment and somebody sensible goes on.
    /// Then the question has to be seen, the duel has to go on to the next turn, and nothing may have thrown an error.
    /// </summary>
    public static partial class PlayTest
    {
        [MenuItem("Duell/Wildes Druecken")]
        public static void Wild() { SessionState.SetBool(OnlyShows, false); SessionState.SetBool(OnlyGrips, false); SessionState.SetBool(OnlyModels, true); Begin(); }
        static IEnumerator Wild_(Transform cam)
        {
            const BindingFlags all = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance; soft = true; int seed = int.TryParse(Arg("-teil"), out int s0) ? s0 : 1; var dice = new System.Random(seed); IEnumerator i; float R(float a, float b) => a + (b - a) * (float)dice.NextDouble(); T One<T>(List<T> l) => l[dice.Next(l.Count)];
            void Free_() { pinch = Rig.FakeGrab = Rig.fakeLeft = Rig.FakePalm = Rig.FakeMiddle = false; Rig.FakeButton = null; Rig.FakeStick = 0; Rig.FakeTurn = Quaternion.identity; armDown = 0; }
            var trail = new Queue<string>(); void Note_(string t) { trail.Enqueue($"{Clock:0.0} {t}"); while (trail.Count > 14) trail.Dequeue(); }

            // -------- a deck file never writes over a deck
            {
                var file = Path.Combine(Application.persistentDataPath, "aaa-wild.ydk"); var d = Deck.Sample(1); var other = Path.Combine(Application.persistentDataPath, "aab-wild.ydk"); File.WriteAllText(file, "#main\n" + string.Join("\n", d.main) + "\n#extra\n" + string.Join("\n", d.extra)); d = Deck.Sample(2); File.WriteAllText(other, "#main\n" + string.Join("\n", d.main));
                int home = Settings.Now.Slot; string mine = JsonUtility.ToJson(Deck.Load(home)); game.EditSlot = home; game.menu.Show(Page.Deck); i = Frames(4); while (i.MoveNext()) yield return null; var desk = (DeckDesk)Get(game.menu, "desk"); void Load() => typeof(DeckDesk).GetMethod("Ydk", all).Invoke(desk, null); int count = Deck.Shown().Count;
                Load(); int at = desk.Slot; Must(at != home && JsonUtility.ToJson(Deck.Load(home)) == mine && desk.Now.name == "aaa-wild" && Deck.Load(at).main.Count == Deck.Sample(1).main.Count, "YDK kommt auf einen eigenen Platz, das offene Deck bleibt"); Load(); Must(desk.Slot == at && desk.Now.name == "aab-wild" && Deck.Shown().Count == count + 1, "Nochmal gedrückt: die nächste Datei an derselben Stelle"); new Deck().Save(at); File.Delete(file); File.Delete(other); game.menu.Show(Page.Closed);
            }

            Vector3 Eye() => cam.position; Vector3 hand = new Vector3(.18f, 1.25f, .3f);
            List<(Vector3 at, string name)> Goals()
            {
                var l = new List<(Vector3, string)>(); foreach (var b in PokeButton.All) if (b.root && b.root.gameObject.activeInHierarchy && !(b.label && (b.label.text.StartsWith(Txt.Of("quit")) || b.label.text.StartsWith(Txt.Of("d.multi")) || game.InDuel && dice.Next(25) > 0 && b.label.text == Txt.Of("room.leave")))) for (int k = 0; k < 2; k++) l.Add((b.root.position, "Taste " + (b.label ? b.label.text.Replace("\n", " ") : "")));
                var v = game.view; if (!v) return l; var hv = (HandView)Get(v, "hand"); foreach (var x in hv.items) for (int k = 0; k < 3; k++) l.Add((x.pos, "Handkarte")); var f = (FieldView)Get(v, "field"); foreach (var c in f.cards.Values) if (c) { l.Add((c.Ground, "Feldkarte")); l.Add((c.Aim, "Monster")); }
                foreach (Zone z in new[] { Zone.Monster, Zone.Monster, Zone.Spell, Zone.Spell, Zone.Deck, Zone.Deck, Zone.Grave, Zone.Extra, Zone.Field }) l.Add((game.arm.Point(z, z == Zone.Monster || z == Zone.Spell ? dice.Next(5) : 0), "Disk " + z)); l.Add((v.foeHead().position + Vector3.down * .3f, "Gegner")); return l;
            }
            // one wild thing
            IEnumerator Something(bool ray)
            {
                int what = dice.Next(20); var goals = Goals(); var g = goals.Count > 0 && dice.Next(8) > 0 ? One(goals) : (Eye() + cam.rotation * new Vector3(R(-1, 1), R(-.8f, .4f), 1.2f), "Leere"); right = ray ? hand + new Vector3(R(-.15f, .15f), R(-.2f, .2f), R(-.1f, .15f)) : g.Item1 + new Vector3(R(-.01f, .01f), R(-.01f, .01f), -.03f); beamAt = ray ? g.Item1 : (Vector3?)null; var w = Frames(1 + dice.Next(4)); while (w.MoveNext()) yield return null;
                if (what < 8) { bool grab = dice.Next(4) == 0; Note_((grab ? "greift " : "Trigger ") + g.Item2); if (grab) Rig.FakeGrab = true; else pinch = true; w = Frames(dice.Next(3) == 0 ? 20 + dice.Next(60) : 2 + dice.Next(8)); while (w.MoveNext()) yield return null; if (dice.Next(2) == 0 && goals.Count > 0) { var to = One(goals); Note_("... und zieht zu " + to.name); var from = right; var aimed = beamAt; for (int k = 1; k <= 12; k++) { if (ray && dice.Next(2) == 0) beamAt = Vector3.Lerp(aimed.Value, to.at, k / 12f); else right = Vector3.Lerp(from, to.at, k / 12f); yield return null; } if (dice.Next(3) == 0) { Rig.FakeTurn = Quaternion.Euler(0, 0, 180); w = Frames(10); while (w.MoveNext()) yield return null; } } pinch = Rig.FakeGrab = false; w = Frames(3); while (w.MoveNext()) yield return null; Rig.FakeTurn = Quaternion.identity; }
                else if (what < 17) { var b = One(new List<Btn> { Btn.A, Btn.A, Btn.A, Btn.B, Btn.B, Btn.X, Btn.Y, Btn.Menu }); int n = dice.Next(4) == 0 ? 30 + dice.Next(70) : 2 + dice.Next(8); Note_($"Knopf {b} {n} Bilder, Hand bei {g.Item2}"); Rig.FakeButton = b; w = Frames(n); while (w.MoveNext()) yield return null; Rig.FakeButton = null; }
                else if (what == 17) { Note_("Stick"); Rig.FakeStick = dice.Next(2) * 2 - 1; w = Frames(5); while (w.MoveNext()) yield return null; Rig.FakeStick = 0; }
                else if (what == 18) { Note_("Kopf und Schritt"); gaze = R(-50, 50); look = R(-10, 40); stand = new Vector3(R(-.4f, .4f), 0, R(-.3f, .3f)); }
                else { if (game.view && dice.Next(2) == 0) { Note_("Protokoll"); game.view.LogKey(); } else if (dice.Next(3) == 0 && !game.view) { Note_("Decks"); game.shelf.Toggle(); } else { Note_("Arm hoch und runter"); armDown = R(0, .4f); } }
                w = Frames(1 + dice.Next(12)); while (w.MoveNext()) yield return null;
            }
            // somebody sensible: closes what is open and answers what is asked. True progress is the next turn
            IEnumerator Tap(Btn b) { Rig.FakeButton = b; var w = Frames(4); while (w.MoveNext()) yield return null; Rig.FakeButton = null; w = Frames(6); while (w.MoveNext()) yield return null; }
            string State() { var v = game.view; if (!v) return "kein Duell, Menü " + game.menu.Page; var q = (AskMsg)Get(v, "ask"); return $"Menü {game.menu.Page}, Zug {((Board)Get(v, "board")).turn} {v.Phase}, dran {v.MyTurn}, Frage {(q == null ? "keine" : q.kind + "/" + q.key + " min " + q.min + " max " + q.max + " von " + q.options.Count + (q.cancel ? ", Abbruch" : ""))}, Fenster {Get(v, "panel") != null}, Rahmen {Get(v, "frame") != null}, Stapel {((PileView)Get(v, "pile")).Open}, Protokoll {v.log.Open}, gehalten {Get(v, "held") != null}, ziehen {Get(v, "waitDraw")}, ernst {Get(v, "serious")}, wartet {Get(v, "wait")}, eilt {Get(v, "hurried")}, Schlange {((Queue<object>)Get(v, "queue")).Count}, Zeit x{Time.timeScale:0.0}, Ende {v.over}\n   zuletzt: {string.Join(" | ", trail)}"; }
            int broken = 0, things = 0, calm = 0, asked = 0, ends = 0, starts = 0, turns = 0; var kinds = new Dictionary<string, int>();
            IEnumerator Sensible()
            {
                calm++; Free_(); right = new Vector3(.3f, 1.1f, .1f); beamAt = right + new Vector3(.6f, .6f, .2f); look = 14; gaze = 0; stand = Vector3.zero; IEnumerator w = Wait(.6f); while (w.MoveNext()) yield return null; for (int k = 0; k < 6 && (game.menu.Page != Page.Closed || game.shelf.Busy) && !(game.Rival != null && !game.InDuel); k++) { w = Tap(Btn.B); while (w.MoveNext()) yield return null; w = Wait(1); while (w.MoveNext()) yield return null; }
                if (game.view && !game.view.over) Must(game.menu.Page == Page.Closed, "B schließt alles, " + State());
                if (Deck.Worn.main.Count == 0) { Note_("neues Deck"); Deck.Sample(0).Save(0); Deck.Equip(0); game.RestDeck(); }
                if (!game.InDuel)
                {
                    starts++; Time.timeScale = 3; if (game.Rival == null) game.OpenRival(); w = Wait(1.2f); while (w.MoveNext()) yield return null; game.SetReady(true); w = Frames(4); while (w.MoveNext()) yield return null; if (!game.InDuel) { errors.Add("Duell gegen die KI beginnt nicht: " + State() + ", Hinweis " + game.notice + ", Abstand " + game.Distance); yield break; }
                }
                if (broken == 0 && game.view && !game.view.over) { var x = game.view; var old = x.noted; x.noted = f => { if (++broken % 9 == 1 && broken < 30) throw new Exception("Probe: kaputtes Bild"); old?.Invoke(f); }; }
                var v = game.view; var board = (Board)Get(v, "board"); int turn = board.turn; double till = Clock + 150; int acts = 0; AskMsg teased = null; bool Over() => !game.view || game.view != v || v.over;
                while (!Over() && board.turn < turn + 2 && Clock < till)
                {
                    if (game.menu.Page != Page.Closed) { w = Tap(Btn.B); while (w.MoveNext()) yield return null; continue; }
                    if (v.log.Open) { w = Tap(Btn.B); while (w.MoveNext()) yield return null; continue; }
                    if ((bool)Get(v, "waitDraw")) { w = Wait(.3f); while (w.MoveNext()) yield return null; if (!(bool)Get(v, "waitDraw")) continue; Vector3 At() => game.arm.Point(Zone.Deck); right = At(); beamAt = null; w = Frames(8); while (w.MoveNext()) yield return null; pinch = true; w = Frames(5); while (w.MoveNext()) yield return null; for (int k = 1; k <= 15; k++) { right = At() + new Vector3(.012f, .008f, -.008f) * k; yield return null; } w = Frames(4); while (w.MoveNext()) yield return null; pinch = false; right = new Vector3(.3f, 1.1f, .1f); beamAt = right + new Vector3(.6f, .6f, .2f); w = Wait(.8f); while (w.MoveNext()) yield return null; continue; }
                    var q = (AskMsg)Get(v, "ask"); if (q == null) { yield return null; continue; } w = Wait(.7f); while (w.MoveNext()) yield return null; if (!ReferenceEquals(q, Get(v, "ask"))) continue; if (!ReferenceEquals(teased, q) && dice.Next(3) == 0) { teased = q; bool ray = dice.Next(4) > 0; for (int k = 1 + dice.Next(6); k > 0; k--) { things++; w = Something(ray); while (w.MoveNext()) yield return null; } Free_(); right = new Vector3(.3f, 1.1f, .1f); beamAt = right + new Vector3(.6f, .6f, .2f); look = 14; gaze = 0; stand = Vector3.zero; w = Wait(.5f); while (w.MoveNext()) yield return null; continue; } asked++; string kind = q.kind + "/" + q.key; kinds[kind] = kinds.TryGetValue(kind, out int c0) ? c0 + 1 : 1;
                    if (q.kind == Ask.Idle || q.kind == Ask.Battle) { if (Mathf.Abs(Time.timeScale - 3) > .1f) errors.Add("Die Uhr läuft falsch: " + State()); if (Get(v, "held") != null) { errors.Add("Karte klebt an der Hand: " + State()); } if (acts < 60 && q.options.Count > 1 && dice.Next(4) > 0) { acts++; typeof(DuelView).GetMethod("Send", all).Invoke(v, new object[] { new[] { dice.Next(q.options.Count) } }); } else v.EndKey(); w = Wait(.6f); while (w.MoveNext()) yield return null; continue; }
                    var panel = (Panel)Get(v, "panel"); var pile = (PileView)Get(v, "pile"); bool there = panel != null && panel.root && panel.root.gameObject.activeInHierarchy || Get(v, "frame") != null || pile.Open || q.key == "attack" || q.key == "hold"; if (!there) { w = Wait(1.6f); while (w.MoveNext()) yield return null; if (ReferenceEquals(q, Get(v, "ask")) && Get(v, "panel") == null && Get(v, "frame") == null && !pile.Open) errors.Add("Frage ist nicht zu sehen: " + State()); }
                    // with the two keys as far as they go; cards that are to be pointed at are chosen like a finger would
                    if ((bool)typeof(DuelView).GetMethod("Summons", all).Invoke(v, new object[] { q })) { int u = q.options[dice.Next(q.options.Count)].uid; var lift = typeof(DuelView).GetMethod("Lifted", all); var row = ((HandView)Get(v, "hand")).items.FirstOrDefault(h => h.uid == u); if (pile.Open) lift.Invoke(v, new object[] { u, new Pose(pile.On(0, .5f), Quaternion.identity) }); else if (row != null) typeof(DuelView).GetMethod("Hold", all).Invoke(v, new object[] { row }); if (Get(v, "held") == null) errors.Add("Karte zum Beschwören lässt sich nicht greifen: " + State()); else for (int n = Mathf.Max(1, q.min); n > 0 && ReferenceEquals(q, Get(v, "ask")); n--) { if (Get(v, "held") == null) { u = q.options.First(o => !((List<int>)Get(v, "picked")).Contains(q.options.IndexOf(o))).uid; lift.Invoke(v, new object[] { u, new Pose(pile.On(0, .5f), Quaternion.identity) }); } if (Get(v, "held") == null) break; typeof(DuelView).GetMethod("Places_", all).Invoke(v, null); typeof(DuelView).GetField("spot", all).SetValue(v, (Zone.Monster, 2)); int f = (int)typeof(DuelView).GetMethod("Free1", all).Invoke(v, new object[] { 2 }); var fit = ((System.Collections.IList)Get(v, "fits"))[f]; typeof(DuelView).GetMethod("Bring", all).Invoke(v, new object[] { (int)fit.GetType().GetField("i").GetValue(fit), (int)fit.GetType().GetField("o").GetValue(fit) }); w = Wait(.6f); while (w.MoveNext()) yield return null; } }
                    else if (q.kind == Ask.Cards) { var pick = typeof(DuelView).GetMethod("Choose", all); foreach (var o in q.options.Where(o => o.uid >= 0).Take(Mathf.Max(1, q.min))) { if (!ReferenceEquals(q, Get(v, "ask"))) break; pick.Invoke(v, new object[] { o.uid }); w = Frames(3); while (w.MoveNext()) yield return null; } w = Wait(.4f); while (w.MoveNext()) yield return null; if (ReferenceEquals(q, Get(v, "ask"))) { w = Tap(Btn.A); while (w.MoveNext()) yield return null; } }
                    else { w = Tap(q.kind == Ask.Chain && (q.key != "trigger" || dice.Next(2) == 0) ? Btn.B : Btn.A); while (w.MoveNext()) yield return null; }
                    w = Wait(.3f); while (w.MoveNext()) yield return null; if (ReferenceEquals(q, Get(v, "ask"))) { w = Tap(Btn.B); while (w.MoveNext()) yield return null; w = Wait(.4f); while (w.MoveNext()) yield return null; } if (ReferenceEquals(q, Get(v, "ask")) && q.kind != Ask.Option && !(q.kind == Ask.Cards && q.max > 1)) { w = Wait(3); while (w.MoveNext()) yield return null; if (ReferenceEquals(q, Get(v, "ask"))) { errors.Add("Frage lässt sich nicht beantworten: " + State()); typeof(DuelView).GetMethod("Send", all).Invoke(v, new object[] { Enumerable.Range(0, Mathf.Max(1, q.min)).ToArray() }); } }
                }
                if (!Over() && board.turn < turn + 2) { errors.Add($"FESTGEFAHREN, seit 150 s kein neuer Zug (von {turn}): " + State()); game.GiveUp(); w = Wait(3); while (w.MoveNext()) yield return null; } else turns += Mathf.Max(0, board.turn - turn);
                if (game.view == v && v && v.over) { ends++; till = Clock + 60; while (!v.Ended && Clock < till) yield return null; if (!v.Ended) errors.Add("Das Ende hört nicht auf: " + State()); w = Wait(1); while (w.MoveNext()) yield return null; if (game.menu.Page != Page.Closed) { w = Tap(Btn.B); while (w.MoveNext()) yield return null; } w = Tap(dice.Next(2) == 0 ? Btn.A : Btn.B); while (w.MoveNext()) yield return null; w = Wait(1.5f); while (w.MoveNext()) yield return null; if (v && game.view == v) errors.Add("Nach dem Ende geht es nicht weiter: " + State()); }
            }
            Time.timeScale = 3; double stop = EditorApplication.timeSinceStartup + 230;
            while (EditorApplication.timeSinceStartup < stop && errors.Count(e => !e.Contains("Probe: kaputtes Bild")) < 8) { bool ray = dice.Next(4) > 0; int n = 10 + dice.Next(40); for (int k = 0; k < n; k++) { things++; i = Something(ray); while (i.MoveNext()) yield return null; } i = Sensible(); while (i.MoveNext()) yield return null; }
            Free_(); beamAt = null; Time.timeScale = 1; { int n = errors.RemoveAll(e => e.Contains("Probe: kaputtes Bild")); Must(n > 2 && broken > 30, $"{n} absichtlich kaputte Bilder: das Duell lief jedes Mal weiter, {broken} Meldungen gespielt"); } Must(things > 100 && calm > 3 && turns > 3, $"Wildes Drücken {seed}: {things} Eingaben, {calm} Ruhepausen, {starts} Duelle begonnen, {ends} zu Ende, {turns} Züge, {asked} Fragen ({string.Join(", ", kinds.OrderByDescending(k => k.Value).Select(k => k.Key + " " + k.Value))})"); if (game.InDuel || game.Rival != null) game.Disconnect(); i = Wait(1); while (i.MoveNext()) yield return null;
        }
    }
}
