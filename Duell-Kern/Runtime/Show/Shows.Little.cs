using System.Collections;
using Duell.Rules;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// A monster that looks for a card in the deck: a small likeness of it shows up at the duel disk of its player - out of the graveyard if the monster lies there,
    /// otherwise beside the deck -, pulls the lowest card out from under the stack and throws it into the hand. Who is a spellcaster lifts it out, a machine works in jerks.
    /// </summary>
    public static partial class Shows
    {
        const float Tiny = .062f;
        /// <summary>Gets the likeness ready; its model was loaded while the player was still choosing (Stage.Warm).</summary>
        static IEnumerator Little(Stage s)
        {
            int id = s.cast.def.id; s.group = s.Figure(id, Vector3.zero, 1, x => { s.little = x; x.Dissolve = 1; }); s.Sound("magic", s.L(s.view.PilePoint(s.cast.player, Zone.Deck))); yield return s.Wait(.15f);
        }
        public static bool Helps(Stage s, int player) => s != null && s.act.helper && player == s.cast.player && s.view.Disk(player) != null;

        /// <summary>Where it stands: along = from the graveyard (0) to the deck (1), up = above the disk, in metres.</summary>
        static void Stand(Stage s, ArmDevice disk, float along, float up, float turn, float tilt)
        {
            if (!s.group || !s.little) return; float since = Time.time; void Put() => Keep(s, disk, along, up, turn, tilt, since); s.keep = Put; Put();
        }
        /// <summary>The likeness belongs to the disk: it goes along with the arm all the time, also while it only waits. Then it breathes and looks around a little.</summary>
        static void Keep(Stage s, ArmDevice disk, float along, float up, float turn, float tilt, float since)
        {
            var g = s.group; if (!g || !s.little) return; if (!disk.root || !disk.root.gameObject.activeInHierarchy) { g.position = Vector3.down * 50; return; }      // no disk to be seen, nobody on it
            float idle = Mathf.Clamp01((Time.time - since - .06f) * 4), w = Time.time - since; if (up >= 0) { up += idle * .0022f * Mathf.Abs(Mathf.Sin(w * 5)); turn += idle * 16 * Mathf.Sin(w * 2.3f); }
            s.little.Floor(s.low && disk.Out.y > .6f ? disk.Point(Zone.Grave).y : -1000); Vector3 a = disk.Point(Zone.Grave), b = disk.Point(Zone.Deck), n = disk.Out, way = Vector3.ProjectOnPlane(b - a, n); if (way.sqrMagnitude < 1e-8f) return;
            g.position = Vector3.LerpUnclamped(a, b, along) + n * (.004f + up); g.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(turn, n) * way, n) * Quaternion.Euler(tilt, 0, 0);
        }
        /// <summary>The card is fetched; afterwards Stage.spot is where it flies on from.</summary>
        public static IEnumerator Pull(Stage s, int player, bool toGrave)
        {
            if (s.act.pull != null) { yield return DuelView.Safe(s.act.pull(s, player)); yield break; }
            yield return Until(() => s.little, 3); var disk = s.view.Disk(player); var m = s.little; if (!m || disk == null) { s.spot = s.L(s.view.PilePoint(player, Zone.Deck)); yield break; }
            string type = s.cast.def.type; bool magic = type.Contains("Spellcaster") || type.Contains("Psychic") || type.Contains("Fairy"), machine = type.Contains("Machine"), grave = !s.Card; var g = s.group; int mine = ++s.pulls; yield return Until(() => !s.leaving, 2); bool here = s.sized && m.Dissolve < .5f; if (!s.sized) { s.sized = true; g.localScale *= Tiny / Mathf.Max(.001f, m.Height * s.U); }      // the height is that in the group, and the group stands on a stage as large as the field
            const float beside = .44f; float home = grave ? 0 : beside; var col = CardFace.AttrColor(s.cast.def.attr) * 1.4f;
            // up out of the graveyard, or simply there
            if (here) { float at = s.power; yield return s.Over(.2f, t => Stand(s, disk, Mathf.Lerp(at, beside, t), Mathf.Sin(t * 3.14f) * .01f, 0, 0)); goto deck; }      // one card more: it is still standing there
            var from = s.L(disk.Point(grave ? Zone.Grave : Zone.Deck)); s.Sound(grave ? "place" : "activate", from); Fx.Burst(s.W(from), col, 14, .16f, .005f, .02f, .5f); s.low = grave;
            yield return s.Over(.62f, t => { if (!m) return; m.Dissolve = grave ? Mathf.Clamp01(1 - t * 5) : 1 - t; float up = grave ? -Tiny * 1.02f * (1 - Stage.Back(t)) : 0; Stand(s, disk, home, up, 90 * (1 - t), grave ? Mathf.Sin(t * 14) * 9 * (1 - t) : 0); }); s.low = false;
            // two hops over to the deck
            if (grave) yield return s.Over(.6f, t => Stand(s, disk, Mathf.Lerp(0, beside, Stage.Ease(t)), Mathf.Abs(Mathf.Sin(t * 6.28f)) * .012f, 0, Mathf.Sin(t * 12.6f) * 6));
            deck: s.Sound("tap", s.L(disk.Point(Zone.Deck)));
            // the lowest card comes out from under the stack, bit by bit
            var size = ArmDevice.CardSize * disk.Scale; var card = s.Mini(0, Vector3.zero, size.x / s.U); card.EdgeColor(col); float pulled = 0, lift = 0, spin = 0;
            void Card() { if (!card.root) return; Vector3 a = disk.Point(Zone.Grave), b = disk.Point(Zone.Deck), n = disk.Out, way = Vector3.ProjectOnPlane(a - b, n).normalized; card.root.position = b + way * (pulled * size.y * .95f) + n * (.0012f + lift); card.root.rotation = Quaternion.AngleAxis(spin, n) * disk.Rot(Zone.Deck); }
            if (magic) { s.Sound("magic", s.L(disk.Point(Zone.Deck))); yield return s.Over(.7f, t => { pulled = Stage.Ease(t); lift = .012f * t; card.Glow(col, .6f * Mathf.Sin(t * 3.14f)); Card(); Stand(s, disk, beside - .5f * Mathf.Clamp01(pulled), .012f * Mathf.Sin(t * 1.57f), 0, -8 * t); }); }
            else for (int i = 1; i <= 3; i++)
                {
                    float a = pulled, b = i / 3f; s.Sound(machine ? "tap" : "draw", s.L(disk.Point(Zone.Deck))); if (machine) Fx.Burst(disk.Point(Zone.Deck), Gold, 5, .12f, .004f, .01f, .3f);
                    yield return s.Over(i == 3 ? .24f : .27f, t => { float k = machine ? Mathf.Clamp01(t * 3) : Stage.Ease(t); pulled = Mathf.Lerp(a, b, k); Card(); Stand(s, disk, beside - .5f * pulled, 0, machine ? 0 : Mathf.Sin(t * 20) * 4, -(machine ? 10 : 22) * Mathf.Sin(t * 3.14f)); });
                }
            // over the head, a turn, and off it goes
            float stand = beside - .5f; s.Sound("wind", s.L(disk.Point(Zone.Deck))); yield return s.Over(.22f, t => { lift = Mathf.Lerp(magic ? .012f : 0, Tiny * 1.15f, Stage.Ease(t)); spin = 40 * t; Card(); Stand(s, disk, stand, 0, 0, -16 * t); });
            yield return s.Over(.12f, t => { lift = Tiny * (1.15f + .5f * t); spin = 40 + 120 * t; Card(); Stand(s, disk, stand, .014f * Mathf.Sin(t * 3.14f), 0, -16 + 44 * t); });
            s.spot = s.L(card.root.position); card.Dissolve = 1; s.power = stand; Fx.Burst(s.W(s.spot), col, 12, .2f, .005f, .02f, .4f); s.Go(Off(s, mine));
        }
        /// <summary>The card is thrown: it looks after it for a moment and goes by itself, not only when the whole chain is through. If there is one more card to fetch it stays.</summary>
        static IEnumerator Off(Stage s, int mine) { yield return s.Wait(.45f); if (s.pulls == mine && !s.closing) yield return DuelView.Safe(Leave(s)); }
        /// <summary>Its work is done: a hop, and back to where it came from, into the graveyard or into light.</summary>
        static IEnumerator Leave(Stage s)
        {
            var m = s.little; var disk = s.view.Disk(s.cast.player); if (s.leaving) { yield return Until(() => !s.leaving, 2); yield break; } if (!m || m.Dissolve > .5f) yield break; if (disk == null) { m.Dissolve = 1; yield break; } s.leaving = true; var col = CardFace.AttrColor(s.cast.def.attr) * 1.4f; bool grave = !s.Card; float at = s.power, to = grave ? 0 : at;
            yield return s.Over(.3f, t => Stand(s, disk, Mathf.Lerp(at, to, t), Mathf.Sin(t * 3.14f) * .016f, 180 * t, 0)); s.low = grave; if (m) { s.Sound("magic", s.L(m.transform.position)); Fx.Burst(grave ? disk.Point(Zone.Grave) : m.transform.position, col, 16, .14f, .005f, .02f, .6f); }
            yield return s.Over(.3f, t => { if (!m) return; Stand(s, disk, to, grave ? -Tiny * 1.05f * t * t : 0, 180, 0); m.Dissolve = grave ? Mathf.Clamp01(t * 4 - 3) : t; }); if (m) m.Dissolve = 1; s.low = s.leaving = false;
        }
    }
}
