using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Duell.Rules;
using UnityEngine;
using UnityEngine.Networking;

namespace Duell
{
    /// <summary>
    /// All cards. The data (names, values, texts, limits) is part of the game; pictures and 3D models come from
    /// the two ZIP files and lie unpacked in the game's own folder.
    /// </summary>
    public static class Library
    {
        [Serializable] class CardFile { public List<CardDef> cards = new List<CardDef>(); }

        public static string Root => Path.Combine(Application.persistentDataPath, "Inhalt");
        public static string ArtDir => Path.Combine(Root, "Karten");
        public static string ModelDir => Path.Combine(Root, "Modelle");

        static HashSet<int> models, calls;
        /// <summary>Monsters that can Special Summon themselves from the hand by their own text (from the rule scripts).</summary>
        public static bool Calls(int id) => (calls ??= new HashSet<int>(Lines("Spezial").Select(int.Parse))).Contains(id);

        /// <summary>One of the two games: its cards, its list, its texts. They never mix; the player picks one in the settings.</summary>
        class Format { public CardPool pool; public List<CardDef> cards; public HashSet<int> ids; public Dictionary<int, int> limits = new Dictionary<int, int>(); }
        static readonly Format[] formats = new Format[2]; static List<CardDef> every;
        public static bool Goat => Settings.Now.goat; /// <summary>Edison on the move, see Ride.</summary>
        public static bool Ride => Settings.Now.ride && !Goat; /// <summary>0 = Edison, 1 = Goat, 2 = 5D's.</summary>
        public static int Game => Goat ? 1 : Ride ? 2 : 0;
        static Format Now => formats[Goat ? 1 : 0] ??= Read(Goat);
        static IEnumerable<string> Lines(string file) => Resources.Load<TextAsset>(file).text.Split('\n').Select(l => l.Trim()).Where(l => l != "" && l[0] != '#');
        static Format Read(bool goat)
        {
            if (RuleData.Now == null) { RuleData.Now = new RuleData(Resources.Load<TextAsset>("Regeln").bytes); Rules.Duel.Log = s => Debug.LogWarning("[Duell] Regelkern: " + s); }
            every ??= JsonUtility.FromJson<CardFile>(Resources.Load<TextAsset>("Karten").text).cards; var f = new Format { pool = new CardPool(every) }; 
            f.pool.AddReadings(Resources.Load<TextAsset>("Lesarten").text); if (goat) f.pool.AddReadings(Resources.Load<TextAsset>("Lesarten-Goat").text);
            f.ids = goat ? new HashSet<int>(Lines("Karten-Goat").Select(int.Parse)) : new HashSet<int>(every.Select(c => c.id)); f.ids.RemoveWhere(id => RuleData.Now.Code(id, goat) == 0); f.cards = every.Where(c => f.ids.Contains(c.id)).ToList();
            foreach (var l in Lines(goat ? "Limits-Goat" : "Limits-Edison")) { var c = l.Length > 2 ? f.pool.Named(l.Substring(2)) : null; if (c != null) f.limits[c.id] = l[0] - '0'; }
            return f;
        }
        static Dictionary<string, int> called;
        /// <summary>The card a file is named after, by its number or its name in either language ("46986414.glb", "Dunkler Magier (1).glb", "Dark Magician-2.fbx"); 0 = none. Only whole names count, so no other file is ever taken for one.</summary>
        public static int CardOf(string file, bool numberOnly = false)
        {
            _ = Now; string n = Path.GetFileNameWithoutExtension(file).Trim(); if (called == null) { called = new Dictionary<string, int>(); foreach (var c in every) { called[c.id.ToString()] = c.id; if (c.IsMonster) foreach (var x in new[] { c.name, c.nameDe }) { var k = ModelMaker.Plain(x ?? ""); if (k.Length > 2 && !called.ContainsKey(k)) called[k] = c.id; } } }
            int At(string s) => called.TryGetValue(ModelMaker.Plain(s), out int id) && (!numberOnly || id.ToString() == ModelMaker.Plain(s)) ? id : 0; int i = At(n); return i != 0 || n.Length < 4 || !char.IsDigit(n[n.Length - 1]) || "-_ ".IndexOf(n[n.Length - 2]) < 0 ? i : At(n.Substring(0, n.Length - 2));
        }
        /// <summary>The rules' view of the cards in the chosen format. It knows every card by name, also those that may not be played.</summary>
        public static CardPool Pool => Now.pool;
        /// <summary>The cards of the chosen format; only these can be put into a deck.</summary>
        public static List<CardDef> All => Now.cards;
        public static bool Legal(int id) => Now.ids.Contains(id);
        /// <summary>How many copies a deck may hold (Edison: list of March 2010, Goat: list of April 2005).</summary>
        public static int Limit(int id) => !Legal(id) ? 0 : Now.limits.TryGetValue(id, out int n) ? n : 3;
        /// <summary>Something to look at: a monster with a 3D model, a spell or trap with a show of its own.</summary>
        public static bool Special(CardDef c) => ModelIds.Contains(c.id) || !c.IsMonster && Shows.Own(c.name);
        static readonly Sub[] order = { Sub.Quick, Sub.Continuous, Sub.Equip, Sub.Field, Sub.Ritual, Sub.Counter };
        /// <summary>The group a card is sorted into. Monsters: Normal, Effect, Ritual, Fusion, Synchro; spells and traps: Normal, Quick-Play, Continuous, Equip, Field, Ritual, Counter.</summary>
        public static int Group(CardDef c) => !c.IsMonster ? Array.FindIndex(order, c.Is) + 1 : c.Is(Sub.Synchro) ? 4 : c.Is(Sub.Fusion) ? 3 : c.Is(Sub.Ritual) ? 2 : c.Is(Sub.Normal) ? 0 : 1;
        /// <summary>Is it one of this kind, as the filter means it: "Effect" are the plain effect monsters, "Normal" every card without a further kind.</summary>
        public static bool IsKind(CardDef c, Sub s) => s == Sub.None || (s == Sub.Normal ? Group(c) == 0 : s == Sub.Effect ? c.IsMonster && Group(c) == 1 : c.Is(s));
        /// <summary>How cards lie on the wall and in the deck: monsters, spells, traps; in their groups monsters by level and ATK, the rest by name.</summary>
        public static IEnumerable<CardDef> Sorted(IEnumerable<CardDef> l) => l.OrderBy(c => c.IsMonster ? 0 : c.IsSpell ? 1 : 2).ThenBy(Group).ThenByDescending(c => c.IsMonster ? c.level : 0).ThenByDescending(c => c.IsMonster ? c.atk : 0).ThenBy(c => c.NameIn(Txt.German), StringComparer.OrdinalIgnoreCase).ThenBy(c => c.id);
        // the few cards whose text was another one in 2005
        static readonly Dictionary<int, (string de, string en)> old = new Dictionary<int, (string, string)>
        {
            [8131171] = ("Du kannst diese Karte während deiner Standby Phase vom Friedhof auf deine Hand nehmen.", "During your Standby Phase, if this card is in your Graveyard, you can return it to your hand."),
            [87910978] = ("Zahle 800 Life Points und wähle 1 offenes Monster deines Gegners. Übernimm bis zur End Phase die Kontrolle über dieses Monster.", "Pay 800 Life Points and select 1 face-up monster your opponent controls. Take control of that monster until the End Phase."),
        };
        public static string Text(CardDef d) => Goat && old.TryGetValue(d.id, out var t) ? Txt.German ? t.de : t.en : d.TextIn(Txt.German);

