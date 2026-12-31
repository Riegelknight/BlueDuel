using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// 5D's: both ride, so nothing may stand before the face. What one presses, leafs through or reads (questions, piles, log, menu) lies low, where the hand cards and the disk are, and comes along with the body at once.
    /// It does not follow a glance to the side, only a real turn. What one only looks at stands at the edge of the view (Hud). The other modes never use this.
    /// </summary>
    public static class Cockpit
    {
        /// <summary>A duel in 5D's is running.</summary>
        public static bool On; /// <summary>Something here is just being swiped or held: it does not turn meanwhile.</summary>
        public static bool Still;
        /// <summary>Everything ends at least so many degrees below the horizon.</summary>
        const float Top = 20, Glance = 28;
        static float yaw; static bool set, turning; static Vector3 eye;
        public static void Tick(Transform head, bool on)
        {
            if (On = on) { } else { set = Still = false; return; } eye = head.position; var f = Vector3.ProjectOnPlane(head.forward, Vector3.up); if (set && (f.magnitude < .3f || Still)) { turning = false; return; }      // looking straight down says nothing about where one is going
            float want = f.sqrMagnitude < .001f ? 0 : Quaternion.LookRotation(f).eulerAngles.y; if (!set) { yaw = want; set = true; return; } float off = Mathf.Abs(Mathf.DeltaAngle(yaw, want)); if (off > Glance) turning = true; else if (off < 2) turning = false;
            if (turning) yaw = Mathf.LerpAngle(yaw, want, 1 - Mathf.Exp(-Clock.Delta * 4));
        }
        /// <summary>Looking from the eye down by so many degrees and to the side of the playing hand, away from the disk.</summary>
        public static Pose Seat(float down, float aside = 5) => new Pose(eye, Quaternion.Euler(down, yaw + (Settings.Now.leftHanded ? -aside : aside), 0));
        /// <summary>The place of a plate: its upper edge stays below the line, however high it is, and it leaves the hand cards free.</summary>
        public static Pose Seat(Vector2 size, float far = .5f)
        {
            var s = Seat(Mathf.Min(52, Top + Mathf.Atan(size.y / 2 / far) * Mathf.Rad2Deg), Mathf.Clamp(32 - Mathf.Atan(size.x / 2 / far) * Mathf.Rad2Deg, 2, 16)); return new Pose(s.position + s.rotation * Vector3.forward * far, s.rotation);
        }
    }

    /// <summary>5D's: what the opponent has, at the upper corners of the view while one looks through their cards. On the left their hand, known cards open; on the right deck and extra deck with the number of cards on them. It goes along with the head, the middle stays free.</summary>
    public class Hud
    {
        const float Far = 1.2f, Side = 23, Up = 15, Card = .062f, Pack = .08f; Transform root, left, right; TextMeshPro name, held; readonly TextMeshPro[] number = new TextMeshPro[2]; readonly CardObj[] packs = new CardObj[2]; readonly List<CardObj> cards = new List<CardObj>(); float shown;
        void Make()
        {
            root = new GameObject("Blickrand").transform; Transform Corner(string n, float a) { var t = new GameObject(n).transform; t.SetParent(root, false); var q = Quaternion.Euler(-Up, a, 0); t.localPosition = q * Vector3.forward * Far; t.localRotation = q; return t; } left = Corner("Links", -Side); right = Corner("Rechts", Side);
            TextMeshPro Word(Transform t, Vector3 p, float high, Color c) { var w = Look.Text(t, p, new Vector2(.4f, high * 1.6f), high, "", c); w.fontStyle = FontStyles.Bold; w.outlineWidth = .22f; w.outlineColor = Color.black; return w; }
            name = Word(left, new Vector3(0, .078f, 0), .026f, Look.Gold); held = Word(left, new Vector3(0, -.072f, 0), .024f, Look.Paper);
            for (int i = 0; i < 2; i++) { float x = (i - .5f) * .13f; packs[i] = new CardObj(right, Pack, 0); packs[i].root.localPosition = new Vector3(x, 0, .003f); number[i] = Word(right, new Vector3(x, 0, -.006f), .052f, Look.Paper); Word(right, new Vector3(x, -.078f, 0), .022f, Look.Paper).text = Txt.Of(i == 0 ? "deck" : "extra"); }
        }
        /// <param name="hand">known cards first</param>
        public void Tick(bool on, Transform head, string foe, List<Rec> hand, int deck, int extra)
        {
            shown = Mathf.MoveTowards(shown, on ? 1 : 0, Clock.Delta * 5); if (shown <= 0) { Dispose(); return; } bool fresh = !root; if (fresh) Make();
            root.SetPositionAndRotation(head.position, fresh ? head.rotation : Quaternion.Slerp(root.rotation, head.rotation, 1 - Mathf.Exp(-Clock.Delta * 14))); left.localScale = right.localScale = Vector3.one * Fx.Ease(shown); if (!on) return;
            void Say(TextMeshPro t, string s) { if (t.text != s) t.text = s; } Say(name, foe); Say(held, Txt.Of("hand") + "  " + hand.Count); for (int i = 0; i < 2; i++) { int n = i == 0 ? deck : extra; Say(number[i], n.ToString()); if (packs[i].root.gameObject.activeSelf != n > 0) packs[i].root.gameObject.SetActive(n > 0); }
            while (cards.Count > hand.Count) { cards[cards.Count - 1].Dispose(); cards.RemoveAt(cards.Count - 1); } while (cards.Count < hand.Count) cards.Add(new CardObj(left, Card, hand[cards.Count].id));
            float gap = Mathf.Min(Card * 1.06f, .27f / Mathf.Max(1, cards.Count - 1)); for (int i = 0; i < cards.Count; i++) { cards[i].Set(hand[i].id); cards[i].root.localPosition = new Vector3((i - (cards.Count - 1) / 2f) * gap, 0, i * .0012f); }
        }
        public void Dispose() { if (!root) return; foreach (var c in cards) c.Dispose(); cards.Clear(); foreach (var p in packs) p.Dispose(); root.gameObject.SetActive(false); Object.Destroy(root.gameObject); root = null; shown = 0; }
    }
}
