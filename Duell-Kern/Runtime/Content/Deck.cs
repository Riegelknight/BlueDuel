using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Duell
{
    /// <summary>One of the player's decks. Edison and Goat have a folder each: Decks/Edison and Decks/Goat, deck1.json ... deck10.json.</summary>
    [Serializable]
    public class Deck
    {
        public const int Slots = 10, Min = 40;
        /// <summary>In 2005 there was no upper limit, neither for the deck nor for the fusion deck; the numbers only keep it carryable.</summary>
        public static int Max => Library.Goat ? 120 : 60; public static int MaxExtra => Library.Goat ? 60 : 15;
        public string name = "";
        public List<int> main = new List<int>(), extra = new List<int>();
        /// <summary>Card whose picture is wrapped around the deck box; 0 = the game picks the strongest monster.</summary>
        public int wrap;
        /// <summary>The cards lie as the player has put them. Decks from before the player could do that are sorted once when they are loaded.</summary>
        public bool placed;
        /// <summary>By kind, level and name, like the wall of all cards.</summary>
        public void Tidy() { foreach (var l in new[] { main, extra }) { var s = Library.Sorted(l.Select(Library.Get).Where(c => c != null)).Select(c => c.id).Concat(l.Where(i => Library.Get(i) == null)).ToList(); l.Clear(); l.AddRange(s); } placed = true; }
        public int Cover
        {
            get
            {
                if (wrap != 0 && Library.Get(wrap) != null) return wrap;
                return extra.Concat(main).Select(Library.Get).Where(c => c != null).OrderByDescending(c => c.IsMonster ? c.level * 1000 + c.atk : 0).Select(c => c.id).FirstOrDefault();
            }
        }

        static string Folder => Path.Combine(Application.persistentDataPath, "Decks", Library.Goat ? "Goat" : "Edison");
        static string FilePath(int slot) { Open(); return Path.Combine(Folder, "deck" + (slot + 1) + ".json"); }
        static readonly bool[] opened = new bool[2];
        /// <summary>Once per start and game: a folder without any deck gets the starter deck of this version, which from then on is a deck like any other. A folder with a deck in it is never touched.</summary>
        static void Open()
        {
            int g = Library.Goat ? 1 : 0; if (opened[g]) return; opened[g] = true;
            try
            {
                bool first = !Directory.Exists(Folder); Directory.CreateDirectory(Folder); if (Enumerable.Range(0, Slots).Any(i => File.Exists(FilePath(i)))) return;
                // decks of earlier versions lay beside the settings: they move in behind the starter deck, which goes into the disk
                var old = new List<string>(); if (first) for (int i = 0; i < Slots; i++) { var f = Path.Combine(Application.persistentDataPath, (g == 1 ? "goat" : "deck") + (i + 1) + ".json"); if (File.Exists(f) && !Blank(f)) old.Add(f); }
                int n = old.Count < Slots ? 1 : 0; if (n == 1) File.WriteAllText(FilePath(0), JsonUtility.ToJson(Sample(0)));
                foreach (var f in old) File.Move(f, FilePath(n++));
                Settings.Now.Slot = 0; Settings.Save();
            }
            catch (Exception e) { Debug.LogWarning("[Duell] Deckordner: " + e.Message); }
        }
        static bool Blank(string file) { try { return JsonUtility.FromJson<Deck>(File.ReadAllText(file)).Empty; } catch (Exception) { return true; } }
        public static Deck Load(int slot)
        {
            Deck d = null;
            try { var half = FilePath(slot) + ".neu"; if (File.Exists(half) && !File.Exists(FilePath(slot))) File.Move(half, FilePath(slot)); if (File.Exists(FilePath(slot))) d = JsonUtility.FromJson<Deck>(File.ReadAllText(FilePath(slot))); }
            catch (Exception e) { Debug.LogWarning("[Duell] Deck: " + e.Message); }
            if (d == null) d = new Deck();
            d.main.RemoveAll(i => Library.Limit(i) == 0); d.extra.RemoveAll(i => Library.Limit(i) == 0);      // forbidden cards are in no deck, not even against the AI
            if (!d.placed) d.Tidy();
            return d;
        }
        public bool Empty => main.Count + extra.Count == 0; public Deck Copy() => new Deck { name = name, wrap = wrap, placed = placed, main = new List<int>(main), extra = new List<int>(extra) };
        /// <summary>The slots a player sees: every deck, and behind them one single empty place for a new one as long as there is room.</summary>
        public static List<int> Shown()
        {
            var l = new List<int>(); int free = -1; for (int i = 0; i < Slots; i++) if (!Load(i).Empty) l.Add(i); else if (free < 0) free = i; if (free >= 0) l.Add(free); return l;
        }

        // ------------------------------------------------------------------ the deck in the duel disk: any one of the player's decks. Whether it is legal only matters between two people
        static readonly Deck[] worn = new Deck[2]; static readonly int[] wornSlot = { -1, -1 };
        /// <summary>The deck that lies in the duel disk, as it was saved last, legal or not; empty when the player has thrown it away.</summary>
        public static Deck Worn { get { int g = Library.Goat ? 1 : 0, s = Settings.Now.Slot; return worn[g] != null && wornSlot[g] == s ? worn[g] : Wear(s >= 0 && s < Slots ? Load(s) : new Deck()); } }
        static Deck Wear(Deck d) { int g = Library.Goat ? 1 : 0; wornSlot[g] = Settings.Now.Slot; return worn[g] = d.Copy(); }
        /// <summary>Is there a legal deck in the disk for this game? Between two people both are needed, because the host chooses the game.</summary>
        public static bool Ready(bool goat) { bool was = Settings.Now.goat; Settings.Now.goat = goat; try { return Worn.Playable; } finally { Settings.Now.goat = was; } }
        /// <summary>Puts a deck into the duel disk; an unfinished one too, for trying it out against the AI.</summary>
        public static bool Equip(int slot) { var d = Load(slot); if (d.Empty) return false; Settings.Now.Slot = slot; Settings.Save(); Wear(d); return true; }
        /// <summary>For the menu line.</summary>
        public static string WornName { get { var d = Worn; return "<b>" + Txt.Format + "</b>  ·  " + (d.Empty ? Txt.Of("deck.none") : (d.name != "" ? d.name : Txt.Of("deck.slot", Settings.Now.Slot + 1)) + (d.Playable ? "" : "  ·  <color=#FFC857>" + Txt.Of("deck.notlegal") + "</color>")); } }
        public void Save(int slot)
        {
            placed = true; try { var f = FilePath(slot); if (Empty) File.Delete(f); else { File.WriteAllText(f + ".neu", JsonUtility.ToJson(this)); File.Delete(f); File.Move(f + ".neu", f); } }
            catch (Exception e) { Debug.LogWarning("[Duell] Deck: " + e.Message); }
            if (slot == Settings.Now.Slot) Wear(this);
        }

        public int Count(int id) => main.Count(x => x == id) + extra.Count(x => x == id);
        /// <summary>How many cards are seen in the disk before a duel: a deck that is not legal is not shown there, it only appears when the duel against the AI begins.</summary>
        public int Seen => Playable ? main.Count : 0;
        public bool Playable => main.Count >= Min && main.Count <= Max && extra.Count <= MaxExtra && main.Concat(extra).GroupBy(x => x).All(g => g.Count() <= Library.Limit(g.Key));
        public bool Add(int id)
        {
            var c = Library.Get(id); if (c == null || Count(id) >= Library.Limit(id)) return false;
            var l = c.InExtra ? extra : main; if (l.Count >= (c.InExtra ? MaxExtra : Max)) return false;
            l.Add(id); return true;
        }
        public bool Remove(int id) => main.Remove(id) || extra.Remove(id);

        /// <summary>Later cards whose own number lies close behind that of another card.</summary>
        static readonly HashSet<int> others = new HashSet<int> { 10000010, 10000011, 10000012, 10000020, 15150371, 89252157, 98049934 };
        /// <summary>Other programs number the same card with another picture up to 20 higher: then the usual one is meant.</summary>
        static int Usual(int id) { if (Library.Get(id) == null && !others.Contains(id)) for (int k = 1; k <= 20; k++) if (Library.Get(id - k) != null) return id - k; return id; }
        /// <summary>The usual deck file of duel simulators: card numbers under #main, #extra and !side.</summary>
        public static Deck FromYdk(string text, out int unknown)
        {
            var d = new Deck { placed = true }; unknown = 0; int part = 0;
            foreach (var raw in text.Split('\n'))
            {
                var l = raw.Trim();
                if (l.StartsWith("#main")) part = 0; else if (l.StartsWith("#extra")) part = 1; else if (l.StartsWith("!side")) part = 2;
                else if (part < 2 && int.TryParse(l, out int id)) { id = Usual(id); if (!Library.Legal(id) || !d.Add(id)) unknown++; }
            }
            return d;
        }

        // ------------------------------------------------------------------ the decks of the game: lines "[Name]" and "1 Card Name". The first is the starter deck of the player, the others are played by the AI
        static readonly List<Deck>[] both = new List<Deck>[2];
        public static List<Deck> Samples
        {
            get
            {
                var samples = both[Library.Goat ? 1 : 0]; if (samples != null) return samples; both[Library.Goat ? 1 : 0] = samples = new List<Deck>();
                foreach (var raw in Resources.Load<TextAsset>(Library.Goat ? "Beispieldecks-Goat" : "Beispieldecks").text.Split('\n'))
                {
                    var l = raw.Trim(); if (l == "" || l[0] == '#') continue;
                    if (l[0] == '[') { samples.Add(new Deck { name = l.Trim('[', ']') }); continue; }
                    var c = Library.Pool.Named(l.Substring(2)); if (c == null) { Debug.LogWarning("[Duell] Beispieldeck: unbekannt " + l); continue; }
                    for (int i = 0; i < l[0] - '0'; i++) samples[samples.Count - 1].Add(c.id);
                }
                return samples;
            }
        }
        /// <summary>What the AI plays today.</summary>
        public static Deck Foe() => Sample(UnityEngine.Random.Range(1, Samples.Count));
        public static Deck Sample(int i) { var s = Samples[i % Samples.Count]; return new Deck { name = s.name, main = new List<int>(s.main), extra = new List<int>(s.extra) }; }
    }
}
