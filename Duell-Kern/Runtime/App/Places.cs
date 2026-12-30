using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Before a duel both players look for the place where they want to stand. A circle of light goes along under the own feet, another one under the
    /// other player's; who confirms makes theirs golden. Between them the places for the cards are drawn as lines, so everybody sees how large the field becomes;
    /// it grows and shrinks with the distance. Who has confirmed does not see the lines any more. When both are golden the duel begins.
    /// </summary>
    public class Places
    {
        const float Leave = .7f; readonly Game game; Transform root; Sheet mine, theirs, myLight, theirLight; TextMeshPro word; Transform grid; readonly Material[] lines = new Material[2]; float shown, unit; bool wasMine, wasTheirs; float inMine, inTheirs; public Vector3 spot { get; private set; }
        public Places(Game g) { game = g; }
        Sheet Circle() => new Sheet(Sheet.Circle, Parts.Disc, root, Vector3.zero, Vector3.one * .45f, Color.white, Color.white, new Vector4(5, .5f, 0, 0), 1);
        /// <summary>The own light ends at the hip: with the eyes inside it would lie over the whole view, and that is what made the PICO stutter.</summary>
        Sheet Light(float high) => new Sheet(Sheet.Pillar, Parts.Tube, root, Vector3.zero, new Vector3(.45f, high, .45f), Color.white, Color.white, new Vector4(1.6f, 0, 0, 0), 0);
        static readonly Color Good = Stage.Hex("5fe3d6", 1.5f), Bad = Stage.Hex("ff6a4a", 1.5f), Sure = Stage.Hex("ffd257", 1.7f);
        /// <summary>The place that was just confirmed.</summary>
        public void Confirm(Vector3 head) => spot = new Vector3(head.x, 0, head.z);
        public void Tick(bool on, Vector3 head, Vector3 stand, Vector3 foe, bool foeSeen)
        {
            if (!on) { Off(); return; }
            if (!root)
            {
                root = new GameObject("Plaetze").transform; mine = Circle(); theirs = Circle(); myLight = Light(.9f); theirLight = Light(2.6f); wasMine = game.Ready; wasTheirs = game.PeerReady; inMine = inTheirs = 0;
                word = Look.Text(root, Vector3.zero, new Vector2(1.2f, .22f), .07f, "", Look.Paper); word.fontStyle = FontStyles.Bold; word.outlineWidth = .2f; word.outlineColor = Color.black; Grid();
            }
            var feet = new Vector3(stand.x, .012f, stand.z); var other = new Vector3(foe.x, .012f, foe.z);
            if (game.Shaken) spot = new Vector3(stand.x, 0, stand.z); if (game.Ready && Vector3.Distance(new Vector3(stand.x, 0, stand.z), spot) > Leave) { game.SetReady(false); game.notice = Txt.Of("place.left"); Sfx.Play("negate"); }
            var at = game.Ready ? spot + Vector3.up * .012f : feet; bool good = game.FarEnough; Set(mine, myLight, at, game.Ready ? Sure : good ? Good : Bad, game.Ready, ref wasMine, ref inMine); bool seen = foeSeen; theirs.t.gameObject.SetActive(seen); theirLight.t.gameObject.SetActive(seen); if (seen) Set(theirs, theirLight, other, game.PeerReady ? Sure : good ? Good : Bad, game.PeerReady, ref wasTheirs, ref inTheirs);
            Field(at, other, seen, good); word.gameObject.SetActive(seen && !good && !game.Ready); if (!word.gameObject.activeSelf) return;
            var mid = (at + other) / 2 + Vector3.up * (game.Table != null ? 1 : .45f); word.transform.position = mid; word.transform.rotation = Quaternion.LookRotation(mid - head); word.color = Look.Coral; string s = Txt.Of(game.Rival != null ? "place.bot" : "place.near"); if (word.text != s) word.text = s;
        }
        /// <summary>One frame for every place, laid out exactly as in the duel; for half the way between the players = 1.</summary>
        void Grid()
        {
            const float w = .45f, d = .44f; grid = new GameObject("Spielfeld").transform; grid.SetParent(root, false); shown = unit = 0;
            halves.Clear(); if (Library.Ride) { for (int p = 0; p < 2; p++) { lines[p] = Fx.Mat(5, Color.clear, .3f); lines[p].SetFloat("_Size", w / d); var h = new GameObject("Haelfte").transform; h.SetParent(grid, false); for (int i = 0; i < 10; i++) { var q = Fx.Quad("Feld", h, lines[p]).transform; q.localRotation = Quaternion.Euler(90, 0, 0); halves.Add(q); } } return; }
            for (int p = 0; p < 2; p++)
            {
                lines[p] = Fx.Mat(5, Color.clear, .3f); lines[p].SetFloat("_Size", w / d);
                void One(Loc loc, int seq, float wide = w) { var q = Fx.Quad("Feld", grid, lines[p]).transform; q.localPosition = FieldView.Spot(p, loc, seq, 1); q.localRotation = Quaternion.Euler(90, 0, 0); q.localScale = new Vector3(wide, d, 1); }
                for (int i = 0; i < 5; i++) { One(Loc.Mon, i); One(Loc.Sp, i); } One(Loc.Sp, 5, .33f);
            }
        }
        /// <summary>5D's: each has an own half before them, as if they sat on the motorbike already. In the duel the same picture is only turned a little around the middle.</summary>
        readonly System.Collections.Generic.List<Transform> halves = new System.Collections.Generic.List<Transform>();
        void Halves(Vector3 at, Vector3 other)
        {
            var d = other - at; d.y = 0; if (d.sqrMagnitude < .01f) return; float k = unit == 0 ? 1 : 1 - Mathf.Exp(-Clock.Delta * 10); unit = Mathf.Lerp(unit, Ride.Size(d.magnitude * FieldView.Share), k); var turn = Quaternion.LookRotation(d); var go = d.normalized * Mathf.Min(Ride.Reach(unit), d.magnitude / 2);
            for (int p = 0; p < 2; p++) { var h = halves[p * 10].parent; var to = p == 0 ? at + go : other - go; h.SetPositionAndRotation(k == 1 ? to : Vector3.Lerp(h.position, to, k), k == 1 ? turn : Quaternion.Slerp(h.rotation, turn, k)); for (int i = 0; i < 10; i++) { var q = halves[p * 10 + i]; q.localPosition = Ride.Spot(p, i < 5, i % 5, unit, go.magnitude); q.localScale = new Vector3(.45f, .44f, 1) * unit; } }
        }
        /// <summary>Follows both players live. Own half in front of the own feet.</summary>
        void Field(Vector3 at, Vector3 other, bool seen, bool good)
        {
            float dt = Clock.Delta; shown = Mathf.MoveTowards(shown, seen && !game.Ready ? 1 : 0, dt * 2.5f); grid.gameObject.SetActive(shown > 0); if (shown <= 0) { unit = 0; return; } if (!seen) return;
            if (halves.Count > 0) { Halves(at, other); Tint(good); return; } var (pose, half) = game.Lay(at, other); bool fresh = unit == 0; float k = fresh ? 1 : 1 - Mathf.Exp(-dt * 10); unit = Mathf.Lerp(unit, half, k); pose.position = new Vector3(pose.position.x, pose.position.y + .01f, pose.position.z);
            grid.SetPositionAndRotation(fresh ? pose.position : Vector3.Lerp(grid.position, pose.position, k), fresh ? pose.rotation : Quaternion.Slerp(grid.rotation, pose.rotation, k)); grid.localScale = Vector3.one * unit;
            Tint(good);
        }
        void Tint(bool good)
        {
            for (int p = 0; p < 2; p++) { var c = p == 1 && game.PeerReady ? Sure : good ? Good : Bad; c.a = shown * .8f; lines[p].SetColor("_BaseColor", c); }
        }
        static void Set(Sheet c, Sheet l, Vector3 at, Color col, bool sure, ref bool was, ref float k)
        {
            c.t.position = l.t.position = at; c.Color = col; l.Color = col; if (sure && !was) { Sfx.Play("summon", at); Fx.Ring(at, 1.8f, Sure, .8f); Fx.Burst(at + Vector3.up * .1f, Sure, 40, 1.1f, .035f, .3f, 1.4f); }
            was = sure; k = Mathf.MoveTowards(k, sure ? 1 : 0, Clock.Delta * 2.5f); l.Age = k; c.t.localScale = Vector3.one * (.45f + (sure ? 0 : Mathf.Sin(Clock.Now * 3) * .02f));
        }
        void Off() { if (!root) return; mine.Kill(); theirs.Kill(); foreach (var m in lines) Object.Destroy(m); myLight.Kill(); theirLight.Kill(); Object.Destroy(root.gameObject); root = null; }
    }
}