        // tokens are not in the card file: the duel tells their values, see Board
        static readonly Dictionary<int, CardDef> tokens = new Dictionary<int, CardDef>();
        /// <summary>The German name stands in the text of the card that brings the token. Its own text says who that was.</summary>
        public static void AddToken(CardDef d)
        {
            var s = d.by > 0 ? Pool.Get(d.by) : null; tokens[d.id] = d; faces.Remove(d.id); if (s == null) return;
            var de = System.Text.RegularExpressions.Regex.Matches(s.descDe ?? "", "[„\"“”»«]([^„\"“”»«]*?Spielmarke)n?[\"“”»«]"); if (de.Count > 0) d.nameDe = de[0].Groups[1].Value;
            d.desc = $"Special Summoned by \"{s.name}\"."; d.descDe = $"Als Spezialbeschwörung beschworen durch „{s.NameIn(true)}“.";
        }
        static readonly Dictionary<int, int> faces = new Dictionary<int, int>(), bodies = new Dictionary<int, int>(); static Dictionary<int, int[]> looks;
        /// <summary>Resources/Spielmarken.txt: which pictures the tokens of a card have, and whose model they borrow.</summary>
        static void ReadLooks()
        {
            looks = new Dictionary<int, int[]>(); var t = Resources.Load<TextAsset>("Spielmarken"); if (!t) return;
            foreach (var l in t.text.Split('\n'))
            {
                var p = l.Split('#')[0].Split(new[] { ' ', '\r' }, StringSplitOptions.RemoveEmptyEntries); if (p.Length < 2) continue;
                looks[int.Parse(p[0])] = p.Skip(1).Select(x => { var q = x.Split('='); int n = int.Parse(q[0]); if (q.Length > 1) bodies[n] = int.Parse(q[1]); return n; }).ToArray();
            }
        }
        /// <summary>The number of the figure: like Face, but an Ojama token is simply the Ojama itself if there is a model of it, and the Obnoxious Celtic Guard the Celtic Guardian.</summary>
        public static int Body(int id) { if (looks == null) ReadLooks(); int f = Face(id); return !ModelIds.Contains(f) && bodies.TryGetValue(f, out int b) && ModelIds.Contains(b) ? b : f; }
        /// <summary>The number under which pictures and models of a card are looked for. A token has its own one, mostly the number after that of the card that brings it, if there are files for it; else it is unchanged.</summary>
        public static int Face(int id)
        {
            if (id >= 0) return id; if (faces.TryGetValue(id, out int f)) return f; f = id;
            if (Get(id) is CardDef d)
            {
                if (looks == null) ReadLooks(); var real = Pool.Named(d.name);
                if (d.by > 0 && looks.TryGetValue(d.by, out var l) && l[(-1 - id) % 12 % l.Length] is int own && (ArtFile(own.ToString()) != null || HoloIds.Contains(own) || ModelIds.Contains(own) || bodies.TryGetValue(own, out int lent) && ModelIds.Contains(lent))) f = own;
                else if (real != null && real.Is(Sub.Token)) f = real.id;
                else if (d.by > 0 && Pool.Get(d.by + 1) == null && (ArtFile((d.by + 1).ToString()) != null || ModelIds.Contains(d.by + 1))) f = d.by + 1;
            }
            return faces[id] = f;
        }
        /// <summary>File name of the picture: the own one of a token, else that of the card that brings it, else one for all tokens.</summary>
        public static string ArtName(int id)
        {
            if (id >= 0) return id.ToString(); string own = Face(id).ToString(); if (ArtFile(own) != null) return own; string by = (Get(id)?.by ?? 0).ToString(); return ArtFile(by) != null ? by : "token";
        }
        public static CardDef Get(int id) => id < 0 ? tokens.TryGetValue(id, out var t) ? t : null : id == 0 ? null : Pool.Get(id);

