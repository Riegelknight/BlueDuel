using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Duell.Rules;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>Start and endings as film sheets: "-karten enden" on the effect show. One sheet per scene in _buildlogs/bilder/ende_*.png.</summary>
    public static partial class PlayTest
    {
        /// <summary>The line to the target: there while the attack is declared, gone during the blow.</summary>
        static IEnumerator Pointing(DuelView v)
        {
            bool shown = false, late = false; float hit = 0; for (float t = 0; t < 14 && v && hit < .8f; t += Duell.Clock.Delta) { bool line = GameObject.Find("Angriffslinie"); shown |= line; if ((int)Get(v, "lastHitter") == 601) { hit += Duell.Clock.Delta; if (hit > .3f && line) late = true; } yield return null; }
            if (!shown || late || hit < .8f) errors.Add($"Angriffslinie: gezeigt {shown}, beim Schlag noch da {late}, Schlag {hit:0.0}"); else Debug.Log("[Spieltest] ok: Angriffslinie nur vor dem Schlag");
        }
        /// <summary>A player who never waits. Measured: how long the answer of the other one is on, and that the clock runs at its normal pace meanwhile.</summary>
        static IEnumerator Eager(DuelView v)
        {
            float shown = 0, fastest = 0; bool was = false, over = false, early = false, stood = false; for (float t = 0; t < 14 && v && !over; t += Time.deltaTime)
            {
                v.Hurry(); bool now = (bool)Get(v, "serious"); if (now) { was = true; var tc = ((FieldView)Get(v, "field")).Of(211); stood |= tc && tc.shows && tc.card.root.position.y > .2f; shown += Time.deltaTime; fastest = Mathf.Max(fastest, Time.timeScale); early |= ((Board)Get(v, "board")).cards.ContainsKey(601); } else if (was) over = true; yield return null;
            }
            if (!was || !over || shown < 2 || fastest > 1.01f || early || !stood) errors.Add($"Konter: gezeigt {was}, zu Ende {over}, {shown:0.0} s, Tempo {fastest:0.0}, nächstes Monster zu früh {early}, Falle steht auf {stood}"); else Debug.Log($"[Spieltest] ok: Konter des Gegners läuft ganz durch, {shown:0.0} s, danach geht es weiter");
        }
        static IEnumerator Ends_(Transform cam)
        {
            Time.captureDeltaTime = Duell.Clock.Step = 1 / 30f; game.StopAllCoroutines(); left = new Pose(new Vector3(-.25f, 1.05f, .3f), Quaternion.LookRotation(new Vector3(1, .05f, .15f), new Vector3(0, .75f, -.65f)));
            void SetGame(string f, object x) => typeof(Game).GetField(f, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(game, x); SetGame("half", 1.25f); SetGame("arena", new Pose(new Vector3(0, 0, 1.25f), Quaternion.identity)); var part = Arg("-teil").Split('/'); int mod = part.Length == 2 ? int.Parse(part[1]) : 1, rest = part.Length == 2 ? int.Parse(part[0]) : 0;
            const int w = 480, h = 330, cols = 5; var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 }; Directory.CreateDirectory("_buildlogs/bilder"); int Id(string n) => Library.Pool.Named(n)?.id ?? throw new Exception("Karte fehlt: " + n);
            Texture2D Snap() { var c = game.rig.Cam; var bg = c.backgroundColor; float fov = c.fieldOfView; c.backgroundColor = Color.Lerp(new Color(.5f, .56f, .52f, 1), new Color(bg.r, bg.g, bg.b, 1), bg.a); c.fieldOfView = 76; var pit = GameObject.Find("Abgrund"); if (pit) pit.GetComponent<Abyss>().Room(); c.targetTexture = rt; c.Render(); RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); RenderTexture.active = null; c.targetTexture = null; c.fieldOfView = fov; c.backgroundColor = bg; return t; }
            var scenes = new[] { "start", "synchro", "sieg", "niederlage", "exodia-gegner", "exodia-ich", "deckout", "konter", "auftritte" }; int nr = -1;
            foreach (var name in scenes)
            {
                nr++; if (nr % mod != rest) continue; int bad = errors.Count; Time.timeScale = 1; bool bot = name == "sieg"; if (bot) { game.OpenRival(); SetGame("arena", typeof(Game).GetMethod("RivalArena", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(game, null)); } typeof(Game).GetProperty("Practice").SetValue(game, bot); typeof(Game).GetMethod("NewView", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(game, new object[] { 0 }); var v = game.view; var i = Frames(3); while (i.MoveNext()) yield return null; var queue = (Queue<object>)Get(v, "queue");
                float down = 0; Rig.Fake = r =>
                {
                    if (name == "exodia-ich") { cam.position = new Vector3(1.5f, 1.7f, 3.6f); cam.rotation = Quaternion.LookRotation(new Vector3(0, 1.15f, 0) - cam.position); } else if (name == "auftritte") { cam.position = new Vector3(-.75f, 1.35f, -.45f); cam.rotation = Quaternion.LookRotation(new Vector3(0, .35f, .8f) - cam.position); } else if (name == "synchro") { cam.position = new Vector3(-1.5f, 1.5f, -.6f); cam.rotation = Quaternion.LookRotation(new Vector3(0, .45f, .8f) - cam.position); } else { cam.localPosition = new Vector3(0, 1.65f, 0); if (name == "niederlage" && GameObject.Find("Abgrund")) down += Time.deltaTime; cam.localRotation = Quaternion.Euler(Mathf.Lerp(12, 68, down * 1.1f) - 40 * Mathf.Clamp01(down - 19), Mathf.Sin(down * .8f) * 14, 0); }      // the loser looks down
                    r.Pretend(left, right, false);
                };
                var cards = new List<Rec>(); Rec R(int uid, int id, Loc loc, int seq, int p, bool up) { var c = Library.Get(id); return new Rec { uid = uid, id = id, loc = loc, seq = (byte)seq, owner = (byte)p, ctrl = (byte)p, faceUp = up, atk = Mathf.Max(0, c?.atk ?? 0), def = Mathf.Max(0, c?.def ?? 0), level = (byte)(c?.level ?? 0), equip = -1 }; }
                var lp = new[] { 8000, 8000 }; int turn = 3; Frame F(NoteKind k, int p, int a, int b = -1, int n = 0, string text = "", params Rec[] now) { foreach (var r in now) { cards.RemoveAll(x => x.uid == r.uid); cards.Add(r); } return new Frame { hasNote = true, kind = k, player = p, a = a, b = b, aId = cards.FirstOrDefault(x => x.uid == a).id, bId = cards.FirstOrDefault(x => x.uid == b).id, n = n, text = text, lp = lp.ToArray(), turn = turn, phase = Phase.Battle, active = (byte)p, cards = now.ToList() }; }
                int st = Id("Mystical Space Typhoon"); for (int k = 0; k < 5; k++) { cards.Add(R(401 + k, 0, Loc.Hand, k, 1, false)); cards.Add(R(411 + k, st, Loc.Hand, k, 0, true)); }
                for (int p = 0; p < 2; p++) for (int k = 0; k < 20; k++) cards.Add(R(700 + p * 100 + k, 0, Loc.Deck, k, p, false));
                if (name != "start") { cards.Add(R(101, Id("Junk Synchron"), Loc.Mon, 1, 0, true)); cards.Add(R(102, Id("Blade Knight"), Loc.Mon, 2, 0, true)); cards.Add(R(103, Id("Dark Magician of Chaos"), Loc.Mon, 3, 0, true)); cards.Add(R(201, Id("Vorse Raider"), Loc.Mon, 2, 1, true)); cards.Add(R(202, Id("Zaborg the Thunder Monarch"), Loc.Mon, 3, 1, true)); cards.Add(R(111, st, Loc.Sp, 2, 0, false)); cards.Add(R(211, st, Loc.Sp, 1, 1, false)); cards.Add(R(212, st, Loc.Sp, 3, 1, false)); }
                queue.Enqueue(new Frame { full = true, lp = lp.ToArray(), turn = name == "start" ? 0 : 3, phase = Phase.Main1, cards = cards.ToList() }); int warm = 0; if (name != "start") { i = Frames(150); while (i.MoveNext()) { warm++; yield return null; } }
                float seconds = name == "niederlage" ? 15 : 17;
                switch (name)
                {
                    case "start": seconds = 9; turn = 1; queue.Enqueue(F(NoteKind.Turn, 0, -1)); break;
                    case "synchro": seconds = 7; var m1 = R(101, Id("Junk Synchron"), Loc.Grave, 0, 0, true); var m2 = R(102, Id("Blade Knight"), Loc.Grave, 1, 0, true); queue.Enqueue(F(NoteKind.Move, 0, 101, -1, (int)Loc.Mon | (int)Loc.Grave << 8, "Material, Rule", m1)); queue.Enqueue(F(NoteKind.Move, 0, 102, -1, (int)Loc.Mon | (int)Loc.Grave << 8, "Material, Rule", m2)); queue.Enqueue(F(NoteKind.SpecialSummon, 0, 600, -1, 0, "", R(600, Id("Colossal Fighter"), Loc.Mon, 2, 0, true))); break;
                    case "sieg": lp[1] = 0; queue.Enqueue(F(NoteKind.Attack, 0, 103, -1)); queue.Enqueue(F(NoteKind.BattleHit, 0, 103, -1, 1)); queue.Enqueue(F(NoteKind.Win, 0, -1, -1, 0, "lp")); break;
                    case "niederlage": lp[0] = 0; queue.Enqueue(F(NoteKind.Attack, 1, 202, 102)); queue.Enqueue(F(NoteKind.BattleHit, 1, 202, 102, 1)); queue.Enqueue(F(NoteKind.Win, 1, -1, -1, 0, "lp")); break;
                    case "exodia-gegner": queue.Enqueue(F(NoteKind.Win, 1, -1, -1, 0, "hand")); seconds = 17; break;
                    case "exodia-ich": queue.Enqueue(F(NoteKind.Win, 0, -1, -1, 0, "hand")); seconds = 17; break;
                    // I summon, the other one answers with a trap, and I am in a great hurry all the time: everything has to be seen anyway
                    case "konter":
                        seconds = 13; int trap = Id("Bottomless Trap Hole"); Frame Mine(Frame x) { x.active = 0; return x; } queue.Enqueue(Mine(F(NoteKind.SpecialSummon, 0, 600, -1, 0, "", R(600, Id("Cyber Dragon"), Loc.Mon, 0, 0, true)))); queue.Enqueue(Mine(F(NoteKind.Activate, 1, 211, -1, 1, "", R(211, trap, Loc.Sp, 1, 1, true)))); queue.Enqueue(Mine(F(NoteKind.Resolve, 1, 211)));
                        queue.Enqueue(Mine(F(NoteKind.Destroyed, 1, 600, 211, 0, "", R(600, Id("Cyber Dragon"), Loc.Banish, 0, 0, true)))); queue.Enqueue(Mine(F(NoteKind.Done, 1, 211, -1, 0, "", R(211, trap, Loc.Grave, 0, 1, true)))); queue.Enqueue(Mine(F(NoteKind.Summon, 0, 601, -1, 0, "", R(601, Id("Blade Knight"), Loc.Mon, 0, 0, true)))); queue.Enqueue(Mine(F(NoteKind.Attack, 0, 601))); queue.Enqueue(Mine(F(NoteKind.BattleHit, 0, 601))); game.StartCoroutine(Eager(v)); game.StartCoroutine(Pointing(v)); break;
                    // one tributed monster of every kind and one Special Summon: each simply comes out of its card
                    case "auftritte":
                        var kinds = new[] { "zombie", "dragon", "thunder", "aqua", "plant", "machine", "spellcaster", "fiend", "rock", "winged", "warrior" }; seconds = 2.6f * (kinds.Length + 1); cards.RemoveAll(x => x.loc == Loc.Mon && x.ctrl == 0); int before = -1, bid = 0; cards.RemoveAll(x => x.loc == Loc.Mon); queue.Enqueue(new Frame { full = true, lp = lp.ToArray(), turn = 3, phase = Phase.Main1, cards = cards.ToList() });
                        for (int k = 0; k <= kinds.Length; k++) { string race = kinds[k % kinds.Length]; int id = Library.ModelIds.Select(Library.Get).Where(c => c != null && c.IsMonster && !c.InExtra && !c.Is(Sub.Token) && c.level > 4 && (c.type ?? "").ToLowerInvariant().Contains(race)).Select(c => c.id).DefaultIfEmpty(Id("Blade Knight")).First(); if (before >= 0) queue.Enqueue(F(NoteKind.Move, 0, before, -1, (int)Loc.Mon | (int)Loc.Grave << 8, "Tribute, Rule", R(before, bid, Loc.Grave, k, 0, true))); queue.Enqueue(F(k < kinds.Length ? NoteKind.Summon : NoteKind.SpecialSummon, 0, 1700 + k, -1, 1, "", R(1700 + k, id, Loc.Mon, 2, 0, true))); before = 1700 + k; bid = id; }
                        // tokens: with the picture of the card that brings them, with their own one, and with none at all
                        CardDef Tok(int id, string by, string n, string type, string attr, int lv, int a, int d) => new CardDef { id = id, by = by == "" ? 0 : Id(by), name = n, frame = "token", type = type, attr = attr, level = lv, atk = a, def = d }; var toks = new[] { Tok(-1, "Dandylion", "Fluff Token", "Plant", "WIND", 1, 0, 0), Tok(-14, "Scapegoat", "Sheep Token", "Beast", "EARTH", 1, 0, 0), Tok(-25, "Ojama Trio", "Ojama Token", "Beast", "LIGHT", 2, 0, 1000), Tok(-37, "", "Test Token", "Fiend", "DARK", 4, 1000, 1000) }; foreach (var t in toks) Library.AddToken(t);
                        for (int k = 0; k < 4; k++) { var r = R(1800 + k, toks[k].id, Loc.Mon, k > 1 ? k + 1 : k, 0, true); r.defPos = k == 0; queue.Enqueue(F(NoteKind.SpecialSummon, 0, 1800 + k, -1, 0, "", r)); } break;
                    case "deckout": cards.RemoveAll(x => x.loc == Loc.Deck && x.owner == 0); queue.Enqueue(F(NoteKind.Win, 1, -1, -1, 0, "deckout")); break;
                }
                float slow0 = 1; if (name == "niederlage") for (int k = 0; k < 900 && !GameObject.Find("Abgrund"); k++) { slow0 = Mathf.Min(slow0, Time.timeScale); if (k % 20 == 5 && k < 240) { var t = Snap(); File.WriteAllBytes($"_buildlogs/bilder/blut{k / 20:00}.png", t.EncodeToPNG()); UnityEngine.Object.Destroy(t); } yield return null; } if (name == "niederlage") seconds = 21; var film = new List<Texture2D>(); int every = Mathf.RoundToInt(seconds * 30 / 30), n0 = Time.frameCount; float slowest = slow0; int shots = name == "auftritte" ? 0 : 30;
                if (name == "auftritte")
                {
                    var fv = (FieldView)Get(v, "field"); for (int k = 0; k < 12; k++) { bool set = false; for (int t = 0; t < 400; t++) { var c = fv.Of(1700 + k); if (c && c.comes != null) set = true; else if (set) break; yield return null; } if (!set) errors.Add("Auftritt " + k + " ohne Zeichen"); i = Frames(7); while (i.MoveNext()) yield return null; film.Add(Snap()); i = Frames(11); while (i.MoveNext()) yield return null; film.Add(Snap()); }
                    for (int k = 0; k < 6; k++) { i = Frames(k == 0 ? 90 : 12); while (i.MoveNext()) yield return null; film.Add(Snap()); }
                    for (int k = 0; k < 4; k++) { var c = fv.Of(1800 + k); float tilt = c ? Vector3.Angle(c.card.root.forward, Vector3.down) : 180; bool figure = c && c.monster; if (!c || figure != k < 3 || !figure && tilt > 3) errors.Add($"Token {k} liegt nicht flach: {tilt:0} Grad"); else Debug.Log($"[Spieltest] ok: Token {c.Def.NameIn(true)}, Bild {Library.ArtName(c.rec.id)}, Figur {figure}, Neigung {tilt:0} Grad, Text: {c.Def.TextIn(true)}"); }
                    int[] tk = { -1, -14, -25, -37 }; foreach (int x in tk) CardFace.Big(x); i = Frames(60); while (i.MoveNext()) yield return null; for (int k = 0; k < 4; k++) { var g = (RenderTexture)CardFace.Big(tk[k]); RenderTexture.active = g; var t = new Texture2D(g.width, g.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, g.width, g.height), 0, 0); RenderTexture.active = null; File.WriteAllBytes($"_buildlogs/bilder/token{k}.png", t.EncodeToPNG()); }
                }
                for (int k = 0; k < shots; k++) { while (Time.frameCount < n0 + k * every + 3) { slowest = Mathf.Min(slowest, Time.timeScale); yield return null; } film.Add(Snap()); }
                for (int k = 0; k < 500 && !(bool)Get(v, "ended_"); k++) yield return null; var sheet = new Texture2D(w * cols, h * 6, TextureFormat.RGB24, false); for (int k = 0; k < film.Count; k++) { sheet.SetPixels32(k % cols * w, (5 - k / cols) * h, w, h, film[k].GetPixels32()); UnityEngine.Object.Destroy(film[k]); } sheet.Apply(); File.WriteAllBytes($"_buildlogs/bilder/ende_{name}.png", sheet.EncodeToPNG()); UnityEngine.Object.Destroy(sheet);
                if (name == "sieg" || name == "niederlage") { if (slowest > .5f) errors.Add(name + ": keine Zeitlupe"); if (Time.timeScale != 1) errors.Add(name + ": Zeit läuft nicht wieder normal, " + Time.timeScale); }
                if (name == "niederlage")
                {
                    if (!GameObject.Find("Abgrund")) errors.Add("Abgrund ist zu, bevor das nächste Duell beginnt"); if (!GameObject.Find("Nebel")) errors.Add("Kein Nebel für den Verlierer"); typeof(Game).GetMethod("EndView", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(game, new object[] { false }); i = Frames(50); while (i.MoveNext()) yield return null;
                    if (GameObject.Find("Abgrund") || GameObject.Find("Nebel")) errors.Add("Abgrund oder Nebel bleibt nach dem Beenden"); else Debug.Log("[Spieltest] ok: Abgrund bleibt offen und ist nach dem Beenden zu");
                }
                if (bot) { float y = game.Rival.Feet.y; if (y > -5) errors.Add($"KI faellt nicht: {y:0.0}"); else Debug.Log($"[Spieltest] ok: KI ist mit dem Boden gefallen, {y:0.0} m");
                    // the rematch: the disk stands open and stays exactly like that, and nothing of the old duel clears away the new one
                    var own = game.arm; float least = 1, worst = 0; bool lazy = false; if (!own.Ready) errors.Add("Disk ist am Ende nicht offen"); v.YesKey(); if (Get(v, "panel") == null) errors.Add("Nach dem Sieg öffnet A kein Fenster"); else if (Get(v, "sure") == null || Get(v, "nope") == null) errors.Add("Rematch und Beenden hängen nicht an A und B"); for (int k = 0; k < 30; k++) yield return null; v.YesKey(); if (game.view != v) errors.Add("Alter Tastendruck beantwortet das Fenster"); typeof(Rig).GetProperty("TapBegan").SetValue(game.rig, Duell.Clock.Now); v.YesKey(); if (game.view == null || game.view == v) errors.Add("Rematch beginnt nicht"); for (int k = 0; k < 200; k++) { yield return null; least = Mathf.Min(least, (float)Get(own, "open")); lazy |= (bool)Get(own, "idle") || own.Shut; worst = Mathf.Max(worst, Mathf.Abs(game.Rival.Feet.y)); }
                    if (least < 1 || lazy || worst > 0) errors.Add($"Rematch: Disk {least:0.00} offen, in Ruhe {lazy}, KI {worst:0.0} m daneben"); else Debug.Log("[Spieltest] ok: Rematch, die Duel Disk bleibt offen stehen"); typeof(Game).GetMethod("EndView", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(game, new object[] { false }); i = Frames(60); while (i.MoveNext()) yield return null; if ((float)Get(own, "open") > 0) errors.Add("Nach dem Beenden klappt die Disk nicht ein"); game.Rival.End(); if (game.Rival.Feet.y != 0) errors.Add("KI kommt nicht zurück"); game.Rival.Dispose(); typeof(Game).GetProperty("Rival").SetValue(game, null); }
                if (name != "start" && name != "synchro" && name != "konter" && name != "auftritte") { if (!v.over || !(bool)Get(v, "ended_")) errors.Add(name + ": Duell nicht beendet"); } int left0 = ((FieldView)Get(v, "field")).cards.Values.Count(c => c && c.rec.ctrl == 0), left1 = ((FieldView)Get(v, "field")).cards.Values.Count(c => c && c.rec.ctrl == 1); Debug.Log($"[Spieltest] ok: Szene {name}, Karten auf dem Feld {left0} zu {left1}, langsamste Zeit {slowest:0.00}, neue Fehler {errors.Count - bad}");
                if (errors.Count > bad) foreach (var e in errors.Skip(bad).Take(3)) Debug.Log("[Effekt] FEHLER bei " + name + ": " + e.Replace("\n", " | ").Substring(0, Mathf.Min(600, e.Length)));
            }
            Time.captureDeltaTime = Duell.Clock.Step = 0; Time.timeScale = 1;
        }
    }
}
