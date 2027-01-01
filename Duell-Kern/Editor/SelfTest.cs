using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using Duell.Rules;
using UnityEditor;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>Checks everything that needs no headset. Throws on the first wrong result; runs before every APK.</summary>
    public static class SelfTest
    {
        /// <summary>The log of the game: quiet as long as all is well, one line for stutter, every error once.</summary>
        static void Notes()
        {
            var l = new System.Collections.Generic.List<string>(); var d = new Diary(l.Add, () => "hier"); for (int i = 0; i < 72 * 40; i++) d.Frame(1 / 72f); Ok(l.Count == 0, "Log: fluessiges Spiel schreibt nichts");
            d.Frame(.2f); d.Frame(.09f); for (int i = 0; i < 72 * 25; i++) d.Frame(1 / 72f); Ok(l.Count == 1 && l[0].Contains("200 ms (hier)") && l[0].StartsWith("Ruckler: 2 "), "Log: zwei Ruckler ergeben eine Zeile"); l.Clear();
            for (int i = 0; i < 40 * 21; i++) d.Frame(1 / 40f); Ok(l.Count == 2 && l[1].Contains("40 Bilder/s"), "Log: dauerhaft zu langsam wird notiert"); l.Clear();
            for (int i = 0; i < 5; i++) d.Seen("NullReferenceException: x\nmehr", "A.B ()\nC.D ()\n", LogType.Exception); d.Seen("nur so", "", LogType.Log); Ok(l.Count == 1 && l[0].Contains("x | A.B () | C.D ()"), "Log: derselbe Fehler steht nur einmal da");
            for (int i = 0; i < 99; i++) d.Seen("Fehler " + i, "", LogType.Error); Ok(l.Count == 31, "Log: laeuft nicht voll"); l.Clear(); d.Pause(true); d.Pause(false); d.Frame(2.5f); Ok(l.Count == 2, "Log: Aufsetzen der Brille zaehlt nicht als Ruckler");
        }
        /// <summary>What the game asks for when a card has to be chosen, for every card there is.</summary>
        static void Asked()
        {
            string Say(Filter f, string key) => Txt.Wanted(key, Rules.Duel.Wanted(f), f.min, f.max, 20); bool was = Settings.Now.german; Settings.Now.german = true; Ok(Say(new Filter { kind = CT.Monster, lvMin = 8, lvMax = 8 }, "doDiscard") == "Wirf 1 Monster der Stufe 8 ab", "Ansage: Wirf 1 Monster der Stufe 8 ab");
            var all = new SortedDictionary<string, string>(); void Go(List<Step> l, string card) { foreach (var s in l) { if (s.sel != null && s.sel.kind == SelKind.Choose && s.sel.f != null && Say(s.sel.f, "do" + s.op) is string t && !all.ContainsKey(t)) all[t] = card; if (s.branches != null) foreach (var b in s.branches) Go(b, card); if (s.later != null) Go(s.later, card); } }
            foreach (var d in Library.All) { var s = Library.Pool.ScriptOf(d); foreach (var e in s.effects) { Go(e.cost, d.name); Go(e.steps, d.name); } } Settings.Now.german = was; foreach (var a in all) Debug.Log("[Ansage] " + a.Key + "   <- " + a.Value);
        }
        static void Ok(bool b, string what) { if (!b) throw new Exception("Selbsttest: " + what); Debug.Log("[DuellTest] ok: " + what); }

        [MenuItem("Duell/Selbsttest")]
        public static void Run() { Notes(); Asked(); Messages(); Way(); FieldSpells(); Room(); Fit(); Decks(); Zips(); for (int i = 0; i < 12; i++) DuelOverLink(100 + i, i % 3 == 2); Debug.Log("[DuellTest] ok: 12 Duelle ueber die Bluetooth-Nachrichten, beide Seiten stimmen ueberein"); Texts(); }

        static void Messages()
        {
            var p = new PlayerPose { seq = 65535, aligned = true, left = true, right = true, head = new Pose(new Vector3(1.234f, 1.7f, -2.5f), Quaternion.Euler(10, 200, -5)), leftHand = new Pose(new Vector3(-.3f, 1f, .2f), Quaternion.Euler(80, 5, 60)), rightHand = Pose.identity };
            var bytes = Proto.PoseMsg(p); Ok(bytes.Length == 34, "Positionspaket hat 34 Byte"); var alone = p; alone.left = alone.right = false; Ok(Proto.PoseMsg(alone).Length == 14, "Ohne sichtbare Haende nur 14 Byte"); var still = p; still.seq++; Ok(!Proto.Moved(p, still), "Wer stillsteht, sendet nichts Neues"); still.head.position += Vector3.right * .01f; Ok(Proto.Moved(p, still), "Bewegung wird gesendet");
            using var r = new BinaryReader(new MemoryStream(bytes)); Ok((Msg)r.ReadByte() == Msg.Pose, "Nachrichtentyp"); var q = Proto.ReadPose(r); Ok(q.seq == p.seq && q.aligned && q.left && q.right && !q.mirrored, "Kennzeichen");
            Ok(Vector3.Distance(q.head.position, p.head.position) < .001f && Quaternion.Angle(q.leftHand.rotation, p.leftHand.rotation) < .25f && Quaternion.Angle(q.head.rotation, p.head.rotation) < .25f, "Positionen auf 1 mm und ein Viertel Grad genau");
            using var r2 = new BinaryReader(new MemoryStream(Proto.Ready(true, Vector3.one, new List<int> { 5, 6 }, new List<int> { 7 }))); r2.ReadByte(); var x = Proto.ReadReady(r2); Ok(x.on && x.main.SequenceEqual(new[] { 5, 6 }) && x.extra.SequenceEqual(new[] { 7 }), "Bereit-Nachricht mit Deck");
        }
        /// <summary>5D's: the direction comes from the way alone, swaying, standing and stepping back turn nothing, and places far away reach the other headset.</summary>
        static void Way()
        {
            var t = new Track(); const float dt = 1 / 72f; var p = Vector3.zero; float yaw = 0, most = 0, off = 0, pace = 0, last = 0; t.Begin(p, 0); int n = 0;
            void Go(float seconds, float speed, Func<float, float> turn, float sway, bool count) { for (float x = 0; x < seconds; x += dt) { n++; float c = n * dt; yaw += turn(x) * dt; p += Quaternion.Euler(0, yaw, 0) * Vector3.forward * speed * dt; var q = p + Quaternion.Euler(0, yaw, 0) * Vector3.right * Mathf.Sin(c * 6.283f * 1.1f) * sway + new Vector3(Mathf.Sin(c * 40), 0, Mathf.Cos(c * 37)) * .004f; t.Tick(q, dt); if (count) { off = Mathf.Max(off, Mathf.Abs(Mathf.DeltaAngle(t.yaw, yaw))); most = Mathf.Max(most, Mathf.Abs(Mathf.DeltaAngle(last, t.yaw)) / dt); pace = Mathf.Max(pace, Mathf.Abs(t.Pace - speed)); } last = t.yaw; } }
            Go(3, 4, _ => 0, .1f, false); Go(10, 4, _ => 0, .1f, true); Ok(off < 9 && most < 60 && pace < .6f, $"Fahrt geradeaus mit Schwung: Richtung hoechstens {off:0.0} Grad daneben, dreht {most:0} Grad/s, Tempo {pace:0.00} m/s daneben"); Ok((t.at - p).magnitude < .2f, $"Motorrad bleibt beim Spieler ({(t.at - p).magnitude:0.00} m)");
            off = most = pace = 0; Go(3, 4, _ => 30, .05f, false); Go(3, 4, _ => 30, .05f, true); Ok(off < 42, $"Kurve: {off:0} Grad hinterher"); Go(3, 4, _ => 0, .05f, false); off = Mathf.Abs(Mathf.DeltaAngle(t.yaw, yaw)); Ok(off < 9, $"Nach der Kurve wieder gerade ({off:0.0} Grad)");
            Go(2, 0, _ => 0, 0, false); float still = t.yaw; for (int i = 0; i < 72 * 20; i++) t.Tick(p + new Vector3(Mathf.Sin(i * .02f), 0, Mathf.Cos(i * .013f)) * .15f, dt); Ok(Mathf.Abs(Mathf.DeltaAngle(still, t.yaw)) < 4 && t.Pace < .31f, $"Stehen und Umsehen dreht nichts ({Mathf.DeltaAngle(still, t.yaw):0.0} Grad), Tacho {t.Pace:0.0}");
            still = t.yaw; float real = yaw; yaw += 180; Go(.9f, 1, _ => 0, 0, false); Go(1.5f, 0, _ => 0, 0, false); Ok(Mathf.Abs(Mathf.DeltaAngle(still, t.yaw)) < 6, $"Ein Schritt zurueck dreht nichts ({Mathf.DeltaAngle(still, t.yaw):0.0} Grad)"); Go(4, .9f, _ => 0, .03f, false); Ok(Mathf.Abs(Mathf.DeltaAngle(still, t.yaw)) < 8 && t.Way(t.yaw) < -.9f, $"Langsam rueckwaerts: es rollt rueckwaerts und behaelt seine Richtung ({Mathf.DeltaAngle(still, t.yaw):0.0} Grad)"); off = 0; t.Begin(p, still); for (int k = 0; k < 60; k++) { Go(.1f, .8f, _ => 0, .1f, false); off = Mathf.Max(off, Mathf.Abs(Mathf.DeltaAngle(still, t.yaw))); } Ok(off < 16, $"Auch wer dabei stark pendelt, rollt ruhig rueckwaerts (hoechstens {off:0} Grad)"); t.Begin(p, still); Go(1.5f, 0, _ => 0, 0, false); off = most = 0; float full = 0; for (int k = 0; k < 40; k++) { float w0 = t.yaw; Go(.1f, 2, _ => 0, 0, true); if (Mathf.Abs(Mathf.DeltaAngle(w0, t.yaw)) > 1) full += .1f; } Ok(Mathf.Abs(Mathf.DeltaAngle(yaw, t.yaw)) < 6 && most < 125 && full > 1.4f, $"Wer schneller wird, dessen Motorrad schwingt weich herum ({full:0.0} s, hoechstens {most:0} Grad/s)"); Ok(t.Way(t.yaw) > .9f, "danach faehrt es vorwaerts");
            still = t.yaw; yaw += 180; Go(12, 1, _ => 0, 0, false); Ok(Mathf.Abs(Mathf.DeltaAngle(yaw, t.yaw)) < 6, "Wer lange langsam zurueckgeht, dessen Motorrad kehrt auch um");
            { var st = new PlayerPose { aligned = true, stands = true, yaw = 33.5f, places = 0x1FABC, bike = new Vector3(-12.34f, 0, 5.68f), head = new Pose(Vector3.up, Quaternion.identity) }; using var sr = new System.IO.BinaryReader(new System.IO.MemoryStream(Proto.PoseMsg(st))); sr.ReadByte(); var sb = Proto.ReadPose(sr); Ok(sb.stands && !sb.rides && sb.places == 0x1FABC && (sb.bike - st.bike).magnitude < .02f && Mathf.Abs(sb.yaw - 33.5f) < .02f, "Das stehende Motorrad kommt beim anderen richtig an"); } { var st = new PlayerPose { aligned = true, stands = true, rise = 1.25f, yaw = 33.5f, bike = new Vector3(1, 0, 2), head = new Pose(Vector3.up, Quaternion.identity) }; using var sr = new System.IO.BinaryReader(new System.IO.MemoryStream(Proto.PoseMsg(st))); sr.ReadByte(); var sb = Proto.ReadPose(sr); Ok(sb.stands && Mathf.Abs(sb.rise - 1.25f) < .006f && (sb.bike - st.bike).magnitude < .02f, "Abgestellt an einem Hang: der andere erfährt auch die Höhe"); }
            var far = new PlayerPose { aligned = true, right = true, rides = true, rise = -3.27f, yaw = 271.5f, head = new Pose(new Vector3(-412.345f, 1.7f, 97.531f), Quaternion.Euler(0, 40, 0)), rightHand = new Pose(new Vector3(-412.1f, 1.1f, 97.9f), Quaternion.identity) }; using var r = new BinaryReader(new MemoryStream(Proto.PoseMsg(far))); r.ReadByte(); var b = Proto.ReadPose(r);
            Ok(b.rides && Mathf.Abs(b.rise + 3.27f) < .006f && Mathf.Abs(b.yaw - 271.5f) < .01f && Vector3.Distance(b.head.position, far.head.position) < .002f && Vector3.Distance(b.rightHand.position, far.rightHand.position) < .002f, "Auch 400 m weiter kommt die Position auf 2 mm genau an");
            Ok(Mathf.Abs(Ride.Size(6 * FieldView.Share) - Game.Arena(Vector3.zero, Vector3.forward * 6).Item2) < .001f && Ride.Size(8 * FieldView.Share) > 2.6f, "5D's: die Monster wachsen mit dem Abstand wie auf dem gemeinsamen Feld");
            foreach (int me in new[] { 0, 1 }) { var a = Ride.Spot(me, true, 0, 1, Ride.Reach(1)); var c = Ride.Spot(me, true, 1, 1, Ride.Reach(1)); Ok(Mathf.Sign(a.x) != Mathf.Sign(c.x) && Mathf.Min(Mathf.Abs(a.x), Mathf.Abs(c.x)) - .24f >= Ride.Lane - .001f, "Der Weg zwischen den Monstern ist frei"); }
        }
        /// <summary>5D's: from the hand no field spell can be played, in any other game it can.</summary>
        static void FieldSpells()
        {
            bool was = Settings.Now.goat; Settings.Now.goat = false; int[] seen = new int[2]; var place = Library.Pool.Named("Necrovalley"); var filler = Library.Pool.Named("Mystical Space Typhoon");
            for (int ride = 0; ride < 2; ride++)
            {
                var s = new DuelSetup { ride = ride == 1, seed = 5, first = 0 }; for (int p = 0; p < 2; p++) { s.main[p] = Enumerable.Range(0, 40).Select(i => i % 2 == 0 ? place.id : filler.id).ToList(); s.extra[p] = new List<int>(); } var host = new DuelHost(Library.Pool, s, false); host.Start(); int turns = 0; var clock = System.Diagnostics.Stopwatch.StartNew();
                while (turns < 30 && host.error == null && clock.Elapsed.TotalSeconds < 30)
                {
                    if (!host.outbox.TryDequeue(out var x)) { Thread.Yield(); continue; } using var r = new BinaryReader(new MemoryStream(x.data)); var m = (Msg)r.ReadByte(); if (m == Msg.Sync) { host.Played(x.to, r.ReadInt32(), false); continue; } if (m != Msg.Ask) continue; var q = AskMsg.Read(r); turns++;
                    seen[ride] += q.options.Count(o => o.id == place.id && (o.act == Act.Activate || o.act == Act.SetSpell)); int go = q.options.FindIndex(o => o.act == Act.EndTurn || o.act == Act.Pass || o.act == Act.No); var picks = go >= 0 ? new[] { go } : Enumerable.Range(0, Math.Min(q.min, q.options.Count)).ToArray(); host.Answer(x.to, q.nr, picks);
                }
                host.Stop(); if (host.error != null) throw new Exception("Selbsttest: " + host.error);
            }
            Settings.Now.goat = was; Ok(seen[0] > 0 && seen[1] == 0, $"Feldzauber von der Hand: sonst {seen[0]} mal angeboten, unterwegs {seen[1]} mal");
        }
        /// <summary>Fitting the disk: whatever way it sits, the three turns are three different axes, and + undoes -.</summary>
        static void Fit()
        {
            float off = 0, back = 0, shown = 0; foreach (var rot in new[] { Vector3.zero, new Vector3(-80, 0, 0), new Vector3(-90, 0, 0), new Vector3(-23, -14, 8), new Vector3(20, 90, 0), new Vector3(60, -120, 45) })
            {
                var q = Quaternion.Euler(rot); var axis = new Vector3[3];
                for (int n = 0; n < 3; n++) { var p = new ArmFit.Part { rot = rot }; ArmFit.Turn(p, n, 10); (Quaternion.Euler(p.rot) * Quaternion.Inverse(q)).ToAngleAxis(out _, out axis[n]); ArmFit.Turn(p, n, -10); back = Mathf.Max(back, Quaternion.Angle(q, Quaternion.Euler(p.rot))); }
                for (int n = 0; n < 3; n++) off = Mathf.Max(off, Mathf.Abs(Vector3.Dot(axis[n], axis[(n + 1) % 3]))); var t = ArmFit.Turns(rot); shown = Mathf.Max(shown, Quaternion.Angle(q, Quaternion.AngleAxis(t.x, Vector3.right) * Quaternion.AngleAxis(t.y, Vector3.up) * Quaternion.AngleAxis(t.z, Vector3.forward)));
            }
            {   // aiming at the opponent: any distance, any height, about the same angle for the hand
                var eye = new Vector3(0, 1.7f, 0); AimBody At(float far, float up, float high = 1.7f) => AimBody.Of(eye, new Vector3(0, high + up, far), new Vector3(0, up, far), 1, high > 1.5f); bool Hits(AimBody b, Vector3 at) => b.Near(eye, (at - eye).normalized);
                foreach (float far in new[] { 1.2f, 2f, 5f, 9f, 15f, 25f }) foreach (float up in new[] { 0f, 3f, 6f, -2f })
                {
                    if (far < 4 && up != 0) continue; var b = At(far, up); var chest = b.head + Vector3.down * .4f; float angle = Mathf.Atan2(b.radius, far) * Mathf.Rad2Deg; bool solid = b.Solid(eye, (chest - eye).normalized, out float along);
                    Ok(solid && Mathf.Abs(along - far) < .01f && Hits(b, b.feet) && Hits(b, chest) && Hits(b, b.head + Vector3.up * .9f) && Hits(b, chest + Vector3.right * b.radius * .9f) && !Hits(b, chest + Vector3.right * b.radius * 1.2f) && !Hits(b, new Vector3(0, 1.7f, -far)) && angle > 4.5f && angle < 17 && b.radius <= 2, $"Gegner anzielen, {far:0.0} m weit, {up:0} m hoeher: {b.radius:0.00} m um ihn, {angle:0} Grad");
                }
                { var lean = At(1.4f, 0, 1.2f); Ok(!lean.Solid(eye, (new Vector3(0, 0, 1.5f) - eye).normalized, out _) && lean.Solid(eye, (new Vector3(0, 1.05f, 1.4f) - eye).normalized, out _), "Beugt er sich ueber das Feld, sieht man darunter durch"); }
                Ok(FieldView.Climbed(1.7f, 1.7f) == 0 && FieldView.Climbed(1.93f, 1.7f) == 0 && FieldView.Climbed(1.1f, 1.7f) == 0 && FieldView.Climbed(.55f, 1.7f) == 0 && Mathf.Abs(FieldView.Climbed(4.7f, 1.7f) - 3) < .001f && Mathf.Abs(FieldView.Climbed(-.3f, 1.7f) + 2) < .001f && FieldView.Climbed(9, 0) == 0, "Deich und Bruecke: wer hoeher steht, hat dort seinen Boden; Hocken und Strecken aendern nichts");
            }
            foreach (bool ctl in new[] { true, false })
            {   // the standard of the app is shown as nothing at all; a key moves exactly its own number
                Ok(ArmFit.Line(Headset.Now.Disk(ctl), ctl) == "0 / 0 / 0 mm   0 / 0 / 0°   100 %", "Disk, Standard steht auf null: " + ArmFit.Line(Headset.Now.Disk(ctl), ctl));
                var b = Headset.Now.Disk(ctl); b.pos.y += .012f; b.pos.z -= .005f; ArmFit.Turn(b, 1, 10); b.size *= 1.05f; Ok(ArmFit.Line(b, ctl) == "0 / 12 / 5 mm   0 / 10 / 0°   105 %", "Disk verstellt: " + ArmFit.Line(b, ctl));
            }
            var u = ArmFit.Turns(new Vector3(-23, -14, 8)); Debug.Log($"[DuellTest] Disk drehen: Achsen {off:0.0000}, zurueck {back:0.000}, Anzeige {shown:0.000}; Controller neu {u.x:0.#} / {u.y:0.#} / {u.z:0.#}");
            Ok(off < .02f, "Disk anpassen: drei Tasten, drei Achsen senkrecht zueinander, in jeder Lage"); Ok(back < .1f, "Disk anpassen: Minus macht Plus rueckgaengig"); Ok(shown < .2f, "Disk anpassen: die gezeigten Winkel beschreiben die Lage");
        }
        static void Room()
        {
            // the same real points seen by two headsets whose rooms are turned, shifted and have a different floor
            var turn = Quaternion.Euler(0, 137, 0); Vector3 There(Vector3 p) => turn * p + new Vector3(-3, .07f, 5); Pose ThereP(Pose p) => new Pose(There(p.position), turn * p.rotation); var thing = new Pose(new Vector3(1.5f, 1.2f, 3f), Quaternion.Euler(10, 40, 0));
            float Error(Overlay.Fit f, out float angle) { var frame = new Pose(new Vector3(.2f, 0, .4f), Quaternion.Euler(0, 20, 0)); SharedSpace.Place(frame, "a"); var s1 = SharedSpace.ToShared(thing); Ok(Vector3.Distance(SharedSpace.ToWorld(s1).position, thing.position) < 1e-4f, "Hin- und Rueckrechnung"); SharedSpace.Place(f.ToB(frame), "a"); var s2 = SharedSpace.ToShared(ThereP(thing)); angle = Quaternion.Angle(s1.rotation, s2.rotation); return Vector3.ProjectOnPlane(s1.position - s2.position, Vector3.up).magnitude; }
            Vector3 m1 = new Vector3(.4f, 0, 1f), m2 = new Vector3(2f, 0, 1.6f); var two = Overlay.Solve(new List<(Vector3, Vector3)> { (m1, There(m1)), (m2, There(m2)) }); Ok(two.ok && Error(two, out float w) < .001f && w < .05f, "Zwei Punkte: beide Headsets sehen dasselbe an derselben Stelle"); Ok(!Overlay.Solve(new List<(Vector3, Vector3)> { (m1, There(m1)), (m1, There(m1)) }).ok, "Zweimal derselbe Punkt wird abgelehnt");
            foreach (var (kind, cancel, min, want) in new[] { (Ask.Idle, false, 1, "3"), (Ask.Chain, true, 1, "3"), (Ask.Cards, true, 1, ""), (Ask.Cards, false, 2, "0,1"), (Ask.YesNo, false, 1, "0") }) { var q = new Question { kind = kind, cancel = cancel, min = min, max = 3 }; for (int k = 0; k < 4; k++) q.options.Add(new Choice()); Ok(string.Join(",", DuelHost.Plainest(q)) == want, "KI denkt sich fest, einfachste Antwort auf " + kind + ": " + want); }
            { var r = new Rouser(); var at = new System.Collections.Generic.List<int>(); for (int t = 0; t < 300; t++) if (r.Due(false, t)) at.Add(t); Ok(string.Join(",", at) == "4,12,28,60", "Nichts zu sehen: Handerkennung neu gestartet nach " + string.Join(", ", at) + " s, dann Ruhe"); bool woke = false; for (int t = 300; t < 400; t++) woke |= r.Due(t % 3 == 0, t); Ok(!woke, "Solange ab und zu etwas zu sehen ist: kein Neustart"); r.Again(); r.Due(false, 400); Ok(r.Due(false, 405), "Nach einem Fenster des Systems zaehlt es neu"); }
            // the floors: the same real point has to be at the same height for both afterwards, and what was really measured stays as it is
            foreach (var (h, a, b, eye, eyes, who) in new[] { (.3f, true, false, 1.7f, 1.7f, 1), (.3f, false, true, 1.7f, 1.7f, 2), (-.66f, false, false, 1.7f, 2.4f, 1), (.4f, false, false, 2.1f, 1.7f, 2), (-.2f, false, false, 1.7f, 1.8f, 0), (1.67f, false, false, 1.1f, -.5f, 1), (-1.67f, false, false, -.5f, 1.1f, 2), (-1.67f, false, false, 0, 1.65f, 2) })
            { Meet.Share(h, a, b, eye, eyes, out float mine, out float foe); Ok(Mathf.Abs(h - mine + foe) < 1e-4f && (who != 1 || mine == 0) && (who != 2 || foe == 0), $"Boden {h * 100:0} cm verschieden, richtig ist {(who == 0 ? "die Mitte" : who == 1 ? "der eigene" : "der andere")}: danach gleich hoch"); }
            { Meet.Share(.3f, true, true, 1.7f, 1.7f, out float mine, out float foe); Ok(mine == 0 && foe == 0, "Beide Boeden gemessen: keiner wird verschoben"); }
            var frameA = new Pose(new Vector3(1, 0, 2), Quaternion.Euler(0, 33, 0)); var back = two.ToA(two.ToB(frameA)); Ok(Vector3.Distance(back.position, frameA.position) < 1e-3f && Quaternion.Angle(back.rotation, frameA.rotation) < .05f, "Hin und her zwischen beiden Raeumen");
            // fist against fist: triggers held on the way, a stop, about a second of touch, then away again with the triggers still held
            var dice = new System.Random(5); float Rnd(float r) => (float)(dice.NextDouble() * 2 - 1) * r; var far = new List<float>(); float slow = 0; string all = ""; int early = 0, after = 0, corrected = 0;
            for (int run = 0; run < 60; run++)
            {
                var t = new FistTrack(); float clock = Rnd(500), late = .02f + run % 5 * .02f, sent = 0, open = .15f + run % 3 * .06f, setAt = -1; var mail = new Queue<(float at, float clock, Vector3 l, Vector3 r, bool on)>(); float reach = Rnd(.03f), skew = Rnd(.01f); Overlay.Fit f = default; int answers = 0; bool pause = run % 4 == 3; float hit = pause ? 3.2f : 1.8f;      // pause: both stop one metre apart on the way
                for (float now = 0; now < hit + 3.5f; now += 1 / 72f)
                {
                    bool on = run % 5 != 4 || now > hit + .2f; float way = Mathf.Max(0, hit - now), leave = Mathf.Max(0, now - hit - 1.1f), away = pause ? way > 1.8f ? .5f + (way - 1.8f) : way > .6f ? .5f : way * .5f / .6f : way * .8f; away = Mathf.Max(away, Mathf.Min(1.2f, leave)) * 1.6f;
                    var mid = new Vector3(Mathf.Sin(now * 2) * .012f, 1.2f, .45f + Mathf.Cos(now * 1.7f) * .01f - away / 2); var side = Quaternion.Euler(0, Mathf.Sin(now * 1.3f) * 3, 0) * Vector3.right * open; Vector3 N() => new Vector3(Rnd(.004f), Rnd(.004f), Rnd(.004f));
                    Vector3 left = mid - side, right = mid + side, gap = Vector3.forward * (reach + away); t.Mine(now, left + N(), right + N()); if (now >= sent) { sent = now + 1 / 40f; mail.Enqueue((now + late + Mathf.Abs(Rnd(.02f)), now + clock, There(right + gap + Vector3.forward * skew + N()), There(left + gap + N()), on)); }      // the friend's left fist is on the own right one
                    while (mail.Count > 0 && mail.Peek().at <= now) { var x = mail.Dequeue(); bool again = t.Set; if (!t.Theirs(now, x.clock, x.l, x.r, x.on, out var g)) continue; if (now < hit - .1f) early++; else { if (setAt < 0) { setAt = now - hit; if (pause) corrected++; } if (now > hit + 1.6f) after++; f = g; answers++; } }
                }
                Ok(setAt >= 0, "Einschlagen: Durchgang " + run); slow = Mathf.Max(slow, setAt); far.Add(Error(f, out _)); all += $" {far[run] * 100:0}{(pause ? "p" : "")}/{answers}";
            }
            far.Sort(); Debug.Log($"[DuellTest] Einschlagen, Fehler in 3 m Entfernung, cm/Antworten:{all}; zu frueh gesetzt {early}, davon berichtigt {corrected}"); Ok(slow < 1 && far[30] < .12f && far[59] < .3f, $"Einschlagen: Raum steht nach hoechstens {slow:0.00} s, Fehler in 3 m Entfernung meist {far[30] * 100:0} cm, hoechstens {far[59] * 100:0} cm"); Ok(after == 0, "Weggehen mit gehaltenen Triggern aendert nichts mehr");
            // what cannot be: never came together, different width, different height, still moving, not all triggers
            bool Any(Func<float, (Vector3 l, Vector3 r, Vector3 fl, Vector3 fr, bool on)> how) { var t = new FistTrack(); for (float now = 0; now < 3; now += 1 / 40f) { var x = how(now); t.Mine(now, x.l, x.r); if (t.Theirs(now, now, There(x.fl), There(x.fr), x.on, out _)) return true; } return false; }
            Vector3 A(float x, float y = 1, float z = .4f) => new Vector3(x, y, z); float Come(float n) => .4f + Mathf.Max(0, 1 - n) * .8f;
            Ok(Any(n => (A(-.2f), A(.2f), A(.2f, 1, Come(n)), A(-.2f, 1, Come(n)), true)), "Einer steht schon da, der andere kommt dazu: gesetzt"); Ok(Any(n => (A(-.2f), A(.2f), A(.2f), A(-.2f), n > 1)), "Faeuste schon aneinander, dann erst gedrueckt: gesetzt");
            Ok(!Any(n => (A(-.2f), A(.2f), A(.5f, 1, Come(n)), A(-.3f, 1, Come(n)), true)), "Verschieden weit auseinander: nichts"); Ok(!Any(n => (A(-.2f), A(.2f), A(.2f, 1.3f, Come(n)), A(-.2f, 1, Come(n)), true)), "Schief gegeneinander: nichts"); Ok(!Any(n => (A(-.2f), A(.2f), A(.2f, 1, Come(n)), A(-.2f, 1, Come(n)), false)), "Nicht alle vier Trigger: nichts"); Ok(!Any(n => { var w = Vector3.up * Mathf.Sin(n * 9) * .15f; return (A(-.2f) + w, A(.2f) + w, A(.2f) + w, A(-.2f) + w, true); }), "Haende in schneller Bewegung: nichts");
            Ok(Any(n => (A(-.2f), A(.2f), A(.2f, 1.66f, Come(n)), A(-.2f, 1.66f, Come(n)), true)), "Boeden 66 cm verschieden (so war es am 23.12. zwischen Quest und Pico): trotzdem gesetzt"); Ok(Any(n => (A(-.2f), A(.2f), A(.2f), A(-.2f), n > .1f && (n < .5f || n > .7f))), "Kurz losgelassen und wieder gedrueckt: gesetzt");
            // hands that get lost or mixed up when they meet
            {
                var h = new FistHold(); float worst = 0; bool lostOnce = false; for (float now = 0; now < 2.5f; now += 1 / 72f) { float z = Mathf.Min(.45f, .2f + now * .25f) + Mathf.Sin(now * 8) * .01f; Vector3 l = new Vector3(-.2f, 1.2f, z), r = new Vector3(.2f, 1.2f, z); bool gone = now > .95f && now < 1.7f, both = now > 1.9f && now < 2.3f, mixed = now > 1.2f && now < 1.4f; h.Tick(new[] { new Rig.FistState { seen = !both, closed = now % .5f > .06f, at = l }, new Rig.FistState { seen = !both && (!gone || mixed), closed = true, at = mixed ? r + Vector3.forward * .3f + Vector3.left * .4f : r } }, 1 / 72f); if (now < .1f) continue; lostOnce |= !h.now[0].seen || !h.now[1].seen || !h.now[0].closed || !h.now[1].closed; worst = Mathf.Max(worst, (h.now[0].at - l).magnitude, (h.now[1].at - r).magnitude); }
                Ok(!lostOnce && worst < .04f, $"Kurz verlorene und verwechselte Haende werden ueberbrueckt, Abweichung hoechstens {worst * 100:0.0} cm"); for (int i = 0; i < 120; i++) h.Tick(new Rig.FistState[2], 1 / 72f); Ok(!h.now[0].seen, "Laenger verlorene Haende gelten nicht mehr");
            }
            // the wrist of a bare hand: rests although the headset trembles, bridges gaps and jumps, follows a real movement
            {
                var c = new Steady(); var rnd = new System.Random(3); float J(float a) => ((float)rnd.NextDouble() * 2 - 1) * a; float still = 0, turned = 0, lag = 0, now = 0; bool gone = false; Vector3 home = new Vector3(-.2f, 1.2f, .4f); Pose first = default;
                for (int i = 0; i < 360; i++, now += 1 / 72f) { bool seen = i % 100 < 80 || i < 100; var p = home + new Vector3(J(.003f), J(.003f), J(.003f)); var q = Quaternion.Euler(J(1.5f), J(1.5f), J(1.5f)); if (i % 90 > 60 && i % 90 < 66) { p += new Vector3(.3f, -.2f, 0); q = Quaternion.Euler(0, 120, 90); } bool on = c.Take(seen, new Pose(p, q), now, out var calm); gone |= !on; if (i == 30) first = calm; if (i > 30) { still = Mathf.Max(still, Vector3.Distance(calm.position, first.position)); turned = Mathf.Max(turned, Quaternion.Angle(calm.rotation, first.rotation)); } }
                Ok(!gone && still < .004f && turned < 2.5f, $"Ruhende Hand trotz Zittern, Aussetzern und Spruengen: hoechstens {still * 1000:0.0} mm und {turned:0.0} Grad"); for (int i = 0; i < 72; i++, now += 1 / 72f) { var p = home + Vector3.right * (i / 72f * 1.2f); c.Take(true, new Pose(p, Quaternion.identity), now, out var calm); if (i > 10) lag = Mathf.Max(lag, Vector3.Distance(calm.position, p)); }
                Ok(lag < .03f, $"Schnelle Hand (1,2 m/s): die Disk haengt hoechstens {lag * 100:0.0} cm nach"); bool left = true; for (int i = 0; i < 60; i++, now += 1 / 72f) left = c.Take(false, default, now, out _); Ok(!left, "Hand laenger weg: keine Disk"); Ok(c.Take(true, new Pose(Vector3.one, Quaternion.identity), now, out var home2) && home2.position == Vector3.one, "Hand wieder da: sofort am richtigen Ort");
                var f = Proto.ReadFit(new System.IO.BinaryReader(new System.IO.MemoryStream(Proto.Fit(Vector3.one, Vector3.up, 1.3f, true).Skip(1).ToArray()))); Ok(f.hand && f.size == 1.3f && f.pos == Vector3.one, "Sitz der Disk mit blosser Hand kommt an");
            }
            SharedSpace.Aligned = false; SharedSpace.Code = ""; SharedSpace.Frame = Pose.identity; var head = new Pose(new Vector3(0, 1.7f, 0), Quaternion.identity); var wr = new Pose(new Vector3(-.1f, 1.25f, .35f), Quaternion.Euler(0, 60, 0)); var d0 = Forearm.Direction(head, wr);
            Ok(Vector3.Angle(d0, Forearm.Direction(head, new Pose(wr.position, wr.rotation * Quaternion.Euler(20, 0, 0)))) < 12f && Vector3.Angle(d0, wr.forward) <= 45.1f, "Abgeknickte Hand kippt das Armgeraet nur wenig"); wr = new Pose(new Vector3(.12f, 1.35f, .4f), Quaternion.LookRotation(new Vector3(1, .05f, .15f))); Ok(Vector3.Angle(Forearm.Direction(head, wr), wr.forward) < 25f, "Armgeraet folgt einem quer gehaltenen Unterarm");
        }
        static bool Starter(Deck d) => d.Playable && d.main.Count == 40 && d.extra.Count < 8 && d.main.Concat(d.extra).Select(Library.Get).All(c => c.IsMonster ? c.frame != "normal" && (Library.ModelIds.Count < 50 || Library.ModelIds.Contains(c.id)) : Shows.Own(c.name)) && d.main.Concat(d.extra).GroupBy(x => x).All(g => g.Count() == 1);
        static void Decks()
        {
            Ok(Mathf.Abs(Monster.Tall(.8f) - .21f) < .005f && Mathf.Abs(Monster.Tall(2) - .42f) < .005f && Mathf.Abs(Monster.Tall(10) - 1) < .02f && Monster.Tall(.35f) is > .13f and < .16f, "Monstergrößen: Junk Synchron .21, ein Krieger doppelt so hoch, ein großer Drache 1");
            { int Id(string n) => Library.Pool.Named(n).id; var row = new[] { "Kuriboh", "Sangan", "Card Trooper", "Dark Magician", "Caius the Shadow Monarch", "Blue-Eyes White Dragon", "Obelisk the Tormentor" }; float was = 0; bool rising = true; foreach (var n in row) { float now = Monster.Tall(Library.Meters(Id(n))); rising &= now > was * (was > 0 ? 1.1f : 1); was = now; } Ok(rising, "Monstergrößen: von Kuriboh bis Obelisk wird jedes größer, auch wenn das kleinere durch ATK wächst"); }
            Ok(Txt.Has("deck.bad") && Txt.Has("deck.bad.goat"), "Hinweis bei unspielbarem Deck hat einen Text");
            { var from = Library.ModelIds.Where(x => x > 0).GroupBy(Library.From).ToDictionary(g => g.Key, g => g.Count()); Ok(!from.ContainsKey(0) && Library.ModelIds.Where(x => x > 0 && Library.From(x) == 1).All(Library.Local.ContainsKey), "Von jedem 3D-Modell ist bekannt, woher es kommt: " + string.Join(", ", from.OrderBy(g => g.Key).Select(g => Txt.Of(Library.Origins[g.Key]) + " " + g.Value))); }
            { var none = Library.ModelIds.Where(x => x > 0 && Library.Shape(x).x <= 0).ToList(); Ok(none.Count == 0, "Jedes 3D-Modell ist gemessen (Masse.txt), es fehlen " + none.Count + " " + string.Join(" ", none.Take(10))); }
            Settings.Now.goat = false; Ok(Library.All.Count > 3600, Library.All.Count + " Karten geladen"); Ok(Deck.Samples.Count == 4 && Deck.Samples.All(Starter), "Edison: alle vier Decks turnierlegal, jede Karte einmal, kein normales Monster, Zauber und Fallen mit Animation"); var d = new Deck(); int id = Library.Pool.Named("Kuriboh").id; for (int i = 0; i < 5; i++) d.Add(id); Ok(d.Count(id) == 3, "Hoechstens drei Kopien");
            Ok(Library.Limit(Library.Pool.Named("Raigeki").id) == 0 && Library.Limit(Library.Pool.Named("Heavy Storm").id) == 1, "Edison-Liste greift"); var y = Deck.FromYdk($"#created\n#main\n{id}\n{id}\n1\n#extra\n!side\n{id}\n", out int bad); Ok(y.main.Count == 2 && bad == 1, "YDK-Datei wird gelesen"); { var z = Deck.FromYdk("#main\n40044938\n77565224\n80604111\n81439174\n10000020\n#extra\n7391468\n", out int no); string Names(List<int> l) => string.Join("|", l.Select(x => Library.Get(x).name).OrderBy(x => x, System.StringComparer.Ordinal)); Ok(Names(z.main) == "Elemental HERO Stratos|Foolish Burial|Future Fusion|Ultimate Offering" && Names(z.extra) == "Goyo Guardian" && no == 1, "YDK-Datei: andere Artwork-Nummern finden ihre Karte"); }
            Settings.Now.goat = true; Ok(Library.All.Count == 1699 && !Library.All.Any(c => c.frame == "synchro"), "Goat: nur die 1699 erlaubten Karten, kein Synchro"); Ok(Deck.Samples.Count == 4 && Deck.Samples.All(k => Starter(k) && k.main.Concat(k.extra).All(Library.Legal)), "Goat: alle vier Decks ebenso"); Ok(Library.Limit(Library.Pool.Named("Pot of Greed").id) == 1 && Library.Limit(Library.Pool.Named("Stardust Dragon").id) == 0 && !new Deck().Add(Library.Pool.Named("Gorz the Emissary of Darkness").id), "Goat-Liste greift, Edison-Karten kommen nicht hinein"); Settings.Now.goat = false; Ok(Library.Limit(Library.Pool.Named("Pot of Greed").id) == 0, "Edison bleibt davon unberuehrt");
        }
        static void Zips()
        {
            Ok(new[] { "BlueDuel-Inhalt.zip", "BlueDuel-Inhalt-Bilder.zip", "blueduel-inhalt-modelle (1).zip" }.All(n => ZipImport.NameFits(ZipImport.Content, n)), "Passende ZIP-Namen erkannt");
            Ok(new[] { "Cross Duel Models (2.0).rar", "yu_gi_oh__cross_duel_3d_models.zip", "CrossDuel.rar" }.All(n => ZipImport.NameFits(ZipImport.Cross, n)) && !new[] { "Cross Duel Models.rar.crdownload", "Cross.rar", "Duell-Models-BlueDuel.zip", "Urlaub.rar" }.Any(n => ZipImport.NameFits(ZipImport.Cross, n)), "Cross-Duel-Archiv am Namen erkannt");
            Ok(Library.CardOf("Dark Magician.glb") == 46986414 && Library.CardOf("x/Dunkler Magier (1).fbx") == 46986414 && Library.CardOf("dark_magician-2.zip") == 46986414 && Library.CardOf("46986414.glb") == 46986414 && ZipImport.NameFits(ZipImport.Own, "46986414.jpg"), "Ein Monster ist eine Datei, benannt wie die Karte");
            Ok(new[] { "Dark Magician.jpg", "Dark.glb", "Magier Urlaub.zip", "Dark Magician.pdf", "IMG_2024.jpg", "12345.png", "Dark Magician Deck.zip" }.All(n => !ZipImport.NameFits(ZipImport.Own, n)), "Andere Dateien bleiben unberührt");
            var mons = ZipImport.Figures(); Ok(mons.Count(x => x > 0) >= 2315 && !mons.Contains(Library.Pool.Named("Mirror Force").id) && mons.Contains(46986414) && ZipImport.Codes().Count == 76, mons.Count + " Hologramme gesucht, nur von Monstern");
            Ok(new[] { "Urlaub.zip", "BlueDuel.zip", "BlueDuel-main.zip", "BlueDuel-Inhalte.zip", "Mein BlueDuel-Inhalt.zip", "BlueDuel-Inhalt.zip.part", "Duell-Models-Quest.zip", "Duell-Artworks-Edison.zip" }.All(n => new[] { ZipImport.Content, ZipImport.Cross, ZipImport.Holos, ZipImport.Own }.All(p => !ZipImport.NameFits(p, n))), "Fremde Dateien werden nie angefasst");
            string dir = Path.Combine(Path.GetTempPath(), "duelltest" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
            try
            {
                string Zip(string name, params (string, int)[] files) { var f = Path.Combine(dir, name); using var z = ZipFile.Open(f, ZipArchiveMode.Create); foreach (var (n, size) in files) using (var s = z.CreateEntry(n).Open()) s.Write(new byte[size], 0, size); return f; }
                string root = Path.Combine(dir, "Inhalt"), good = Zip("BlueDuel-Inhalt.zip", ("Pack/Karten/1.jpg", 5000), ("Karten/2.png", 70), ("../boese.jpg", 9), ("Karten/lies.txt", 3)); ZipImport.Unpack(good, root, _ => { });
                Ok(Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(Path.GetFileName).OrderBy(x => x).SequenceEqual(new[] { "1.jpg", "2.png" }) && new FileInfo(Path.Combine(root, "Karten", "1.jpg")).Length == 5000, "ZIP wird vollstaendig entpackt, Fremdes bleibt draussen");
                void Fails(string f, string what) { bool ok = false; try { ZipImport.Unpack(f, root, _ => { }); } catch (Exception) { ok = true; } Ok(ok && Directory.GetFiles(Path.Combine(root, "Karten")).Length == 2 && File.Exists(f), what); }
                Fails(Zip("falsch.zip", ("Bilder/1.jpg", 10)), "ZIP ohne passenden Ordner wird abgelehnt und bleibt liegen"); var raw = File.ReadAllBytes(good); var half = Path.Combine(dir, "halb.zip"); File.WriteAllBytes(half, raw.Take(raw.Length / 2).ToArray()); Fails(half, "Halb kopierte ZIP wird abgelehnt und bleibt liegen");
                string Pack_(string name, string list, params int[] ids) { var f = Path.Combine(dir, name); using var z = ZipFile.Open(f, ZipArchiveMode.Create); foreach (int n in ids) using (var s = z.CreateEntry($"Modelle/{n}.bdm").Open()) s.Write(new byte[ids.Length], 0, ids.Length); if (list != null) using (var s = new StreamWriter(z.CreateEntry("Modelle/lokal.txt").Open())) s.Write(list); return f; }
                string there = Path.Combine(root, "Modelle"); ZipImport.Unpack(Pack_("a.zip", "1 1 1\n2 1 1\n", 1, 2, 3), root, _ => { }); ZipImport.Unpack(Pack_("b.zip", "4 1 1\n", 2, 4), root, _ => { }); File.WriteAllText(Path.Combine(there, "9.bundle"), "alt"); ZipImport.Tidy(root);
                Ok(Directory.GetFiles(there, "*.bdm").Length == 4 && Directory.GetFiles(there).Length == 5 && new FileInfo(Path.Combine(there, "2.bdm")).Length == 2 && new FileInfo(Path.Combine(there, "1.bdm")).Length == 3 && File.ReadAllLines(Path.Combine(there, "lokal.txt")).SequenceEqual(new[] { "1 1 1", "4 1 1" }) && Directory.GetFiles(Path.Combine(root, "Karten")).Length == 2, "Weiterer Inhalt: Neues kommt dazu, Gleiches wird ersetzt, der Rest bleibt");
            }
            finally { Directory.Delete(dir, true); }
        }

        /// <summary>Two players who only know what the messages tell them. Afterwards both must see the true table and nothing hidden.</summary>
        static void DuelOverLink(int seed, bool reconnect)
        {
            var rnd = new System.Random(seed); Settings.Now.goat = seed % 2 == 1; var s = new DuelSetup { goat = Library.Goat, seed = seed, first = seed & 1 }; for (int p = 0; p < 2; p++) { var d = Deck.Sample(rnd.Next(Deck.Samples.Count)); s.main[p] = d.main; s.extra[p] = d.extra; } var host = new DuelHost(Library.Pool, s, false); var board = new[] { new Board(), new Board() }; var fair = new[] { new HashSet<int>(), new HashSet<int>() }; host.Start(); int asks = 0, answered = 0, biggest = 0, winner = -1; List<int> way = null; int wayOf = -1, came = 0; var clock = System.Diagnostics.Stopwatch.StartNew(); bool open = true;
            while (open)
            {
                if (host.error != null) throw new Exception("Selbsttest: Regelwerk, Startwert " + seed + ": " + host.error); if (clock.Elapsed.TotalSeconds > 60) throw new Exception($"Selbsttest: Duell {seed} haengt nach {asks} Fragen"); if (!host.outbox.TryDequeue(out var x)) { Thread.Yield(); continue; }
                biggest = Math.Max(biggest, x.data.Length); using var r = new BinaryReader(new MemoryStream(x.data)); var m = (Msg)r.ReadByte();
                if (m == Msg.Frame) { var f = Frame.Read(r); board[x.to].Apply(f); Learn(fair[x.to], f, x.to); if (f.hasNote && f.kind == NoteKind.Win) { winner = f.player; open = x.to != 1; } }
                else if (m == Msg.Sync) { int nr = r.ReadInt32(); if (reconnect && nr % 50 == 0 && x.to == 0) host.Resume(); using var a = new BinaryReader(new MemoryStream(Proto.Played(nr, rnd.Next(5) == 0))); a.ReadByte(); int back = a.ReadInt32(); host.Played(x.to, back, a.ReadBoolean()); }
                else if (m == Msg.Ask)
                {
                    var q = AskMsg.Read(r); if (q.nr <= answered) continue; asks++;      // sent once more after a lost connection, the host is already further
                    Check(host.duel, board, fair, seed); foreach (var o in q.options) if (o.uid >= 0 && o.id == 0) { var c = host.duel.cards[o.uid]; if (c.owner == x.to && c.ctrl == x.to && c.loc != Loc.Deck) throw new Exception($"Selbsttest: eigene Karte {c.def.name} fehlt in der Frage {q.key}"); }
                    if (reconnect && asks % 40 == 0) { if (x.to == 1) { host.Resume(); reconnect = asks < 200; continue; } host.Resume(); }
                    if (asks > 1500) { host.GiveUp(0); continue; }
                    int n = q.kind == Ask.Cards ? Math.Min(q.options.Count, rnd.Next(q.min, Math.Min(q.max, q.options.Count) + 1)) : 1; var picks = Enumerable.Range(0, q.options.Count).OrderBy(_ => rnd.Next()).Take(n).ToArray();
                    // a monster of the extra deck with the material the rules have named for it: exactly these have to be enough
                    if (way != null && q.kind == Ask.Cards && q.source == wayOf && way.Count > 0) { int w = q.options.FindIndex(o => way.Contains(o.uid)); if (w < 0) throw new Exception($"Selbsttest: Duell {seed}: genanntes Material wird nicht angenommen ({q.key})"); way.Remove(q.options[w].uid); picks = new[] { w }; if (way.Count == 0) came++; }
                    if (q.kind == Ask.Idle) { if (way != null && way.Count > 0) throw new Exception($"Selbsttest: Duell {seed}: Material blieb übrig"); way = null; int e = q.options.FindIndex(o => o.act == Act.SpecialSummon && o.text.StartsWith("=")); if (e >= 0) { picks = new[] { e }; wayOf = q.options[e].uid; var sets = q.options[e].text.Substring(1).Split(';'); way = sets[rnd.Next(sets.Length)].Split(',').Select(int.Parse).ToList(); } }
                    using var a = new BinaryReader(new MemoryStream(Proto.Answer(q.nr, picks, -1, q.key == "doSummon" || q.key == "target" && q.arg == "Summon" ? picks.Select(_ => rnd.Next(5)).ToArray() : null))); a.ReadByte(); var z = Proto.ReadAnswer(a); answered = q.nr; host.Answer(x.to, z.question, z.picks, z.place, Proto.ReadSeats(a, z.picks.Length));
                }
            }
            host.Stop(); if (biggest > 60000) throw new Exception("Selbsttest: Nachricht zu gross: " + biggest); Debug.Log($"[DuellTest] Duell {seed}: {asks} Fragen, Zug {board[0].turn}, Sieger {winner}, groesste Nachricht {biggest} Byte, {came} aus dem Extra-Deck mit genanntem Material, {host.duel.Laid} durch Effekte genau dorthin, wo sie abgelegt wurden");
        }
        /// <summary>What a player knows by right, kept from the messages alone and without asking the rules: cards that lay open, were shown or were their own. Back in the deck, or lost among the other cards of a hand, they are unknown again.</summary>
        static void Learn(HashSet<int> fair, Frame f, int v)
        {
            foreach (var r in f.cards) if (r.loc == Loc.Deck || r.loc == Loc.Hand && r.id == 0) fair.Remove(r.uid); else if (r.id != 0 && (r.loc == Loc.Grave || (r.OnField || r.loc == Loc.Banish) && r.faceUp || r.OnField && r.ctrl == v || r.loc == Loc.Hand && r.owner == v)) fair.Add(r.uid);
            if (f.hasNote && f.kind == NoteKind.Reveal && f.a >= 0 && f.aId != 0) fair.Add(f.a);
        }
        static void Check(Rules.Duel d, Board[] b, HashSet<int>[] fair, int seed)
        {
            for (int v = 0; v < 2; v++)
            {
                if (b[v].lp[0] != d.P[0].lp || b[v].lp[1] != d.P[1].lp || b[v].turn != d.turn) throw new Exception($"Selbsttest: Duell {seed}: Lebenspunkte oder Zug weichen ab");
                foreach (var c in d.cards)
                {
                    if (!b[v].cards.TryGetValue(c.uid, out var r)) { if (c.loc != Loc.None) throw new Exception($"Selbsttest: {c.def.name} fehlt bei Spieler {v}"); continue; }
                    if (r.loc != c.loc || c.OnField && (r.seq != c.seq || r.ctrl != c.ctrl || r.faceUp != c.faceUp || r.id != 0 && (r.atk != c.atk || r.def != c.dfs))) throw new Exception($"Selbsttest: {c.def.name} weicht bei Spieler {v} ab ({r.loc} statt {c.loc})");
                    bool secret = c.loc == Loc.Deck || c.OnField && !c.faceUp && c.ctrl != v || c.loc == Loc.Extra && c.owner != v; if (c.OnField && fair[v].Contains(c.uid)) secret = false; /* it lay open before: both go on knowing it */ if (secret && r.id != 0) throw new Exception($"Selbsttest: Spieler {v} erfaehrt eine verdeckte Karte (Duell {seed}, Zug {d.turn}, {c.def.name}, {c.loc})");
                    bool own = c.loc == Loc.Hand && c.owner == v || c.loc == Loc.Grave || c.OnField && c.faceUp; if (own && r.id == 0) throw new Exception($"Selbsttest: Spieler {v} sieht {c.def.name} nicht ({c.loc})");
                }
            }
        }
        /// <summary>Every text key used in the code exists.</summary>
        static void Texts()
        {
            var bare = Library.Pool.byId.Values.Where(c => c.IsMonster && (CardFace.Badge(c).ball < 0 || CardFace.Badge(c).kind < 0)).Select(c => $"{c.name} ({c.type}, {c.attr})").ToList(); if (bare.Count > 0 || !Resources.Load<Texture2D>("Zeichen")) throw new Exception("Selbsttest: ohne Zeichen: " + string.Join(", ", bare.Take(8))); Debug.Log("[DuellTest] ok: Jedes Monster hat die Kugel seiner Eigenschaft und das Zeichen seines Typs");
            var miss = new HashSet<string>(); foreach (var f in Directory.GetFiles(UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(SelfTest).Assembly).resolvedPath + "/Runtime", "*.cs", SearchOption.AllDirectories)) foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "Txt\\.Of\\(\"([^\"]+)\"[,)]")) if (!Txt.Has(m.Groups[1].Value)) miss.Add(m.Groups[1].Value);
            foreach (Act a in Enum.GetValues(typeof(Act))) if (a != Act.Yes && a != Act.No && !Txt.Has("a." + a) && a.ToString() != "None" && a.ToString() != "Pick") miss.Add("a." + a); if (miss.Count > 0) throw new Exception("Selbsttest: Texte fehlen: " + string.Join(", ", miss)); Debug.Log("[DuellTest] ok: Alle Texte in Deutsch und Englisch vorhanden");
        }
    }
}
