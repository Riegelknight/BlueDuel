using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>What has happened to a card that is shown at the side.</summary>
    public enum Told { Effect, Shown, Grave, Banished, Hand, Deck, Down }

    /// <summary>
    /// The place for news, above the outer end of the own hand and never before the face. Nothing is asked and nothing has to be confirmed here, the duel runs on meanwhile.
    /// Cards that share the same fate lie together in one frame of light without a plate, in loose rows like in the deck builder, and the frame grows with them; its colour and one short line above it say what happened to them. Several frames stand beside each other, then above each other.
    /// Who wants to know more takes a card like every other one. Questions open as a window at the same place and always lie in front of it.
    /// </summary>
    public class SideCards
    {
        class Item { public int uid, id; public CardObj card; public Vector3 pos; public Quaternion rot = Quaternion.identity; public float born, end, wide, up; }
        class Group { public Told kind; public bool mine, placed; public readonly List<Item> items = new List<Item>(); public Transform root; public Transform frame; public Material light; public TextMeshPro word; public Vector3 pos; public float wide, high; }
        readonly List<Group> groups = new List<Group>(); IEnumerable<Item> All => groups.SelectMany(g => g.items); Item Find(int uid) => All.FirstOrDefault(x => x.uid == uid);
        const float Wide = .09f, Rand = .017f, Row = .345f, Top = .3f, Line = .0125f, Far = .5f, Bow = .56f, In = .3f, Out = .4f, Least = 2.2f, Most = 8; const int Clear_ = 6;
        /// <summary>The card pointed at, or -1; the card that is just being read and therefore not here.</summary>
        public int Aimed { get; private set; } = -1; public int Away = -1;
        public int IdOf(int uid) => Find(uid)?.id ?? 0; public Vector3 At(int uid) => Find(uid)?.pos ?? Vector3.zero;
        /// <summary>The line above the frame in which this card lies.</summary>
        public string Word(int uid) => groups.Find(g => g.items.Any(i => i.uid == uid))?.word.text ?? "";

        static Color Paint(Told k) => k switch { Told.Effect => Look.Amber, Told.Grave => Look.Hex("#A98BFF"), Told.Banished => Look.Hex("#FF6A4D"), Told.Hand => Look.Mint, Told.Deck => Look.Hex("#6AA8FF"), _ => Look.Paper };
        static string Name(Told k) => Txt.Of(k switch { Told.Effect => "told.effect", Told.Grave => "told.grave", Told.Banished => "told.banished", Told.Hand => "told.hand", Told.Deck => "told.deck", Told.Down => "told.down", _ => "told.shown" });

        /// <summary>mine: it is a card of the player themself. stay: how long it is there in seconds; 0 = until its effect is over (End).</summary>
        public void Show(int uid, int id, Vector3 from, Told kind, bool mine, float stay = 0)
        {
            if (id == 0) return; float now = Clock.Now; var old = groups.Find(x => x.items.Any(y => y.uid == uid)); var i = old?.items.Find(x => x.uid == uid);
            if (i != null && old.kind == Told.Effect && kind != Told.Effect && i.end == 0) return;      // its effect is still running: that is the more important news
            if (i != null) { old.items.Remove(i); if (i.id != id) i.card.Set(i.id = id); i.born = Mathf.Min(i.born, now - In); } else i = new Item { uid = uid, id = id, card = new CardObj(null, Wide, id, true) { Dissolve = 1 }, pos = from, born = now };
            i.card.EdgeColor(Paint(kind) * 1.4f); i.end = stay > 0 ? now + Mathf.Max(stay, Least) : 0;
            var g = groups.Find(x => x.kind == kind && x.mine == mine && (x == old || x.items.Any(y => y.end == 0 || y.end > now))); if (g == null) groups.Add(g = Frame(kind, mine));
            g.items.Add(i); if (stay > 0) { float till = Mathf.Max(i.end, now + 3 + .12f * g.items.Count); foreach (var o in g.items) if (o.end > now) o.end = Mathf.Max(o.end, till); }      // what happens together stays together, many cards a little longer
        }
        static Group Frame(Told kind, bool mine)
        {
            var g = new Group { kind = kind, mine = mine, root = new GameObject("Infobereich").transform, light = Fx.Mat(5, Color.clear) }; g.frame = Fx.Quad("Rand", g.root, g.light).transform; g.frame.localPosition = new Vector3(0, 0, .004f);
            g.word = Look.Text(g.root, Vector3.zero, new Vector2(.26f, .02f), Line, mine ? Txt.Of("told.mine", Name(kind)) : Name(kind), Color.clear); g.word.fontStyle = FontStyles.Bold; g.word.outlineWidth = .2f; g.word.outlineColor = Color.black; return g;
        }
        static void Gone(Group g) { foreach (var i in g.items) i.card.Dispose(); g.items.Clear(); Object.Destroy(g.light); if (g.root) { g.root.gameObject.SetActive(false); Object.Destroy(g.root.gameObject); } }
        /// <summary>The effect of this card is over: it goes, but not before one could look at it.</summary>
        public void End(int uid) => End(Find(uid)); static void End(Item i) { if (i != null && i.end == 0) i.end = Mathf.Max(Clock.Now + .8f, i.born + Least); }
        public void EndAll() { foreach (var i in All) End(i); }
        public void Clear() { foreach (var g in groups) Gone(g); groups.Clear(); Aimed = Away = -1; }

        /// <summary>window: how far from the eye a window with a question stands, everything here stays behind it. busy: somebody still decides something, nothing disappears meanwhile. can: a card may be pointed at now.</summary>
        public void Tick(HandView hand, Vector3 eye, int side, float? window, bool busy, bool can, Vector3? finger, Ray? beam)
        {
            float now = Clock.Now, dt = Clock.Delta, used = 0; int row = 0, was = Aimed; Aimed = -1;
            for (int n = groups.Count - 1; n >= 0; n--)
            {
                var g = groups[n]; for (int k = g.items.Count - 1; k >= 0; k--) { var i = g.items[k]; if (i.end == 0 && !busy && now - i.born > Most) i.end = now; if (i.uid == Away && i.end > 0) i.end = Mathf.Max(i.end, now + .6f); if (i.end > 0 && now - i.end >= Out) { i.card.Dispose(); g.items.RemoveAt(k); } }
                if (g.items.Count == 0) { Gone(g); groups.RemoveAt(n); }
            }
            float low = -.19f, tall = 0; foreach (var g in groups)
            {
                int n = g.items.Count; var (cols, wide) = Fit(n); int rows = (n + cols - 1) / cols; float gx = wide * .907f, gy = wide * .97f, w = (cols - 1) * gx + wide + Rand * 2, h = (rows - 1) * gy + wide * CardObj.Ratio + Rand * 2, room = Mathf.Max(w, .125f);
                if (used > 0 && used + room > Row) { row++; used = 0; low += tall + .04f; tall = 0; } tall = Mathf.Max(tall, h); if (row > 0 && low + h > (Cockpit.On ? .02f : Top)) foreach (var i in groups[0].items) if (i.end == 0 || i.end > now) i.end = now;      // no more room: the oldest news makes way
                var to = hand.Outside(side, 7 - (used + room / 2) / Far * Mathf.Rad2Deg, low + h / 2, Far); used += room + .012f; if (window is float front) { var d = to - eye; to = eye + d.normalized * Mathf.Max(d.magnitude, front + .07f); }
                float glide = 1 - Mathf.Exp(-dt * 9), seen = 0; g.pos = g.placed ? Vector3.Lerp(g.pos, to, glide) : to; g.wide = g.placed ? Mathf.Lerp(g.wide, w, glide) : w; g.high = g.placed ? Mathf.Lerp(g.high, h, glide) : h; g.placed = true; var rot = Quaternion.LookRotation(g.pos - eye); g.root.SetPositionAndRotation(g.pos, rot);
                for (int k = 0; k < n; k++)
                {
                    // the same loose rows as in the deck builder: bent around the player, the lower row covers the text of the one above, every card moves a little
                    var i = g.items[k]; int line = k / cols, inLine = Mathf.Min(cols, n - line * cols); float x = (k % cols - (inLine - 1) / 2f) * gx, y = (h / 2 - Rand - wide * CardObj.Ratio / 2) - line * gy, a = x / Bow; i.up = Mathf.MoveTowards(i.up, i.uid == was ? 1 : 0, dt * 8); float u = Fx.Ease(i.up), r = Bow - line * (cols * .0005f + .001f) - k % cols * .0005f;
                    var seat = g.pos + rot * new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r - Bow); i.wide = i.wide <= 0 ? wide : Mathf.Lerp(i.wide, wide, glide); i.pos = Vector3.Lerp(i.pos, seat, glide); i.rot = rot * Quaternion.Euler(0, a * Mathf.Rad2Deg, 0); if (n > Clear_) i.card.Sharp(false);
                    i.card.root.SetPositionAndRotation(i.pos + i.rot * new Vector3(0, u * .012f + Mathf.Sin(now * .9f + k * 2.3f) * .0009f, -u * .03f), i.rot * Quaternion.Euler(0, 0, ((n > 1 ? Odd(i.uid) * 2 : 0) + Mathf.Sin(now * 1.1f + k * 1.7f) * .8f) * (1 - u))); i.card.root.localScale = Vector3.one * i.wide * (1 + .2f * u);
                    float gone = i.end > 0 ? Mathf.Clamp01((now - i.end) / Out) : 0, come = Mathf.Clamp01((now - i.born) / In); i.card.Dissolve = i.uid == Away ? 1 : Mathf.Max(1 - come, gone); seen = Mathf.Max(seen, Mathf.Min(come, 1 - gone));
                }
                var c = Paint(g.kind); c.a = seen; g.word.color = c; g.word.transform.localPosition = new Vector3(0, g.high / 2 + Line * .75f, 0); g.frame.localScale = new Vector3(g.wide, g.high, 1); g.light.SetFloat("_Size", g.wide / g.high); g.light.SetColor("_BaseColor", c);
            }
            if (can) foreach (var g in groups) for (int k = g.items.Count - 1; k >= 0 && Aimed < 0; k--) { var i = g.items[k]; if (i.uid != Away && (i.end == 0 || now < i.end) && Over(i, finger, beam)) Aimed = i.uid; }
            foreach (var i in All) if (i.card.Dissolve <= 0) i.card.Rim(i.uid == Aimed ? Look.Paper : (Color?)null);
        }
        /// <summary>How many cards stand beside each other and how large they are. All of them can always be seen at once, however many: the frame grows first, then the cards get smaller.</summary>
        static (int cols, float wide) Fit(int n) => n <= 3 ? (Mathf.Max(1, n), .09f) : n <= 6 ? (3, .085f) : n <= 12 ? (4, .068f) : n <= 20 ? (5, .058f) : n <= 30 ? (6, .05f) : (8, .039f);
        /// <summary>The same small disorder for the same card every time.</summary>
        static float Odd(int i) { float s = Mathf.Sin(i * 12.9898f + 78.233f) * 43758.547f; return (s - Mathf.Floor(s)) * 2 - 1; }
        static bool Over(Item i, Vector3? finger, Ray? beam)
        {
            var at = i.pos; var q = Quaternion.Inverse(i.rot); bool Hit(Vector3 p) => Mathf.Abs(p.x) < i.wide * .5f && Mathf.Abs(p.y) < i.wide * CardObj.Ratio * .5f;
            if (beam is Ray r) { var o = q * (r.origin - at); var d = q * r.direction; if (d.z < .2f) return false; float t = -o.z / d.z; return t > 0 && t < 1.2f && Hit(o + d * t); }
            if (!finger.HasValue) return false; var f = q * (finger.Value - at); return Mathf.Abs(f.z) < .06f && Hit(f);
        }
    }
}
