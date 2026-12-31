using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>"-nur boden": a pretended room the headset can measure: the floor lies elsewhere than the system says, then the player sits down at a table. bilder/boden-*.png</summary>
    public static partial class PlayTest
    {
        static IEnumerator Ground_()
        {
            float real = -.2f, high = .74f; bool table = true, bed = false, duvet = false; var mid = new Vector2(.1f, .75f); var turn = Quaternion.Euler(0, 8, 0); var half = new Vector2(.7f, .42f); float N() => ((float)rnd.NextDouble() - .5f) * .024f; Must(!Headset.Now.Senses, "Ohne Messung bleibt der Boden, wie das System ihn nennt");
            // everything in the numbers of the system: the game has moved them by Rig.Floor
            Vector3? Hit(Ray r)
            {
                var o = r.origin + Vector3.up * Rig.Floor; var d = r.direction; if (rnd.NextDouble() < .06) return r.origin + d * (float)(.4 + rnd.NextDouble() * 3); Vector3? best = null; float near = 99;
                void Top(float y, System.Func<Vector3, bool> on) { if (d.y > -.01f) return; float t = (y - o.y) / d.y; if (t <= 0 || t > near) return; var p = o + d * t; if (!on(p)) return; near = t; best = p; }
                Top(real, _ => true); if (table) Top(real + high, p => { var l = Quaternion.Inverse(turn) * new Vector3(p.x - mid.x, 0, p.z - mid.y); return Mathf.Abs(l.x) < half.x && Mathf.Abs(l.z) < half.y; }); if (duvet) Top(real + .58f + Mathf.Sin(d.x * 9 + d.z * 4) * .02f, p => p.z > -.6f && p.z < 1.5f && Mathf.Abs(p.x) < .8f); if (bed) Top(real + .5f, p => p.z > 1 && p.z < 3 && Mathf.Abs(p.x) < 1);
                { float t = (3.4f - o.z) / d.z; if (d.z > .01f && t < near) { near = t; best = o + d * t; } } if (best == null) return null; return best.Value - Vector3.up * Rig.Floor + new Vector3(0, N(), 0);
            }
            IEnumerator i; Headset.FakeRay = Hit; look = 22; game.OpenRival(); i = Wait(3); while (i.MoveNext()) yield return null;
            Must(game.ground.Sure && Mathf.Abs(Rig.Floor - real) < .015f, $"Boden gemessen: {Rig.Floor * 100:0.0} cm statt {real * 100:0} cm"); Must(game.Table == null && Mathf.Abs(game.Distance - 4.8f) < .05f, "Wer steht, spielt auf dem Boden, auch wenn ein Tisch da ist");
            real = .07f; game.rig.Unlevel(); game.ground.Forget(); bed = true; table = false; i = Wait(4); while (i.MoveNext()) yield return null; Must(game.ground.Sure && Mathf.Abs(Rig.Floor - real) < .015f, $"Vor einem Bett zählt der Boden daneben: {Rig.Floor * 100:0.0} cm statt {real * 100:0} cm"); bed = false; table = true;
            {   // lined up here, then up on a dyke or down into a ditch: the floor of both stays
                float was = real, flat = Rig.Floor; var gr = new Ground(game.rig) { Around = new Vector3(0, 0, 9) }; bool sat = table; table = false; game.enabled = false; real = was - .24f;      // the game itself measures nothing meanwhile
                for (float e = 0; e < 4; e += Time.deltaTime) { gr.Tick(true); yield return null; } Must(!gr.Sure && Mathf.Abs(Rig.Floor - flat) < .001f, "Nach dem Ausrichten weggegangen: tieferer Boden zählt nicht");
                gr.Around = Vector3.zero; for (float e = 0; e < 4; e += Time.deltaTime) { gr.Tick(true); yield return null; } Must(gr.Sure && Mathf.Abs(Rig.Floor - real) < .015f, "Am Treffpunkt selbst wird weiter gemessen"); real = was; table = sat; game.enabled = true; game.rig.Unlevel(); game.ground.Forget(); i = Wait(4); while (i.MoveNext()) yield return null;
            }
            // sits in bed with the duvet in front: no table, the opponent stays where he is and is no giant suddenly
            table = false; game.ground.Forget(); i = Wait(4); while (i.MoveNext()) yield return null; stand = new Vector3(0, -.55f, 0); look = 30; duvet = true; Must(game.ground.Sure, "Vor dem Hinlegen ist der Boden gemessen"); i = Wait(9); while (i.MoveNext()) yield return null; Must(game.Table == null && Mathf.Abs(game.Distance - 4.8f) < .3f, $"Im Bett: die Decke ist kein Tisch, KI {game.Distance:0.0} m weit"); Must(Mathf.Abs(Rig.Floor - real) < .02f, $"Im Bett: der Boden bleibt, {Rig.Floor * 100:0.0} cm statt {real * 100:0} cm"); duvet = false; table = true; game.ground.Forget();
            // sits down
            stand = new Vector3(0, -.38f, 0); look = 30; i = Wait(9); while (i.MoveNext()) yield return null; var t0 = game.Table; Must(t0 != null, "Im Sitzen: der Tisch ist da"); if (t0 == null) { Headset.FakeRay = null; yield break; }
            Must(Mathf.Abs(t0.mid.y - high) < .015f && new Vector2(t0.mid.x - mid.x, t0.mid.z - mid.y).magnitude < .08f && Mathf.Abs(Mathf.Max(t0.wide, t0.deep) - 1.4f) < .15f && Mathf.Abs(Mathf.Min(t0.wide, t0.deep) - .84f) < .12f, $"Tisch: {t0.wide:0.00} x {t0.deep:0.00} m, {t0.mid.y:0.00} m hoch, Mitte {t0.mid.x:0.00} / {t0.mid.z:0.00}");
            Must(Ground.Off(t0, game.Rival.Feet) > .3f && game.Distance > 2.6f && game.Distance < 3.2f && game.FarEnough, $"Die KI steht hinter dem Tisch ({game.Rival.Feet.z:0.00} m)"); Shot("boden-tisch");
            look = 5; i = Wait(3); while (i.MoveNext()) yield return null; Must(game.Table != null, "Kurz hochgeschaut: der Tisch bleibt"); look = 30; float floor = Rig.Floor; game.StartPractice(); i = Wait(.5f); while (i.MoveNext()) yield return null; var v = game.view; Must(v, "Duell am Tisch"); if (!v) { Headset.FakeRay = null; yield break; }
            var field = (FieldView)Get(v, "field"); bool inside = true; foreach (int p in new[] { 0, 1 }) foreach (var (loc, seq) in new[] { (Loc.Mon, 0), (Loc.Mon, 4), (Loc.Sp, 0), (Loc.Sp, 4), (Loc.Sp, 5) }) if (Ground.Off(t0, field.root.TransformPoint(field.Spot(p, loc, seq))) > .001f) inside = false;
            Must(field.Raised && Mathf.Abs(field.root.position.y - high) < .015f && inside, $"Das ganze Feld liegt auf der Tischplatte, Größe {field.unit:0.00}"); Must(field.Under(0).y == 0 && field.PlayerPoint(0).y > high, "Die Füße bleiben am Boden, getroffen wird man über der Tischkante");
            var board = (Board)Get(v, "board"); var ids = new[] { 89631139, 46986414, 74677422, 70902743, 44508094, 423705 }.Where(x => Library.ModelIds.Contains(x)).ToList(); for (int k = 0; k < ids.Count; k++) { var d = Library.Get(ids[k]); if (d == null) continue; board.cards[70000 + k] = new Rec { uid = 70000 + k, id = ids[k], loc = Loc.Mon, seq = (byte)(1 + k % 3), ctrl = (byte)(k / 3), owner = (byte)(k / 3), faceUp = true, atk = d.atk, def = d.def, level = (byte)d.level, equip = -1 }; }
            field.Sync(board); real += .1f; i = Wait(3); while (i.MoveNext()) yield return null; Shot("boden-duell"); Must(Rig.Floor == floor, "Im Duell bewegt sich der Boden nicht"); real -= .1f; for (int k = 0; k < ids.Count; k++) board.cards.Remove(70000 + k); field.Sync(board);
            game.GiveUp(); double till = Clock + 40; while (!v.Ended && Clock < till) yield return null; Must(v.Ended, "Niederlage am Tisch läuft durch"); look = 50; i = Wait(2); while (i.MoveNext()) yield return null; Shot("boden-ende"); game.Disconnect(); i = Wait(.5f); while (i.MoveNext()) yield return null;
            // stands up again: back on the floor
            stand = Vector3.zero; look = 22; game.OpenRival(); i = Wait(7); while (i.MoveNext()) yield return null; Must(game.Table == null && Mathf.Abs(game.Distance - 4.8f) < .05f, $"Aufgestanden: wieder auf dem Boden, KI {game.Distance:0.0} m weit"); game.Disconnect(); Headset.FakeRay = null; game.rig.Unlevel(); game.ground.Forget(); look = 14;
        }
    }
}