        // ------------------------------------------------------------------ files
        public static bool HasArt { get { try { return Directory.Exists(ArtDir) && Directory.EnumerateFiles(ArtDir, "*.jpg").Any(); } catch (IOException) { return false; } } }
        public static bool HasModels => ModelIds.Count > 0;
        public static HashSet<int> ModelIds
        {
            get
            {
                if (models != null) return models;
                models = new HashSet<int>();
                if (Directory.Exists(ModelDir)) foreach (var f in Directory.GetFiles(ModelDir, "*" + RawModel.Ext)) if (int.TryParse(Path.GetFileNameWithoutExtension(f), out int id)) models.Add(id);
                return models;
            }
        }
        static Dictionary<int, Vector2> local;
        /// <summary>Models the player has added, with height and width as in Shape (lokal.txt, written when the model is taken out of Download).</summary>
        public static Dictionary<int, Vector2> Local
        {
            get
            {
                if (local != null) return local; local = new Dictionary<int, Vector2>(); var c = System.Globalization.CultureInfo.InvariantCulture; string f = Path.Combine(ModelDir, "lokal.txt"); if (!File.Exists(f)) return local;
                foreach (var l in File.ReadAllLines(f)) { var p = l.Split(' '); if (p.Length > 2 && int.TryParse(p[0], out int id) && ModelIds.Contains(id) && float.TryParse(p[1], System.Globalization.NumberStyles.Float, c, out float h) && float.TryParse(p[2], System.Globalization.NumberStyles.Float, c, out float w)) local[id] = new Vector2(h, w); }
                return local;
            }
        }
        /// <summary>Where a model comes from, in the order of Origins: 0 = the card has none, 1 = made by the player (Local, and whatever is in no list), then as in Herkunft.txt.</summary>
        public static int From(int id)
        {
            if (origin == null) { origin = new Dictionary<int, int>(); foreach (var l in Lines("Herkunft")) { var p = l.Split(' '); int k = Array.IndexOf(Origins, "f." + p[0]); for (int i = 1; i < p.Length; i++) origin[int.Parse(p[i])] = k; } }
            return !ModelIds.Contains(id) ? 0 : !Local.ContainsKey(id) && origin.TryGetValue(id, out int o) ? o : 1;
        }
        static Dictionary<int, int> origin; public static readonly string[] Origins = { "f.any", "f.own", "f.cross", "f.dawn", "f.saikyo", "f.claude" };
        static Dictionary<int, float> meters;
        /// <summary>A token that borrows a figure keeps its own size, if one is known; else that of the figure.</summary>
        public static int Sized(int token, int body) { int f = Face(token); Meters(f); return meters.ContainsKey(f) ? f : body; }
        /// <summary>How big a monster is in its own world (Resources/Groessen.txt): one scale for all, no matter where the model or picture comes from.</summary>
        public static float Meters(int id)
        {
            if (meters == null)
            {
                meters = new Dictionary<int, float>(); var t = Resources.Load<TextAsset>("Groessen");
                if (t) foreach (var l in t.text.Split('\n')) { var p = l.Split(' '); if (p.Length > 1 && int.TryParse(p[0], out int n) && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float m)) meters[n] = m; }
            }
            return meters.TryGetValue(id, out float h) ? h : .5f * Mathf.Pow(1.36f, Mathf.Clamp(Get(id)?.level ?? 4, 1, 11));
        }
        static Dictionary<int, float> fits;
        /// <summary>A picture that is filled by a bust or by spread wings looks far larger than a whole slender figure of the same height: how much smaller it has to be (Resources/Hologramme.txt).</summary>
        public static float Fit(int id)
        {
            if (fits == null) { fits = new Dictionary<int, float>(); var t = Resources.Load<TextAsset>("Hologramme"); if (t) foreach (var l in t.text.Split('\n')) { var p = l.Split(' '); if (p.Length > 1 && int.TryParse(p[0], out int n) && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f)) fits[n] = f; } }
            return fits.TryGetValue(id, out float k) ? k : .85f;
        }
        static Dictionary<int, Vector2> shapes;
        /// <summary>How high (x) and how wide (y) a model really is in its resting movement, 1 = as high as it lies in the pack: Resources/Masse.txt. 0 = not measured.</summary>
        public static Vector2 Shape(int id)
        {
            if (shapes == null)
            {
                shapes = new Dictionary<int, Vector2>(); var t = Resources.Load<TextAsset>("Masse"); var c = System.Globalization.CultureInfo.InvariantCulture;
                if (t) foreach (var l in t.text.Split('\n')) { var p = l.Split(' '); if (p.Length > 2 && int.TryParse(p[0], out int n)) shapes[n] = new Vector2(float.Parse(p[1], c), float.Parse(p[2], c)); }
            }
            int b = Body(id); if (Other(b)) return Local[b]; return shapes.TryGetValue(b, out var s) || Local.TryGetValue(b, out s) ? s : Vector2.zero;
        }
        /// <summary>A model of the player's own choice: what was measured on the usual one does not fit it.</summary>
        static bool Other(int body) => Local.ContainsKey(body);
        static Dictionary<int, Vector3> stands;
        /// <summary>Some models sink, float or lean away in their own movement. How far each has to be moved back, in heights of the model: Resources/Stand.txt, measured by "-nur stand".</summary>
        public static Vector3 Stand(int id)
        {
            if (stands == null)
            {
                stands = new Dictionary<int, Vector3>(); var t = Resources.Load<TextAsset>("Stand"); var c = System.Globalization.CultureInfo.InvariantCulture;
                if (t) foreach (var l in t.text.Split('\n')) { var p = l.Split(' '); if (p.Length > 3 && int.TryParse(p[0], out int n)) stands[n] = new Vector3(float.Parse(p[1], c), float.Parse(p[2], c), float.Parse(p[3], c)); }
            }
            if (Other(Body(id))) return Vector3.zero; return stands.TryGetValue(Body(id), out var s) ? s : Vector3.zero;
        }
        static HashSet<int> holos;
        /// <summary>Monsters of which there is a picture cut out along the figure (holo_ and form_ in the picture pack).</summary>
        public static HashSet<int> HoloIds
        {
            get
            {
                if (holos != null) return holos; holos = new HashSet<int>();
                if (Directory.Exists(ArtDir)) foreach (var f in Directory.EnumerateFiles(ArtDir, "holo_*.jpg")) if (int.TryParse(Path.GetFileNameWithoutExtension(f).Substring(5), out int id)) holos.Add(id);
                return holos;
            }
        }
        public static void FilesChanged() { models = null; local = null; holos = null; faces.Clear(); CardFace.Forget(); }

        public static string ArtFile(string name)
        {
            foreach (var e in new[] { ".jpg", ".png" }) { var f = Path.Combine(ArtDir, name + e); if (File.Exists(f)) return f; }
            return null;
        }
        static int loading;
        /// <summary>Card picture, decoded beside the game so nothing stutters. The caller destroys the texture.</summary>
        public static IEnumerator Art(string name, Action<Texture2D> done)
        {
            var f = ArtFile(name);
            if (f == null) { done(null); yield break; }
            var p = new Picture(); Runner.I.StartCoroutine(Read(name, f, p)); while (!p.done) yield return null; p.taken = true; done(p.tex);
        }
        class Picture { public Texture2D tex; public bool done, taken; }
        /// <summary>Runs on the runner: when the card that asked goes away meanwhile, the place in the queue is free again and nothing is left over.</summary>
        static IEnumerator Read(string name, string f, Picture p)
        {
            while (loading >= 3) yield return null;
            loading++;
            for (int go = 0; go < 3 && !p.tex; go++) { if (go > 0) yield return new WaitForSecondsRealtime(.3f); using (var r = UnityWebRequestTexture.GetTexture("file://" + f.Replace('\\', '/').Replace("#", "%23"), true))
            {
                yield return r.SendWebRequest();
                if (r.result == UnityWebRequest.Result.Success) p.tex = DownloadHandlerTexture.GetContent(r);
                else Debug.LogWarning("[Duell] Bild " + name + ": " + r.error);
            } }
            loading--; p.done = true; yield return null; yield return null; yield return null; if (!p.taken && p.tex) UnityEngine.Object.Destroy(p.tex);
        }

        // ------------------------------------------------------------------ models
        class Model { public RawModel raw; public GameObject prefab; public Recording[] clips; public bool busy; public int users; public float used; }
        static readonly Dictionary<int, Model> loaded = new Dictionary<int, Model>();
        const int Keep = 10;

        /// <summary>Loads the monster of a card; null when there is none. Every success needs one Release.</summary>
        public static IEnumerator LoadModel(int id, Action<GameObject, Recording[]> done)
        {
            id = Body(id); if (!ModelIds.Contains(id)) { done(null, null); yield break; }
            if (!loaded.TryGetValue(id, out var m)) { loaded[id] = m = new Model { busy = true }; Runner.I.StartCoroutine(Fetch(id, m)); }      // on the runner: a card that goes away must not stop the loading
            while (m.busy) yield return null;
            if (!m.prefab) { done(null, null); yield break; }
            m.users++; m.used = Time.time;
            done(m.prefab, m.clips);
        }
        static IEnumerator Fetch(int id, Model m)
        {
            yield return RawModel.Load(Path.Combine(ModelDir, id + RawModel.Ext), x => m.raw = x); m.prefab = m.raw?.root; m.clips = m.raw?.moves; m.busy = false;
        }
        public static void Release(int id)
        {
            id = Body(id); if (loaded.TryGetValue(id, out var m)) { m.users--; m.used = Time.time; }
            foreach (var k in loaded.Where(k => k.Value.users <= 0 && !k.Value.busy).OrderBy(k => k.Value.used).Take(Mathf.Max(0, loaded.Count - Keep)).ToList())
            {
                k.Value.raw?.Unload();
                loaded.Remove(k.Key);
            }
        }
    }
}
