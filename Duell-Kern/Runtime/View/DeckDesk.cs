using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Building decks without any window. On the left all cards float in rows around the player, on the right the deck, card by card. They overlap closely like cards on a table: the lower row covers the text of the
    /// one above, the pictures stay free; every card moves a little. A card is taken, comes up as large as in the duel and follows every turn of the hand. Tipped forward, its monster stands on the picture and can be
    /// looked at from all sides. Let go over the deck it goes in, right there: the others make room, so the player lays the deck out as they like. One key sorts it. The filters are single keys at the side that open a list.
    /// </summary>
    public class DeckDesk
    {
        // ------------------------------------------------------------------ rows of real cards, bent around the player
        class Entry { public CardDef def; public string label = ""; public Color color; }
        class Cell { public CardObj card; public TextMeshPro label; public float up; public Vector3 off; }
        class Grid
        {
            public readonly Transform root; readonly int cols, rows; readonly float gx, gy, y0, tilt; public readonly float w; public const float R = .56f;
            public List<Entry> list = new List<Entry>(); public float scroll, want; public int hover = -1, hide = -1; float dealt; public float pale; float paleNow; /// <summary>A card is being carried within the cards from..to (without to): it was taken from place out1 (-1 = it comes from elsewhere) and would go to place gap (-1 = nowhere here). after: how far everything behind has to move on.</summary>
            public int from = 0, to = 0, out1 = -1, gap = -1, after = 0; public void Still() { from = to = after = 0; out1 = gap = -1; }
            int Moved(int i) { if (i < from) return i; if (i >= to) return i + after; int j = i; if (out1 >= 0 && i > out1) j--; if (gap >= 0 && j >= gap && i != out1) j++; return j; }
            readonly Dictionary<int, Cell> cells = new Dictionary<int, Cell>(); readonly Stack<Cell> spare = new Stack<Cell>(); static readonly List<int> old = new List<int>(); readonly Transform bar, knob;
            public Grid(Transform parent, int cols, int rows, float w, float gx, float gy, float y0, float tilt)
            {
                root = new GameObject("Karten").transform; root.SetParent(parent, false); this.cols = cols; this.rows = rows; this.w = w; this.gx = gx; this.gy = gy; this.y0 = y0; this.tilt = tilt;
                bar = Look.Prim(PrimitiveType.Cube, root, Vector3.zero, new Vector3(.0012f, Tall * .8f, .0012f), Look.Slate).transform; knob = Look.Prim(PrimitiveType.Cube, root, Vector3.zero, new Vector3(.003f, .03f, .003f), Look.Mint).transform; Bend(bar, Wide / 2 + .014f, y0, 0);
            }
            public float Wide => (cols - 1) * gx + w; public float Tall => (rows - 1) * gy + w * CardObj.Ratio; public float Top => y0 + Tall / 2; public float Bottom => y0 - Tall / 2;
            public int Rows => (list.Count + cols - 1) / cols; public float Last => Mathf.Max(0, Rows - rows); public int Page => rows - 1; public int Cols => cols;
            /// <summary>x along the bow, y up; toward: how far in front of the bow, towards the player.</summary>
            public static Vector3 Bent(float x, float y, float toward) { float a = x / R, r = R - toward; return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r - R); }
            public static void Bend(Transform t, float x, float y, float toward) { t.localPosition = Bent(x, y, toward); t.localRotation = Quaternion.Euler(0, x / R * Mathf.Rad2Deg, 0); }
            /// <summary>The same small disorder for the same place every time.</summary>
            static float Odd(int i, int k) { float s = Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.547f; return (s - Mathf.Floor(s)) * 2 - 1; }
            (float x, float y, float toward) Seat(int i) { int c = i % cols; float r = i / cols - scroll; return ((c - (cols - 1) / 2f) * gx + Odd(i, 1) * tilt * .0005f, Top - w * CardObj.Ratio / 2 - r * gy + Odd(i, 2) * tilt * .0006f, r * (cols * .0005f + .001f) + c * .0005f); }
            public Vector3 World(int i) { if (list.Count == 0) return root.TransformPoint(Bent(0, y0, 0)); var s = Seat(Mathf.Clamp(i, 0, list.Count - 1)); return root.TransformPoint(Bent(s.x, s.y + (i / cols - scroll < rows - 1.01f ? gy * .12f : 0), s.toward)); }
            /// <summary>Where a ray meets the bow, from inside.</summary>
            public Vector2 Hit(Ray r) { var o = root.InverseTransformPoint(r.origin); var d = root.InverseTransformDirection(r.direction); float z = o.z + R, a = d.x * d.x + d.z * d.z, b = o.x * d.x + z * d.z, c = o.x * o.x + z * z - R * R, q = b * b - a * c; if (a < 1e-5f || q < 0) return Vector2.one * 9; float t = (-b + Mathf.Sqrt(q)) / a; return t <= 0 ? Vector2.one * 9 : new Vector2(Mathf.Atan2(o.x + d.x * t, z + d.z * t) * R, o.y + d.y * t); }
            public Vector2 Near(Vector3 world, out float off) { var p = root.InverseTransformPoint(world); float z = p.z + R; off = Mathf.Sqrt(p.x * p.x + z * z) - R; return new Vector2(Mathf.Atan2(p.x, z) * R, p.y); }
            public bool Inside(Vector2 p, float more = 0, float up = 0, float down = 0) => Mathf.Abs(p.x) < Wide / 2 + more && p.y < Top + more + up && p.y > Bottom - more - down;
            /// <summary>The card one sees at this place: a card reaches down to where the next row begins, the lowest one to its end.</summary>
            public int At(Vector2 p)
            {
                if (!Inside(p)) return -1; int c = Mathf.Clamp(Mathf.FloorToInt((p.x + cols * gx / 2) / gx), 0, cols - 1), r = Mathf.Min(Mathf.FloorToInt((Top - p.y) / gy + scroll), Mathf.RoundToInt(scroll) + rows - 1);
                for (; r >= 0; r--) { if (p.y < Top - (r - scroll) * gy - w * CardObj.Ratio) return -1; int i = r * cols + c; if (i < list.Count && list[i].def != null) return i; } return -1;
            }
            /// <summary>The place a ray means, also an empty one.</summary>
            public int Place(Vector2 p) { int i = At(p); if (i >= 0) return i; int c = Mathf.Clamp(Mathf.FloorToInt((p.x + cols * gx / 2) / gx), 0, cols - 1), r = Mathf.FloorToInt((Top - p.y) / gy + scroll); return r < 0 ? c : r * cols + (p.x > cols * gx / 2 ? cols : c); }
            public void Push(float by) { want = Mathf.Clamp(Mathf.Round(want + by), 0, Last); } public void Show(int i) { int r = i / cols; if (r < want) want = r; else if (r > want + rows - 1) want = r - rows + 1; }
            public void Tick(bool free)
            {
                float dt = Clock.Delta; if (!free) { want = Mathf.Clamp(want, 0, Last); scroll = Mathf.Lerp(scroll, want, 1 - Mathf.Exp(-dt * 11)); } paleNow = Mathf.MoveTowards(paleNow, pale, dt * 5);
                int from = Mathf.Max(0, Mathf.FloorToInt(scroll + .01f) * cols), to = Mathf.Min(list.Count, (Mathf.CeilToInt(scroll - .01f) + rows) * cols); old.Clear(); foreach (var k in cells.Keys) if (k < from || k >= to || list[k].def == null) old.Add(k); foreach (int k in old) { var c = cells[k]; cells.Remove(k); c.card.root.gameObject.SetActive(false); spare.Push(c); }
                for (int i = from; i < to; i++)
                {
                    var e = list[i]; if (e.def == null) continue;
                    if (!cells.TryGetValue(i, out var c)) { if (spare.Count > 0) c = spare.Pop(); else { c = new Cell { card = new CardObj(root, w, 0) }; c.label = Look.Text(c.card.root, new Vector3(.24f, .37f, -.02f), new Vector2(.46f, .17f), .15f, "", Look.Paper, TextAlignmentOptions.Right); c.label.fontStyle = FontStyles.Bold; c.label.outlineWidth = .28f; c.label.outlineColor = Color.black; } c.up = 0; c.off = Vector3.zero; c.card.root.gameObject.SetActive(true); cells[i] = c; }
                    c.card.Set(e.def.id); c.up = Mathf.MoveTowards(c.up, i == hover ? 1 : 0, dt * 8); var s = Seat(i); int go = Moved(i); var there = go == i ? s : Seat(go); c.off = Vector3.Lerp(c.off, new Vector3(there.x - s.x, there.y - s.y, there.toward - s.toward), 1 - Mathf.Exp(-dt * 14)); s = (s.x + c.off.x, s.y + c.off.y, s.toward + c.off.z); float u = Fx.Ease(c.up), r = i / cols - scroll - c.off.y / gy, over = Mathf.Clamp01(Mathf.Max(-r, r - rows + 1) * 1.4f), deal = 1 - Mathf.Clamp01((Clock.Now - dealt - (i - from) * .009f) / .2f); var t = c.card.root;
                    Bend(t, s.x, s.y + u * .018f + Mathf.Sin(Clock.Now * .9f + i * 2.3f) * .0009f, s.toward + u * .035f + deal * .05f); t.localRotation *= Quaternion.Euler(0, 0, (Odd(i, 3) * tilt + Mathf.Sin(Clock.Now * (1.1f + .5f * Odd(i, 4)) + i * 1.7f) * .9f) * (1 - u)); t.localScale = Vector3.one * w * (1 + .3f * u); float gone = i == hide ? 1 : Mathf.Max(over, deal); c.card.Dissolve = gone; if (gone <= 0) c.card.Rim(i == hover ? Look.Paper : (Color?)null); c.card.Tint((e.color == Look.Coral ? .5f : 1) * Mathf.Lerp(1, .3f, paleNow));
                    if (c.label.text != e.label) c.label.text = e.label; c.label.color = new Color(e.color.r, e.color.g, e.color.b, (1 - gone) * (1 - paleNow));
                }
                bool some = Last > 0; if (bar.gameObject.activeSelf != some) { bar.gameObject.SetActive(some); knob.gameObject.SetActive(some); } if (some) Bend(knob, Wide / 2 + .014f, y0 + (.5f - scroll / Last) * (Tall * .8f - .03f), .001f);
            }
            /// <summary>Another selection: the cards are dealt anew. Without fresh the rest stays as it is.</summary>
            public void Fill(List<Entry> l, bool fresh) { list = l; hover = -1; Still(); foreach (var c in cells.Values) c.off = Vector3.zero; if (fresh) { dealt = Clock.Now; hide = -1; } want = Mathf.Clamp(want, 0, Last); scroll = Mathf.Clamp(scroll, 0, Last); old.Clear(); foreach (var k in cells.Keys) if (k >= list.Count) old.Add(k); foreach (int k in old) { var c = cells[k]; cells.Remove(k); c.card.root.gameObject.SetActive(false); spare.Push(c); } }
            public void Dispose() { foreach (var c in cells.Values) c.card.Dispose(); foreach (var c in spare) c.card.Dispose(); cells.Clear(); spare.Clear(); }
        }

        readonly Game game; readonly Rig rig; readonly Transform root, lib, own; Transform libKeys, ownKeys; readonly Grid all, mine; readonly DeckBox box; PokeButton wear, find, title; Deck deck; int slot; public int Slot => slot; bool Worn => slot == Settings.Now.Slot; public List<CardDef> hits = new List<CardDef>(); public Deck Now => deck;
        int kind, ydk; Sub sub; int special, made; string search = "", note = ""; const int Whose = 4, Search = 5, More = 6, Naming = 7; int asking; string typed, before = ""; float clearUntil, noteUntil; TextMeshPro status, count, found; bool gone; Vector3 origin;
        static readonly string[] Kinds = { "", "f.monster", "f.spell", "f.trap" };
        static readonly Sub[][] Subs = { null, new[] { Sub.None, Sub.Normal, Sub.Effect, Sub.Ritual, Sub.Fusion, Sub.Synchro, Sub.Tuner, Sub.Flip, Sub.Toon, Sub.Spirit, Sub.Union, Sub.Gemini }, new[] { Sub.None, Sub.Normal, Sub.Quick, Sub.Continuous, Sub.Equip, Sub.Field, Sub.Ritual }, new[] { Sub.None, Sub.Normal, Sub.Continuous, Sub.Counter } };

        public DeckDesk(Game g)
        {
            game = g; rig = g.rig; root = new GameObject("Deckbau").transform; lib = new GameObject("Bibliothek").transform; own = new GameObject("Deck").transform; lib.SetParent(root, false); own.SetParent(root, false);
            all = new Grid(lib, 5, 5, .07f, .0635f, .068f, -.01f, 2.4f); mine = new Grid(own, 10, 6, .052f, .045f, .05f, .03f, 2f); box = new DeckBox(own); box.root.localScale = Vector3.one * .8f; Grid.Bend(box.root, .185f, mine.Bottom - .062f, .03f);
            _ = Deck.Worn; slot = g.EditSlot >= 0 && g.EditSlot < Deck.Slots ? g.EditSlot : Settings.Now.Slot; deck = Deck.Load(slot); Place(); Choose_(); Fill(true); LibKeys(); OwnKeys(); rig.Dim(.35f); Sfx.Play("summon"); Fx.Burst(root.position + root.forward * .5f, Look.Mint * 1.4f, 40, .5f, .012f, .3f);
        }
        void Place()
        {
            var c = rig.Cam.transform; origin = c.position; var f = Vector3.ProjectOnPlane(c.forward, Vector3.up); root.SetPositionAndRotation(origin + Vector3.down * .1f, Quaternion.LookRotation(f.sqrMagnitude < .01f ? Vector3.forward : f)); Seat(lib, -20); Seat(own, 27);
        }
        static void Seat(Transform t, float yaw) { var q = Quaternion.Euler(0, yaw, 0); t.localPosition = q * new Vector3(0, 0, Grid.R); t.localRotation = q; }

        // ------------------------------------------------------------------ keys in the air
        static PokeButton Pill(Transform parent, float x, float y, float toward, float w, string s, bool on, Action a, Color? c = null) { var b = new PokeButton(parent, Vector3.zero, new Vector2(w, .028f), s, c ?? (on ? Look.Mint : Dark), a, .0112f, true); Grid.Bend(b.root, x, y, toward); return b; }
        static TextMeshPro Word(Transform parent, float x, float y, float w, float h, string s, Color c) { var t = Look.Text(parent, Vector3.zero, new Vector2(w, h * 1.5f), h, s, c); Grid.Bend(t.transform, x, y, .002f); t.outlineWidth = .2f; t.outlineColor = Color.black; return t; }
        static Transform Anew(ref Transform t, Transform parent) { if (t) { t.gameObject.SetActive(false); UnityEngine.Object.Destroy(t.gameObject); } t = new GameObject("Tasten").transform; t.SetParent(parent, false); return t; }
        static readonly Color Dark = Look.Hex("#1D212B");
        /// <summary>B: an open list closes first, then the table. The deck is saved with every change.</summary>
        public void GoBack() { if (gone || held != null) return; if (asking == Naming) { typed = null; deck.name = before; deck.Save(slot); } if (asking > 0) Ask(asking); else game.menu.Show(Page.Closed); }
        void Ask(int what) { int was = asking; Named(); asking = was == what ? 0 : what; if (asking == Naming) { typed = null; before = deck.name; } LibKeys(); OwnKeys(); }
        /// <summary>The name is kept with every letter like the cards of the deck; here only the end of writing it.</summary>
        void Named() { if (asking == Naming && typed != null) { deck.name = deck.name.Trim(); deck.Save(slot); } typed = null; if (asking >= More) { asking = 0; OwnKeys(); } asking = 0; }
        string Title => deck.name != "" ? deck.name : Txt.Of(deck.Empty ? "shelf.new" : "deck.slot", slot + 1); string Written => asking == Naming ? (typed ?? Title) + "|" : Title;
        void LibKeys()
        {
            var p = Anew(ref libKeys, lib); all.pale = asking > 0 && asking < Search ? 1 : 0; const float step = .037f, w = .086f; float x = -all.Wide / 2 - .054f, top = all.Top - .03f; float Y(int i) => top - i * step; PokeButton F(int i, string s, bool on, Action a) => Pill(p, x, Y(i), 0, w, s, on || asking == i + 1, a);
            for (int i = 1; i < 4; i++) { int k = i; F(i - 1, Txt.Of(Kinds[k]) + (kind == k && sub != 0 ? " / " + Name(sub) : ""), kind == k, () => { if (kind != k) { kind = k; sub = 0; if (k > 1) made = 0; Choose_(); } Ask(k); }); }
            F(3, Txt.Of(kind == 0 ? "f.special" : kind == 1 ? "f.model" : "f.show"), special > 0, () => { special = 1 - special; made = 0; Named(); Choose_(); LibKeys(); }); 
            // with a 3D model: a key below it for where the model comes from
            int below = special > 0 && kind < 2 && Library.HasModels ? 1 : 0; if (below > 0) Pill(p, x, Y(4), 0, w, Txt.Of(made == 0 ? "f.from" : Library.Origins[made]), made > 0 || asking == Whose, () => Ask(Whose)); find = Pill(p, x, Y(4 + below), 0, w, Sought, search != "" || asking == Search, () => Ask(Search));
            if (kind > 0 || special > 0 || search != "") Pill(p, x, Y(5 + below), 0, w, Txt.Of("f.clear"), false, () => { kind = 0; sub = 0; special = made = 0; search = ""; Named(); Choose_(); LibKeys(); });
            Pill(p, x, all.Bottom + .014f, 0, w, Txt.Of("back"), false, () => game.menu.Show(Page.Closed)); found = Word(p, 0, all.Bottom - .02f, .2f, .011f, Txt.Of("deck.hits", hits.Count), Look.Dim);
            if (asking > 0 && asking < 4) { var l = Subs[asking].Where(s => Library.All.Any(c => In(c, asking) && Library.IsKind(c, s))).ToArray(); Options(p, Y(asking - 1), l.Select(Name).ToArray(), Array.IndexOf(l, sub), i => sub = l[i]); } else if (asking == Whose) { var l = Enumerable.Range(0, Library.Origins.Length).Where(n => n == 0 || Library.All.Any(c => c.id > 0 && c.IsMonster && !c.Is(Sub.Token) && Library.Limit(c.id) > 0 && Library.From(c.id) == n)).ToArray(); Options(p, Y(4), l.Select(n => Txt.Of(Library.Origins[n])).ToArray(), Array.IndexOf(l, made), i => made = l[i]); } else if (asking == Search) Letters(p, all.Bottom - .125f, () => search, s => { search = s; Choose_(); find.label.text = Sought; found.text = Txt.Of("deck.hits", hits.Count); }, false);
        }
        static string Name(Sub s) => Txt.Of(s == Sub.None ? "f.any" : s == Sub.Quick ? "f.quick" : s.ToString());
        static bool In(CardDef c, int kind) => kind == 0 || (kind == 1 ? c.IsMonster : kind == 2 ? c.IsSpell : c.IsTrap);
        /// <summary>Opens beside its key, in front of the cards, which step back meanwhile.</summary>
        void Options(Transform p, float y, string[] s, int now, Action<int> set)
        {
            int cols = s.Length <= 8 ? 1 : s.Length <= 14 ? 2 : 3, rows = (s.Length + cols - 1) / cols; const float w = .098f, h = .034f; float x = -all.Wide / 2 + .035f, top = Mathf.Max(y, all.Bottom + rows * h);
            for (int i = 0; i < s.Length; i++) { int n = i; Pill(p, x + i / rows * w, top - i % rows * h, .045f, w - .005f, s[i], i == now, () => { set(n); asking = 0; Choose_(); LibKeys(); }); }
        }
        string Sought => asking == Search ? search + "|" : search == "" ? Txt.Of("deck.nosearch") : search;
        /// <summary>The keyboard lies below the cards like a real one; what fits is there while one writes.</summary>
        void Letters(Transform p, float y0, Func<string> now, Action<string> set, bool name)
        {
            var k = new GameObject("Tastatur").transform; k.SetParent(p, false); k.localPosition = new Vector3(name ? -.05f : 0, y0, -.1f); k.localRotation = Quaternion.Euler(35, 0, 0); int most = name ? 20 : 24;
            PokeButton K(float x, float y, float w, string s, Color c, Action a) => new PokeButton(k, new Vector3(x, y, 0), new Vector2(w, .033f), s, c, a, .015f, true); void Add(char c) { string s = name ? typed ?? "" : now(); if (s.Length < most && (c != ' ' || s != "" && s[s.Length - 1] != ' ')) set(s + (name && (s == "" || s[s.Length - 1] == ' ') ? c : char.ToLowerInvariant(c))); }
            string[] rows = { "1234567890", "QWERTZUIOP", "ASDFGHJKL", "YXCVBNM" }; for (int r = 0; r < 4; r++) for (int i = 0; i < rows[r].Length; i++) { char c = rows[r][i]; K((i - (rows[r].Length - 1) / 2f) * .038f, .057f - r * .037f, .034f, c.ToString(), Dark, () => Add(c)); }
            K(0, -.091f, .15f, "", Dark, () => Add(' ')); K(-.165f, -.054f, .05f, "<", Dark, () => { string s = now(); if (s != "") set(s.Substring(0, s.Length - 1)); }); K(.165f, -.054f, .05f, Txt.Of("ok"), Look.Green, () => Ask(name ? Naming : Search));
        }
        void OwnKeys()
        {
            var p = Anew(ref ownKeys, own); void Turn(int d) { Named(); var l = Deck.Shown(); int k = l.IndexOf(slot); if (k < 0) k = l.Count - 1; slot = l[(k + d + l.Count) % l.Count]; deck = Deck.Load(slot); note = ""; Fill(true); Marks(); OwnKeys(); }
            float y = mine.Top + .038f, low = mine.Bottom - .062f; Pill(p, -.165f, y, 0, .04f, "<", false, () => Turn(-1)); Pill(p, .165f, y, 0, .04f, ">", false, () => Turn(1)); title = new PokeButton(p, Vector3.zero, new Vector2(.27f, .03f), Written, asking == Naming ? Look.Mint : Dark, () => Ask(Naming), .017f, true); title.label.fontStyle = FontStyles.Bold; Grid.Bend(title.root, 0, y + .01f, 0); count = Word(p, 0, y - .015f, .27f, .0115f, "", Look.Mint); status = Word(p, 0, mine.Bottom - .024f, .44f, .0115f, "", Look.Paper);
            Pill(p, -.165f, low, 0, .074f, Txt.Of("deck.more"), asking == More, () => Ask(More)); if (!deck.Empty) Pill(p, -.089f, low, 0, .068f, Txt.Of("deck.sort"), false, () => { deck.Tidy(); Named(); Store(); Sfx.Play("draw", mine.root.position); }); wear = Pill(p, 0, low, 0, .1f, Txt.Of("deck.wear"), true, () => { if (Deck.Equip(slot)) { game.RestDeck(); Sfx.Play("place", box.root.position); Fx.Ring(box.root.position, .16f, Look.Mint * 1.5f, .5f, Eye - box.root.position); rig.Buzz(.5f, .06f); Head(); } }, Look.Green);
            if (asking == Naming) Letters(p, mine.Bottom - .175f, () => typed ?? Title, s => { typed = s; deck.name = s; deck.Save(slot); title.label.text = Written; box.Set(deck, slot); }, true);
            if (asking == More)
            {
                bool sure = Clock.Now < clearUntil; Pill(p, -.165f, low + .069f, .045f, .087f, Txt.Of("deck.ydk"), false, Ydk);
                if (!deck.Empty) Pill(p, -.165f, low + .102f, .045f, .087f, Txt.Of("deck.copy"), false, Twin);
                Pill(p, -.165f, low + .036f, .045f, .087f, Txt.Of("deck.clear") + (sure ? "?" : ""), false, () => { if (Clock.Now < clearUntil) { deck = new Deck(); clearUntil = 0; deck.Save(slot); slot = Deck.Shown().Last(); asking = 0; Store(); } else { clearUntil = Clock.Now + 4; OwnKeys(); } }, sure ? Look.Coral : Dark);
            }
            Head();
        }
        /// <summary>The same deck once more on a place of its own, with the next free number behind its name; the copy is open then.</summary>
        void Twin()
        {
            int free = Deck.Shown().Last(); asking = 0; if (!Deck.Load(free).Empty) { OwnKeys(); Say(Txt.Of("deck.full")); return; } string b = Title; int n = 2, cut = b.LastIndexOf(' '); if (cut > 0 && b.Length - cut <= 3 && int.TryParse(b.Substring(cut + 1), out int old) && old > 0) { b = b.Substring(0, cut); n = old + 1; }
            var used = new HashSet<string>(Enumerable.Range(0, Deck.Slots).Select(Deck.Load).Where(d => !d.Empty).Select(d => d.name), StringComparer.OrdinalIgnoreCase); string Name(int k) => (b.Length > 17 ? b.Substring(0, 17).Trim() : b) + " " + k; while (used.Contains(Name(n))) n++;
            var copy = deck.Copy(); copy.name = Name(n); deck = copy; slot = free; Store(); Say(Txt.Of("deck.copied", copy.name)); Sfx.Play("place", box.root.position);
        }
        void Head()
        {
            wear.root.gameObject.SetActive(!Worn && !deck.Empty); int n = deck.main.Count, x = deck.extra.Count; bool ok = n >= Deck.Min && n <= Deck.Max && x <= Deck.MaxExtra; count.text = $"{n}{(n < Deck.Min ? " / " + Deck.Min : "")} Deck  ·  {x} Extra"; count.color = ok ? Look.Mint : Look.Hex("#FFC857"); box.Set(deck, slot);
        }

        // ------------------------------------------------------------------ which cards there are
        static string Norm(string s) { var b = new System.Text.StringBuilder(); foreach (char c in s.ToLowerInvariant().Replace("ß", "ss").Normalize(System.Text.NormalizationForm.FormD)) if (char.IsLetterOrDigit(c) && c < 128) b.Append(c); return b.ToString(); }
        void Choose_()
        {
            string q = Norm(search); var l = Library.All.Where(c => c.id > 0 && !c.Is(Sub.Token) && Library.Limit(c.id) > 0 && In(c, kind) && Library.IsKind(c, sub) && (special == 0 || (made > 0 ? Library.From(c.id) == made : Library.Special(c))) && (q == "" || Norm(c.name).Contains(q) || Norm(c.nameDe).Contains(q))); hits = Library.Sorted(l).ToList();
            all.want = all.scroll = 0; all.Fill(hits.Select(Of).ToList(), true);
        }
        /// <summary>A number on the picture only where it says something: already in the deck, or limited.</summary>
        Entry Of(CardDef c) { int n = deck.Count(c.id), lim = Library.Limit(c.id); return new Entry { def = c, label = lim == 0 ? Txt.Of("deck.limit0") : n > 0 || lim < 3 ? n + "/" + lim : "", color = lim == 0 ? Look.Coral : n >= lim ? Look.Hex("#FFC857") : n > 0 ? Look.Mint : Look.Paper }; }
        void Marks() => all.Fill(hits.Select(Of).ToList(), false);
        /// <summary>Every copy is a card of its own; the extra deck begins in a new row.</summary>
        void Fill(bool fresh)
        {
            IEnumerable<Entry> S(List<int> l) => l.Select(Library.Get).Where(c => c != null).Select(c => new Entry { def = c, color = Look.Paper });
            var e = S(deck.main).ToList(); if (deck.extra.Count > 0) while (e.Count % mine.Cols != 0) e.Add(new Entry()); e.AddRange(S(deck.extra)); mine.Fill(e, fresh);
        }
        void Store() { deck.Save(slot); note = ""; Fill(true); Marks(); OwnKeys(); }
        void Changed() { deck.Save(slot); Fill(false); Marks(); Head(); }
        void Say(string s) { note = s; noteUntil = Clock.Now + 4; }
        string brought; /// <summary>A deck file goes to a place of its own; nothing the player has built is written over. Pressed again, the next file takes the place of the one that has just come.</summary>
        void Ydk()
        {
            var l = new List<string>(); foreach (var d in ZipImport.Folders()) try { if (Directory.Exists(d)) l.AddRange(Directory.GetFiles(d, "*.ydk")); } catch (Exception e) { Debug.LogWarning("[Duell] YDK: " + e.Message); }
            if (l.Count == 0) { Say(Txt.Of("deck.ydk0")); return; } l.Sort(StringComparer.OrdinalIgnoreCase); var f = l[ydk++ % l.Count]; try { var d = Deck.FromYdk(File.ReadAllText(f), out int bad); d.name = Path.GetFileNameWithoutExtension(f); if (d.Empty) { Say(Txt.Of("deck.ydk1", d.name, bad)); return; } if (!deck.Empty && JsonUtility.ToJson(deck) != brought) { int free = Deck.Shown().Last(); if (!Deck.Load(free).Empty) { ydk--; Say(Txt.Of("deck.full")); return; } slot = free; } deck = d; brought = JsonUtility.ToJson(d); Store(); Say(Txt.Of("deck.ydk1", d.name, bad)); } catch (Exception e) { Say(e.Message); }
        }

        // ------------------------------------------------------------------ taking, carrying, putting down
        class Held { public CardObj card; public CardDef def; public bool fromDeck; public int index; public Vector3 tip; public float at, flat, size, scale; public int over, place = -1; public Quaternion hand, face; public Transform stage; public Monster monster; public bool asked, model, lying; public float shown; }
        Held held; Vector3 lastTip; bool swiping; float swiped; Grid pulled; float pulledAt, swing;
        Vector3 Eye => rig.Cam.transform.position; public bool Holds => held != null; public bool Staged => held != null && held.monster;
        /// <summary>Where the card goes: the ray of the controller, or for the bare hand the look past the card. 3 = the box, which then wears its picture, 2 = the deck, 1 = all cards.</summary>
        int Over(Vector3 at, bool mineAlready) { var r = rig.Beam ?? new Ray(Eye, at - Eye); var b = box.root.position - r.origin; if (mineAlready && Vector3.Dot(r.direction, b) > 0 && Vector3.Cross(r.direction, b).magnitude < .055f) return 3; return mine.Inside(mine.Hit(r), .03f, .05f, .09f) ? 2 : all.Inside(all.Hit(r), .03f, .05f, .05f) ? 1 : 0; }
        int Point(Grid g) { if (rig.Beam is Ray r) return PokeButton.Aimed == null ? g.At(g.Hit(r)) : -1; if (!rig.RightTracked) return -1; var p = g.Near(rig.RightPinchPos, out float off); return Mathf.Abs(off) < .075f ? g.At(p) : -1; }
        public void Tick()
        {
            if (gone) return; if (Vector3.Distance(Eye, origin) > 1f) Place(); bool open = asking == 0 || asking == Search || asking == Naming; int a = -1, b = -1; if (held == null) { if (open) a = Point(all); if (asking != More) b = Point(mine); }
            if (all.hover != a && a >= 0 || mine.hover != b && b >= 0) rig.Buzz(.12f, .015f); all.hover = swiping ? -1 : a; mine.hover = swiping ? -1 : b;
            // a finger that wipes over the cards moves them
            if (!rig.Beam.HasValue && held == null && !rig.RightPinch)
            {
                Grid g = null; Vector2 p = default; foreach (var x in new[] { all, mine }) { if (x == all && !open) continue; var q = x.Near(rig.RightTip, out float off); if (Mathf.Abs(off) < .04f && x.Inside(q)) { g = x; p = q; } }
                if (g != null) { float dy = lastTip != Vector3.zero ? p.y - g.Near(lastTip, out _).y : 0; swiped += Mathf.Abs(dy); if (swiped > .035f) swiping = true; if (swiping) g.want = g.scroll = Mathf.Clamp(g.scroll + dy / .065f, 0, g.Last); lastTip = rig.RightTip; } else { if (swiping) { all.want = Mathf.Round(all.want); mine.want = Mathf.Round(mine.want); } swiping = false; swiped = 0; lastTip = Vector3.zero; }
            }
            // the controller grips the wall and pulls it up and down; let go with a swing it runs on
            if (rig.Beam is Ray w && held == null)
            {
                if (rig.RightGrabDown) { pulled = mine.Inside(mine.Hit(w), .04f, .06f, .1f) ? mine : open ? all : null; pulledAt = pulled?.Hit(w).y ?? 0; swing = 0; }
                if (pulled != null && rig.RightGrab) { swiping = true; float y = pulled.Hit(w).y, dy = y > 5 ? 0 : (y - pulledAt) / .068f; pulledAt = y > 5 ? pulledAt : y; pulled.want = pulled.scroll = Mathf.Clamp(pulled.scroll + dy, 0, pulled.Last); swing = Mathf.Lerp(swing, dy / Mathf.Max(.001f, Clock.Delta), 1 - Mathf.Exp(-Clock.Delta * 14)); }
                else if (pulled != null) { swiping = false; pulled.Push(swing * .45f); pulled = null; }
            }
            else if (pulled != null) { pulled = null; swiping = false; }
            int st = rig.Stick(0) + rig.Lift(0); if (st != 0) { bool right = rig.Beam is Ray r && mine.Inside(mine.Hit(r), .04f, .06f, .1f); if (right) mine.Push(st * mine.Page); else if (open && held == null) all.Push(st * all.Page); Sfx.Play("page"); }
            if (held == null && rig.RightPinchDown && !swiping) { if (a >= 0) Take(all, a); else if (b >= 0) Take(mine, b); else if (asking > 0 && asking != Search && PokeButton.Aimed == null) Ask(asking); }
            Carry(); all.Tick(swiping); mine.Tick(swiping); box.root.localRotation = Quaternion.Euler(0, 45 + Mathf.Sin(Time.time * .7f) * 35, 0);
            string s = Clock.Now < noteUntil && note != "" ? $"<color=#FFC857>{note}</color>" : held != null && held.over == 3 ? Txt.Of("deck.wrap") : held != null && (held.fromDeck ? held.over == 1 : held.over == 2) ? Txt.Of(held.fromDeck ? "desk.out" : "desk.in") : deck.Playable ? $"<color=#6FE3C1>{Txt.Of(Worn ? "deck.worn" : "deck.ok")}</color>" : $"<color=#FFC857>{Txt.DeckBad}{(Worn && !deck.Empty ? "  ·  " + Txt.Of("deck.worn") : "")}</color>"; if (status.text != s) status.text = s; s = held != null && Library.From(held.def.id) is int whose && whose > 0 ? Txt.Of("deck.from", Txt.Of(Library.Origins[whose])) : Txt.Of("deck.hits", hits.Count); if (found && found.text != s) found.text = s;
        }
        void Take(Grid g, int i)
        {
            var d = g.list[i].def; var from = g.World(i); rig.UsePinch(); PokeButton.Blocked = true; Sfx.Play("draw", from); rig.Buzz(.5f, .03f); var c = new CardObj(null, g.w, d.id); var tip = rig.RightPinchPos; var face = Quaternion.LookRotation(from - Eye); c.root.SetPositionAndRotation(from, face);
            held = new Held { card = c, def = d, fromDeck = g == mine, index = i, tip = tip, size = g.w, at = Clock.Now, hand = rig.RightWrist.rotation, face = Quaternion.LookRotation(tip - Eye) }; c.Sharp(true); if (g == mine) mine.hide = i;
        }
        /// <summary>The card sits in the hand at its lower edge and makes every turn of it. Tipped forward its monster stands up on it; then a turn of the wrist goes further around, so that one sees it from behind too. Upright again it is a card to read.</summary>
        void Carry()
        {
            if (held == null) return; var h = held; float dt = Clock.Delta, age = Clock.Now - h.at; var tip = rig.RightPinchPos; var c = h.card.root;
            var turned = rig.RightWrist.rotation * Quaternion.Inverse(h.hand); float spin = 2 * Mathf.Atan2(turned.y, turned.w) * Mathf.Rad2Deg; spin = Mathf.DeltaAngle(0, spin); var lean = Quaternion.Inverse(Quaternion.AngleAxis(spin, Vector3.up)) * turned;      // the part around the upright axis, and the rest
            float Up(Quaternion q) => Mathf.Asin(Mathf.Clamp(-(q * Vector3.forward).y, -1, 1)) * Mathf.Rad2Deg; float tipped = Up(turned * h.face) - Up(h.face); if (h.def.IsMonster && age > .15f) h.lying = tipped > (h.lying ? 12 : 25);
            if (h.lying && !h.asked) { h.asked = true; Runner.I.StartCoroutine(Load(h)); Sfx.Play("charge", c.position); Fx.Ring(c.position, .16f, CardFace.AttrColor(h.def.attr) * 1.5f, .5f, Vector3.up); }
            h.flat = Mathf.MoveTowards(h.flat, h.lying ? 1 : 0, dt * 3); h.over = h.lying ? 0 : Over(c.position, h.fromDeck); float e = Fx.Ease(h.flat), near = Mathf.InverseLerp(.62f, .4f, Vector3.Distance(tip, Eye)) * Mathf.InverseLerp(48, 30, Vector3.Angle(rig.Cam.transform.forward, tip - Eye)); bool goal = h.fromDeck ? h.over == 1 : h.over == 2;
            float round = spin * (1 + 1.4f * e); var q = Quaternion.AngleAxis(round, Vector3.up) * lean * h.face; var up = q * Vector3.back; q = Quaternion.FromToRotation(up, Vector3.Slerp(up, Vector3.up, e * .5f * (1 - Mathf.Cos(round * Mathf.Deg2Rad)))) * q;      // turned around it lies flat, otherwise one would only see its back
            c.rotation = Quaternion.Slerp(c.rotation, q, 1 - Mathf.Exp(-dt * 22)); h.size = Mathf.Lerp(h.size, h.lying ? .15f : goal ? .09f : Mathf.Lerp(.12f, .2f, near), 1 - Mathf.Exp(-dt * 9)); c.localScale = Vector3.one * h.size;
            c.position = Vector3.Lerp(c.position, tip + c.up * (h.size * CardObj.Ratio * .42f), 1 - Mathf.Exp(-dt * (age < .25f ? 14 : 40))); h.card.Rim(h.over == 3 ? Look.Gold : goal ? !h.fromDeck && Fits(h.def) ? Look.Mint : Look.Coral : (Color?)null);
            if (h.stage) { h.stage.SetPositionAndRotation(c.position - c.forward * .002f, Quaternion.LookRotation(-c.up, -c.forward)); h.stage.localScale = Vector3.one * Mathf.Max(.0001f, h.scale * e); if (h.monster && h.lying && Clock.Now > h.shown) { h.shown = Clock.Now + 5; h.monster.StartCoroutine(Pose(h)); } }
            Room(h); if (rig.RightPinch) return;      // let go
            Drop(h, h.over);
        }
        // the deck lies as the player wants it: main deck from place 0, the extra deck from the next row on
        int Shown_(bool extra) => mine.list.Count(e => e.def != null && e.def.InExtra == extra); int First(bool extra) => extra ? (Shown_(false) + mine.Cols - 1) / mine.Cols * mine.Cols : 0; List<int> Part_(bool extra) => extra ? deck.extra : deck.main;
        /// <summary>Where the k-th card one sees is in the list of the deck.</summary>
        static int Real(List<int> l, int k) { for (int r = 0; r < l.Count; r++) if (Library.Get(l[r]) != null && k-- == 0) return r; return l.Count; }
        float edgeAt;
        /// <summary>The others make room where the held card would go. At the upper or lower end the cards roll on.</summary>
        void Room(Held h)
        {
            bool x = h.def.InExtra; int lo = First(x), n = Shown_(x), left = n - (h.fromDeck ? 1 : 0); mine.from = lo; mine.to = lo + n; mine.out1 = h.fromDeck ? h.index : -1; mine.after = 0; h.place = -1;
            if (h.over != 2 || !h.fromDeck && !Fits(h.def)) { mine.gap = h.fromDeck && h.over != 1 ? h.index : -1; return; }
            var p = mine.Hit(rig.Beam ?? new Ray(Eye, h.card.root.position - Eye)); h.place = Mathf.Clamp(mine.Place(p) - lo, 0, left); mine.gap = lo + h.place; if (!h.fromDeck && !x && n > 0 && n % mine.Cols == 0) mine.after = mine.Cols;
            int roll = p.y > mine.Top ? -1 : p.y < mine.Bottom ? 1 : 0; if (roll == 0) edgeAt = Clock.Now + .4f; else if (Clock.Now > edgeAt) { edgeAt = Clock.Now + .3f; mine.Push(roll); }
        }
        bool Fits(CardDef d) => deck.Count(d.id) < Library.Limit(d.id) && (d.InExtra ? deck.extra.Count < Deck.MaxExtra : deck.main.Count < Deck.Max);
        static int Find(Grid g, int id) => g.list.FindLastIndex(e => e.def != null && e.def.id == id);
        void Drop(Held h, int over)
        {
            if (over == 3) { deck.wrap = h.def.id; deck.Save(slot); box.Set(deck, slot); Say(Txt.Of("deck.wrapped", Txt.Name(h.def))); Sfx.Play("place", box.root.position); Fx.Burst(box.root.position, Look.Gold * 1.4f, 14, .14f, .007f, .02f); Back(h); return; }
            var l = Part_(h.def.InExtra); int lo = First(h.def.InExtra); if (h.fromDeck && over == 1) { l.RemoveAt(Real(l, h.index - lo)); Done(h); Changed(); int i = Find(all, h.def.id); Fly(h, all, i, "draw", Look.Coral); return; }
            if (h.fromDeck && over == 2 && h.place >= 0 && lo + h.place != h.index) { l.RemoveAt(Real(l, h.index - lo)); l.Insert(Real(l, h.place), h.def.id); Done(h); Changed(); mine.hide = lo + h.place; Fly(h, mine, mine.hide, "place", Look.Mint); return; }
            if (!h.fromDeck && over == 2)
            {
                if (deck.Add(h.def.id)) { if (h.place >= 0) { l.RemoveAt(l.Count - 1); l.Insert(Real(l, h.place), h.def.id); } int k = h.place; Done(h); Changed(); int i = k >= 0 ? First(h.def.InExtra) + k : Find(mine, h.def.id); if (i >= 0) mine.Show(i); mine.hide = i; Fly(h, mine, i, "place", Look.Mint); return; }
                int lim = Library.Limit(h.def.id); Say(lim == 0 ? Txt.Of("deck.limit0") : deck.Count(h.def.id) >= lim ? Txt.Of("deck.limitn", lim) : Txt.Of("desk.full")); Sfx.Play("negate", h.card.root.position); rig.Buzz(.8f, .1f);
            }
            Back(h);
        }
        void Back(Held h) { Done(h); if (h.fromDeck) mine.hide = h.index; Fly(h, h.fromDeck ? mine : all, h.index, "draw", Look.Paper); }
        void Done(Held h) { held = null; mine.hide = -1; mine.Still(); PokeButton.Blocked = false; h.card.Rim(null); if (h.stage) { if (h.monster) Fx.Burst(h.stage.position + Vector3.up * .05f, CardFace.AttrColor(h.def.attr) * 1.5f, 18, .18f, .008f, .03f); UnityEngine.Object.Destroy(h.stage.gameObject); } if (h.model) { h.model = false; Library.Release(h.def.id); } h.monster = null; }
        void Fly(Held h, Grid to, int i, string sound, Color c) => Runner.I.StartCoroutine(FlyRun(h, to, i, sound, c));
        IEnumerator FlyRun(Held h, Grid to, int i, string sound, Color c)
        {
            var t = h.card.root; var p = t.position; var q = t.rotation; float s = t.localScale.x; for (float k = 0; k < 1 && t && !gone; k += Clock.Delta / .28f) { float e = Fx.Ease(k); var g = to.World(i); t.SetPositionAndRotation(Vector3.Lerp(p, g, e) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .04f, Quaternion.Slerp(q, Quaternion.LookRotation(g - Eye), e)); t.localScale = Vector3.one * Mathf.Lerp(s, to.w, e); yield return null; }
            if (!gone && t) { Sfx.Play(sound, t.position); Fx.Burst(t.position, c * 1.4f, 14, .14f, .007f, .02f); if (to == mine && held == null && mine.hide == i) mine.hide = -1; } h.card.Dispose();
        }
        /// <summary>The model, or without one the picture as a hologram, small on the card.</summary>
        IEnumerator Load(Held h)
        {
            int id = h.def.id; GameObject p = null; AnimationClip[] a = null; yield return Library.LoadModel(id, (x, y) => { p = x; a = y; }); if (p && (held != h || gone)) { Library.Release(id); yield break; }
            Texture art = null, mask = null; if (p) h.model = true; else { yield return Hologram.Load(id, (x, y) => { art = x; mask = y; }); if (!art) yield break; if (held != h || gone) { UnityEngine.Object.Destroy(art); UnityEngine.Object.Destroy(mask); yield break; } }
            h.stage = new GameObject("Kleine Buehne").transform; h.stage.position = h.card.root.position; var m = p ? Monster.Create(p, a, h.stage, Library.Meters(id), 1, id) : Monster.Project(art, mask, h.stage, id, 1, CardFace.AttrColor(h.def.attr)); h.monster = m; float wide = m.Height; foreach (var r in m.GetComponentsInChildren<Renderer>()) if (p) wide = Mathf.Max(wide, Mathf.Max(r.bounds.size.x, r.bounds.size.z) * .8f);
            h.stage.localScale = Vector3.one * (h.scale = .15f / Mathf.Max(.05f, wide)); var c = CardFace.AttrColor(h.def.attr) * 1.5f; m.EdgeColor(c); m.Dissolve = 1; Sfx.Play("summon", h.stage.position); Fx.Burst(h.stage.position, c, 26, .22f, .009f, .03f); h.shown = Clock.Now + 1.6f; for (float t = 0; t < 1 && m; t += Clock.Delta / .55f) { m.Dissolve = 1 - t; h.card.Glow(c, Mathf.Sin(t * Mathf.PI) * .5f); yield return null; } if (m) m.Dissolve = 0; if (h.card.root) h.card.Glow(c, 0);
        }
        /// <summary>From time to time it shows what it can.</summary>
        IEnumerator Pose(Held h) { var c = CardFace.AttrColor(h.def.attr); yield return DuelView.Safe(h.monster ? h.monster.Draw(c) : null); if (h.monster) yield return DuelView.Safe(h.monster.Rest(c)); if (h.monster) h.monster.Calm(); }
        /// <summary>Scrolls to a card and says where it lies; without a card the middle.</summary>
        public Vector3 Spot(bool deck, int id) { var g = deck ? mine : all; int i = Find(g, id); if (i < 0) return g.root.position; g.Show(i); return g.World(i); }
        public void Dispose()
        {
            if (gone) return; gone = true; if (held != null) { var h = held; Done(h); h.card.Dispose(); } all.Dispose(); mine.Dispose(); box.Dispose(); UnityEngine.Object.Destroy(root.gameObject); rig.Dim(0);
        }
    }
}
