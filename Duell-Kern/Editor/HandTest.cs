using System.Collections;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>"-nur hand": the two points on the bare hand.</summary>
    public static partial class PlayTest
    {
        static IEnumerator Hands_()
        {
            var signs = (HandSigns)Get(game, "signs"); var c = game.rig.Cam.transform; Rig.FakeBare = true; right = c.position + c.forward * .36f; IEnumerator i = Wait(.8f); while (i.MoveNext()) yield return null;
            float calm = signs.No; Must(signs.Shown && calm < .1f, "Bloße Hand: ein Punkt am Mittelfinger, ruhig"); Rig.FakeGap = .03f; i = Wait(.8f); while (i.MoveNext()) yield return null; Must(signs.No > calm + .4f, "Kommt der Daumen näher, wacht der rote Punkt auf");
            Rig.FakeBare = false; i = Frames(3); while (i.MoveNext()) yield return null; Must(!signs.Shown, "Mit Controllern ist nichts davon zu sehen"); Rig.FakeGap = .1f;
        }
    }
}
