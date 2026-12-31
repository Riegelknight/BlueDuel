using System;
using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Everything that has happened, to read later: the game runs on without asking, so nobody has to follow every move live.
    /// It only knows what this player was allowed to see. The panel shows the newest first; a tap on a line shows the card.
    /// </summary>
    public class History
    {
        public class Line { public int turn, player, id, count = 1; public string text; public NoteKind kind; }
        const int Rows = 9; public readonly List<Line> lines = new List<Line>(); readonly int me; readonly Action<int> card; Panel panel; int page; public bool Open => panel != null && panel.root;
        public Panel Panel => panel; public Func<string, string> keyed = s => s;
        public History(int me, Action<int> card) { this.me = me; this.card = card; }

        Phase phase; static string Name(int id) => id == 0 ? Txt.Of("log.card") : Txt.Name(Library.Get(id));
        static string Where(Loc l) => Txt.Of(l == Loc.Hand ? "hand" : l == Loc.Deck ? "deck" : l == Loc.Grave ? "grave" : l == Loc.Banish ? "banished" : l == Loc.Extra ? "extra" : "field");
        public void Add(Frame f, string foe)
        {
            string s = null, a = Name(f.aId), b = Name(f.bId); int id = f.aId; Rec now = f.cards.Find(c => c.uid == f.a); var last = lines.LastOrDefault();
            switch (f.kind)
            {
                case NoteKind.Turn: s = Txt.Of("log.turn", f.turn); break;
                case NoteKind.Phase: if ((Phase)f.n == Phase.Battle || (Phase)f.n == Phase.Main2) s = Txt.Of("ph" + f.n); break;
                case NoteKind.Draw: s = Txt.Of("log.draw"); id = 0; break;      // never which card: the log is written before the player has pulled it from the deck
                case NoteKind.Summon: s = Txt.Of("log.summon", a); break; case NoteKind.SpecialSummon: s = Txt.Of("log.special", a); break; case NoteKind.Set: s = Txt.Of("log.set", a); break; case NoteKind.Flip: s = Txt.Of("log.flip", a); break; case NoteKind.Position: s = Txt.Of(f.cards.Any(c => c.uid == f.a) ? now.defPos ? "log.defpos" : "log.attackpos" : "log.position", a); break;
                case NoteKind.Activate: s = Txt.Of("log.activate", a) + (f.n > 1 ? "  ·  " + Txt.Of("log.chain", f.n) : ""); break; case NoteKind.Negated: s = Txt.Of("log.negated", a); break;
                case NoteKind.Attack: s = f.b >= 0 ? Txt.Of("log.attack", a, b) : Txt.Of("log.direct", a); break; case NoteKind.Destroyed: s = (f.n & (int)Why.Battle) != 0 ? Txt.Of("log.battle", a) : f.bId != 0 ? Txt.Of("log.by", a, b) : Txt.Of("log.destroyed", a); break;
                case NoteKind.Move: { var from = (Loc)(f.n & 255); var to = (Loc)(f.n >> 8); if (from == to || last?.kind == NoteKind.Destroyed && last.id == id && to == Loc.Grave) break;      // that it goes to the graveyard is said already
                    s = f.text.Contains("Discard") ? Txt.Of("log.discard", a) : f.text.Contains("Tribute") ? Txt.Of("log.tribute", a) : f.text.Contains("Material") ? Txt.Of("log.material", a) : Txt.Of("log.move", a, Where(from), Where(to)); if (f.text.Contains("Cost")) s = Txt.Of("log.cost", s); break; }
                case NoteKind.Chosen: { string word = DuelView.Word(f.text); if (word != "") s = Txt.Of("log.chosen", word); break; } case NoteKind.Works: if (last != null && last.id == f.n && last.turn == f.turn) break; id = f.n; s = Txt.Of("log.works", Name(id)); break; case NoteKind.Missed: s = Txt.Of("log.missed", a); break;
                case NoteKind.Counter: s = f.text == "turn" ? Txt.Of("log.turns", a, f.n) : Txt.Of("log.counter", a, (f.n > 0 ? "+" : "") + f.n); break;
                case NoteKind.Damage: case NoteKind.Pay: if (f.n > 0) { s = Txt.Of(f.kind == NoteKind.Pay ? "log.pay" : "log.damage", f.n, f.lp[f.player]); id = 0; } break; case NoteKind.Heal: s = Txt.Of("log.heal", f.n, f.lp[f.player]); id = 0; break;
                case NoteKind.Target: if (f.b >= 0) { s = Txt.Of("log.target", a, b); id = f.bId != 0 ? f.bId : id; } break; case NoteKind.Equip: s = Txt.Of("log.equip", a, b); break; case NoteKind.Control: s = Txt.Of("log.control", a); break;
                case NoteKind.Coin: s = Txt.Of("log.coin", Txt.Of(f.n > 0 ? "heads" : "tails")); break; case NoteKind.Die: s = Txt.Of("log.die", f.n); break; case NoteKind.Reveal: s = Txt.Of("log.reveal", a); break; case NoteKind.Shuffle: s = Txt.Of(f.text.StartsWith("set:") ? "log.mix" : "log.shuffle"); break;
                case NoteKind.Win: s = Txt.Of(f.player > 1 ? "why.draw" : "log.win"); break;
            }
            if (s == null) return;
            // these two phases are only worth a line if something happens in them
            if (f.phase != phase) { phase = f.phase; if ((phase == Phase.Standby || phase == Phase.End) && f.kind != NoteKind.Turn && f.kind != NoteKind.Phase) { last = new Line { turn = f.turn, player = f.active, text = Txt.Of("ph" + (int)phase), kind = NoteKind.Phase }; lines.Add(last); } }
            if (last != null && last.text == s && last.player == f.player && (f.kind == NoteKind.Draw || f.kind == NoteKind.Shuffle || f.kind == NoteKind.SpecialSummon || f.kind == NoteKind.Move)) last.count++; else lines.Add(new Line { turn = f.turn, player = f.player, id = id, text = s, kind = f.kind });
            if (Open && page == 0) Draw();
        }
        /// <summary>The newest entry without the name in front of it.</summary>
        public string Last => lines.Count == 0 ? "" : lines[lines.Count - 1].text;
        string Say(Line l) => (l.player > 1 ? "<color=white>" : l.player == me ? "<color=#5FE3D6>" + Txt.Of("you") : "<color=#FF7A59>" + Txt.Of("foe")) + "</color>  " + l.text + (l.count > 1 ? "  x" + l.count : "");

        public void Toggle(Transform eye) { if (Open) Close(); else { page = 0; Draw(); if (!Cockpit.On) panel.Place(eye, -4, .5f, .05f); Low(); } }
        /// <summary>5D's: it lies low and comes along.</summary>
        public void Low() { if (Cockpit.On && Open) { var s = Cockpit.Seat(panel.size); panel.At(s.position, s.rotation); } }
        public void Close() { panel?.Dispose(); panel = null; }
        public void Turn(int by) { int all = Pages; if (!Open || all < 2) return; page = Mathf.Clamp(page + by, 0, all - 1); Draw(); }
        int Pages => Mathf.Max(1, Mathf.CeilToInt(lines.Count / (float)Rows));
        void Draw()
        {
            var at = Open ? new Pose(panel.root.position, panel.root.rotation) : (Pose?)null; Close(); const float w = .5f, row = .04f; panel = new Panel(Txt.Of("log.title"), new Vector2(w, .12f + Rows * row)); if (at.HasValue) panel.At(at.Value.position, at.Value.rotation); float top = panel.size.y / 2 - .085f; page = Mathf.Min(page, Pages - 1);
            for (int k = 0; k < Rows; k++)
            {
                int i = lines.Count - 1 - page * Rows - k; if (i < 0) break; var l = lines[i]; float y = top - k * row; bool head = l.kind == NoteKind.Turn;
                var key = panel.Key(0, y, w - .03f, row - .004f, "", head ? (l.player == me ? Look.Hex("#1B6A66") : Look.Hex("#7A2A20")) : Look.Slate, () => { if (l.id != 0) card(l.id); });
                if (l.id != 0 && !head) { var pic = Look.Prim(PrimitiveType.Quad, key.cap, new Vector3(-w / 2 + .034f, 0, PokeButton.Face), new Vector3(.0235f, .0235f * CardObj.Ratio, 1), Color.white); pic.GetComponent<Renderer>().sharedMaterial = Look.Pic(CardFace.Get(l.id)); }
                var t = Look.Text(key.cap, new Vector3(.022f, 0, PokeButton.Face), new Vector2(w - .085f, row - .008f), .0125f, "<color=#9AA9D0>" + l.turn + "</color>   " + Say(l), Look.Paper, TextAlignmentOptions.Left); Look.Wrap(t, true); t.overflowMode = TextOverflowModes.Ellipsis; if (head) t.fontStyle = FontStyles.Bold;
            }
            float fy = -panel.size.y / 2 + .027f; panel.Key(-.185f, fy, .1f, .036f, keyed(Txt.Of("back")), Look.Slate, Close, .0135f); if (Pages > 1) { panel.Key(-.09f, fy, .06f, .036f, "<", Look.Slate, () => Turn(-1)); panel.Key(.09f, fy, .06f, .036f, ">", Look.Slate, () => Turn(1)); } panel.Text(-.05f, fy, .1f, .02f, .012f, page + 1 + " / " + Pages, Look.Dim, TextAlignmentOptions.Center);
        }
    }
}
