using System.Collections;
using System.Linq;
using Duell.Rules;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>"-nur platz": both sides full, monsters and the cards behind them, seen from above and from the eyes of the player, as large as in a room (players 4.9 m and 3 m apart). For judging gaps, heights and the numbers.</summary>
    public static partial class PlayTest
    {
        static IEnumerator Room_(Transform cam)
        {
            game.arm.root.gameObject.SetActive(false); left = new Pose(new Vector3(0, -5, 0), Quaternion.identity); int[] mons = Which().ToArray(), back = { 44095762, 5318639, 0, 0, 0 };
            foreach (float way in new[] { 4.9f, 3f })
            {
                float u = way * FieldView.Share; string n = way.ToString("0.0").Replace(',', '.') + "m"; var f = new FieldView(game, 0, u); f.root.position = Vector3.zero; Vector3 eye = Vector3.up * 5, to = Vector3.zero; bool above = true;
                Rig.Fake = r => { cam.position = eye; cam.rotation = Quaternion.LookRotation(to - eye, above ? Vector3.forward : Vector3.up); r.Pretend(left, right, pinch); };
                void Look_(string what) { above = what == "oben"; eye = above ? Vector3.up * 2.35f * u : new Vector3(what == "seite" ? .5f : 0, 1.65f, -way / 2); to = above ? Vector3.zero : new Vector3(0, .15f, 0); }
                Look_("augen"); var b = new Board(); for (int p = 0; p < 2; p++) for (int s = 0; s < 5; s++)
                    {
                        int id = mons[(p * 5 + s) % mons.Length], uid = 1 + p * 10 + s; var d = Library.Get(id); b.cards[uid] = new Rec { uid = uid, id = id, loc = Loc.Mon, seq = (byte)s, ctrl = (byte)p, owner = (byte)p, faceUp = true, atk = Mathf.Max(0, d.atk), def = Mathf.Max(0, d.def), level = (byte)d.level };
                        b.cards[uid + 5] = new Rec { uid = uid + 5, id = back[s], loc = Loc.Sp, seq = (byte)s, ctrl = (byte)p, owner = (byte)p, faceUp = back[s] != 0 };
                    }
                f.Sync(b); var i = Wait(4.5f); while (i.MoveNext()) yield return null; double end = Clock + 12; while (f.cards.Values.Any(c => !c.Settled) && Clock < end) yield return null; i = Wait(1.2f); while (i.MoveNext()) yield return null;
                foreach (var w in new[] { "augen", "seite", "oben" }) { Look_(w); i = Wait(1); while (i.MoveNext()) yield return null; Shot("platz_" + n + "_" + w); }
                Look_("oben"); var a = f.cards[1]; var z = f.cards.Values.Where(c => c.rec.ctrl == 1 && c.IsMonster).OrderByDescending(c => Vector3.Distance(c.transform.position, a.transform.position)).First(); bool hit = false, done = false; IEnumerator Fight() { yield return a.Strike(z.Aim, () => { hit = true; z.monster?.Hurt(); }); done = true; }
                game.StartCoroutine(Fight()); while (!hit) yield return null; i = Frames(2); while (i.MoveNext()) yield return null; Shot("platz_" + n + "_angriff"); while (!done) yield return null; f.Dispose(); i = Frames(5); while (i.MoveNext()) yield return null;
            }
            Must(true, "Bilder vom vollen Feld");
        }
    }
}
