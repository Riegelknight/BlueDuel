using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Which card gets which show. Named cards are listed in Shows.Spells, Shows.Traps and Shows.Monsters; every other card gets one that fits
    /// what it does and which element it belongs to. New one: write a few lines there, the names are the English card names.
    /// </summary>
    public static partial class Shows
    {
        static Dictionary<string, Show> named; static readonly Dictionary<string, Show> made = new Dictionary<string, Show>(); static readonly Show Plain = new Show();
        static void Add(string names, Show a) { foreach (var n in names.Split('|')) { if (named.ContainsKey(n)) Debug.LogWarning("[Duell] Auftritt doppelt: " + n); named[n] = a; } }
        static void Read() { if (named != null) return; named = new Dictionary<string, Show>(); Spells(); Traps(); Monsters(); Grounds(); Goats(); Owns(); Decks(); Sizes(); }
        /// <summary>
        /// How large the pictures of the cards are played. A person as a monster is .42 high (Monster.Tall); a thing or a figure that a card brings should be about .2 to .26, so it never outgrows
        /// the monsters it stands among. Only what covers the whole field, holds a monster or is worn by one follows its own measure. Look at them with effekte.sh, which writes down all heights.
        /// </summary>
        static void Sizes()
        {
            void Is(float size, string names) { foreach (var n in names.Split('|')) if (named.TryGetValue(n, out var a)) a.size = size; else Debug.LogWarning("[Duell] Groesse ohne Auftritt: " + n); }
            Is(.32f, "Trade-In|A Hero Emerges"); Is(.38f, "Solemn Judgment"); Is(.4f, "Upstart Goblin|Messenger of Peace"); Is(.42f, "Instant Fusion|Pot of Avarice|Reckless Greed|Chaos Greed|Destiny Draw"); Is(.45f, "Terraforming|Foolish Burial|Barrel Behind the Door|Fusion Sage");
            Is(.5f, "Jar of Greed|Solar Recharge|Super Solar Nutrient|Six Samurai United|Gold Sarcophagus|Limiter Removal|Hero Signal|Good Goblin Housekeeping|Gladiator Proving Ground");
            Is(.55f, "Ultimate Offering|Allure of Darkness|Smashing Ground|Book of Life|Monster Reincarnation|The Warrior Returning Alive|Phoenix Wing Wind Blast|Enemy Controller|Blaze Accelerator|Wave-Motion Cannon|Mass Driver|Secret Barrel");
            Is(.7f, "Coffin Seller"); Is(.6f, "Graceful Charity|Card Destruction|E - Emergency Call|Emergency Teleport|Future Fusion|Gateway of the Six|Burial from a Different Dimension|Shield Crush|Horn of Heaven|Black Horn of Heaven|Gladiator Beast War Chariot|Limit Reverse|Psychic Overload|Miracle Fertilizer|Toon World|Black Whirlwind|Mystical Space Typhoon|Dust Tornado|Snatch Steal|Legacy of Yata-Garasu");
            Is(.65f, "Backup Soldier|Charge of the Light Brigade|Sage's Stone|Ancient Rules|Reload|Dark Factory of Mass Production|Black Illusion Ritual|Fragrance Storm"); Is(.45f, "Hammer Shot"); Is(.95f, "Nobleman of Crossout|Nobleman of Extermination");
            Is(.75f, "Solidarity|Dark Bribe|Delinquent Duo|Rivalry of Warlords|Gozen Match|Mirror of Oaths|Valhalla, Hall of the Fallen|Power Filter|Prohibition|Swing of Memories|Gladiator Beast's Respite|Heart of the Underdog|Magical Mallet|Anti-Spell Fragrance|System Down|Moray of Greed|Grave of the Super Ancient Organism|Dragon's Mirror|Shadow-Imprisoning Mirror|Ordeal of a Traveler|Fiend's Sanctuary|Advance Draw"); Is(.8f, "Pot of Greed");
            foreach (var n in new[] { "Instant Fusion", "Reasoning", "Magical Dimension", "Ojama Trio", "Sage's Stone", "Ancient Rules" }) named[n].own = true;
        }
        public static IEnumerable<string> Names { get { Read(); return named.Keys; } }
        public static bool Own(string name) { Read(); return named.ContainsKey(name); }
        public static Show Of(Cast k)
        {
            Read(); var d = k.def; if (d == null) return Plain; if (named.TryGetValue(d.name, out var a)) return a; string key = d.id + ":" + k.effect; if (!made.TryGetValue(key, out a)) made[key] = a = Fitting(d, k.effect); return a;
        }

        // ------------------------------------------------------------------ colours
        static Color Hex(string s, float k = 1) => Stage.Hex(s, k);
        static readonly Color Light = Hex("fff0c0", 1.7f), Black = Hex("08060e"), Violet = Hex("9b6bff", 1.6f), Ice = Hex("a9e4ff", 1.4f), Fire = Hex("ff8a2a", 1.9f), Sand = Hex("d9b27a"), Leaf = Hex("7fd45a", 1.3f), Gold = Hex("ffd257", 1.6f), Blood = Hex("ff3b4a", 1.5f), Ghost = Hex("9fffd0", 1.2f), Sky = Hex("8fd6ff", 1.5f), Pink = Hex("ff7ac0", 1.5f);
        static float Rnd(float a, float b) => UnityEngine.Random.Range(a, b);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 On(float a, float r, float y = 0) => new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
        static readonly Vector3 Up = Vector3.up;

        // ------------------------------------------------------------------ while a card is played
        /// <summary>The card lights up: a circle writes itself under it, spells green, traps pink, monsters in their own colour.</summary>
        public static IEnumerator Lit(Stage s)
        {
            var d = s.cast.def; var c = d.IsTrap ? Hex("ff5cb0", 1.3f) : d.IsSpell ? Hex("4be8c8", 1.3f) : CardFace.AttrColor(d.attr) * 1.4f; int points = d.IsTrap ? 5 : d.Is(Sub.Quick) ? 3 : d.Is(Sub.Continuous) ? 8 : d.IsSpell ? 6 : 4;
            var at = s.Home; var r = s.Flat(Sheet.Circle, at, .3f, c, c, new Vector4(points, .5f, 0, 0)); var p = s.Pillar(at, .16f, .75f, c * .7f, 1.8f); s.Sparks(at + Up * .1f, c, 14, .5f, .03f, .15f, 1.4f); yield return s.All(s.Open(r, .45f), s.Open(p, .3f)); yield return s.Wait(.9f); yield return s.Open(p, .5f, 0);
        }
        /// <summary>A chain grows from the last card to the new one.</summary>
        public static IEnumerator Links(Stage s, Vector3 from, Vector3 to)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(Vector3.Distance(from, to) / .1f), 3, 16); s.Sound("chain", from); for (int i = 0; i < n; i++) { float k = (i + .5f) / n; var p = s.Part("glied", Vector3.Lerp(from, to, k) + Up * Mathf.Sin(k * Mathf.PI) * .12f, .16f, Quaternion.LookRotation(Vector3.Cross(to - from, Up + V(.01f, 0, 0)), to - from) * Quaternion.Euler(0, i % 2 * 90, 0), Hex("ffd98a")); p.Glow(Gold, .8f); s.Go(s.Pop(p, .2f)); yield return s.Wait(.03f); }
        }
        /// <summary>Out of the game: a rift swallows the card.</summary>
        public static IEnumerator Banish(FieldCard k, FieldView field)
        {
            var g = new GameObject("Riss").transform; g.SetParent(field.Half(k.rec.ctrl), false); g.position = k.Aim + Vector3.up * .05f * field.unit; if (Fx.Eye) { var d = g.position - Fx.Eye.position; d.y = 0; g.rotation = Quaternion.LookRotation(d); g.position += d.normalized * .1f * field.unit; }
            var r = new Sheet(Sheet.Rift, Parts.Upright, g, V(0, -.35f, 0) * field.unit, V(.7f, .8f, 1) * field.unit, Violet, Hex("1a0b33"), new Vector4(.45f, 0, 0, 0), 0); Sfx.Play("warp", g.position); var p = k.transform.position; var to = g.position + Vector3.down * (k.Aim.y - p.y) * .1f; k.Edges(Violet);
            for (float t = 0; t < 1; t += Time.deltaTime / .85f) { r.Age = Mathf.Clamp01(t * 3); float e = Mathf.Clamp01((t - .25f) / .75f); e = e * e * e; k.transform.position = Vector3.Lerp(p, to, e); k.transform.localScale = new Vector3(1 - e * .93f, 1 + Mathf.Sin(t * Mathf.PI) * .3f - e * .95f, 1 - e * .93f); yield return null; }
            k.Gone = 1; for (float t = 0; t < 1; t += Time.deltaTime / .3f) { r.Age = 1 - t; yield return null; } r.Kill(); UnityEngine.Object.Destroy(g.gameObject);
        }

        // ------------------------------------------------------------------ special ways onto the field, by the kind of monster
        static readonly Show synchro = new Show { arrive = Synchro }, fusion = new Show { arrive = Fusion }, ritual = new Show { arrive = Ritual }, tribute = new Show { arrive = Tribute };
        /// <summary>A set monster is turned over.</summary>
        public static readonly Show FlipShow = new Show { arrive = Flipped };
        /// <summary>A Special Summon is known at once by its thin golden light, the same gold in which the card shone in the hand. No more than that.</summary>
        public static IEnumerator Sign(Stage s, FieldCard k)
        {
            var at = s.Foot(k); s.Sound("magic", at); s.Ring(at + Up * .02f, .4f, Gold, .7f); var l = s.Pillar(at, .24f, .95f, Gold * .9f, 1.5f); yield return s.Open(l, .2f); yield return s.Wait(.3f); yield return s.Open(l, .45f, 0);
        }
        /// <summary>
        /// used: number of tributes for a normal summon, -1 for a special summon. A plain summon has no show at all: the card is laid down, the monster comes out, the card is gone.
        /// Tribute summons are rare and get the big entrance of their kind (graves for zombies, gears for machines ...). Special summons show how synchro, fusion and ritual came about; made = the materials are known. Cards with an entrance of their own have it however they come.
        /// </summary>
        public static Show Entrance(CardDef d, int used, bool made = true)
        {
            if (d == null || !d.IsMonster || used == 0 || d.Is(Sub.Token)) return null; Read(); entrances.TryGetValue(d.name, out var own); if (used > 0) return own ?? new Show { arrive = OfKind(d) }; if (!made) return own;
            return d.frame == "synchro" ? synchro : d.frame == "fusion" ? fusion : d.frame == "ritual" ? ritual : own;
        }
        /// <summary>The entrance by type; who has none of its own (warriors, beasts) breaks out of the ground in the light of its attribute.</summary>
        static Func<Stage, FieldCard, IEnumerator> OfKind(CardDef d)
        {
            string r = (d.type ?? "").ToLowerInvariant(); bool Is(params string[] l) => l.Any(r.Contains); var c = Element(d.attr);
            if (Is("zombie")) return FromGrave; if (Is("dragon")) return (s, k) => FromSky(s, k, c); if (Is("pyro", "dinosaur")) return FromFire; if (Is("thunder")) return FromThunder; if (Is("aqua", "fish", "sea serpent")) return FromIce;
            if (Is("plant", "insect")) return FromPlant; if (Is("machine")) return FromRobot; if (Is("psychic")) return Beamed; if (Is("fairy", "divine")) return FromHeaven; if (Is("spellcaster")) return (s, k) => FromCircle(s, k, c);
            if (Is("fiend", "reptile")) return FromDark; if (Is("rock")) return FromRock; if (Is("winged")) return FromWind; return Tribute;
        }
        static readonly Dictionary<string, Show> entrances = new Dictionary<string, Show>();
        /// <summary>Its stars draw rings around a column of light, the monster comes out of the middle.</summary>
        /// <summary>One ring of light: a hoop that can be seen from the side and a thin line that can be seen from above.</summary>
        class Hoop { public Sheet band, line; public Vector3 At { set { if (band.Alive) { band.t.localPosition = value; line.t.localPosition = value; } } } public float Size { set { if (band.Alive) { band.t.localScale = new Vector3(value, .05f, value); line.t.localScale = Vector3.one * value * 1.05f; } } } public Quaternion Turn { set { if (band.Alive) { band.t.localRotation = value; line.t.localRotation = value; } } } public float Age { set { band.Age = line.Age = value; } } }
        static Hoop MakeHoop(Stage s, Vector3 at, float r, Color c) { var h = new Hoop { band = s.Pillar(at, r, .05f, c, .25f), line = s.Round(Sheet.Circle, at, r, Up, c, c, new Vector4(12, .8f, 0, 0)) }; h.Size = r; return h; }
        /// <summary>
        /// The tuner dissolves and becomes rings of light, as many as its level. They fly over to the other material and close around it; it turns into light and stars,
        /// a beam shoots through all rings, and in it stands the new monster.
        /// </summary>
        static IEnumerator Synchro(Stage s, FieldCard k)
        {
            s.holds = true; var at = s.Foot(k); var green = Hex("6dffa0", 1.7f); var ids = s.view.Used.ToList(); s.view.Used.Clear(); var l = s.view.Mates.Where(m => m && !m.used).ToList(); s.view.Mates.Clear(); foreach (var m in l) { m.used = true; ids.Remove(m.rec.id); }
            var hand = s.view.HandPoint(s.cast.player); var minis = new List<CardObj>(); foreach (int id in ids.Take(4)) { var c = s.Mini(id, s.L(hand), .12f); c.EdgeColor(green); minis.Add(c); }      // materials that were not on the field
            var tuner = l.FirstOrDefault(m => m.Def != null && m.Def.Is(Sub.Tuner)); int lvl = Mathf.Max(2, k.Def?.level ?? 4), n = Mathf.Clamp(tuner ? tuner.Def.level : ids.Select(Library.Get).Where(d => d != null && d.Is(Sub.Tuner)).Select(d => d.level).DefaultIfEmpty(lvl / 3).First(), 1, 8), stars = Mathf.Clamp(lvl - n, 1, 10);
            var rest = l.Where(m => m != tuner).ToList(); var src = tuner ? s.Chest(tuner) : at + V(-.45f * s.Theirs, .45f, 0); float high = Mathf.Max(.62f, rest.Select(m => s.Tall(m)).DefaultIfEmpty(.6f).Max() + .1f); s.Dim(.6f); s.Sound("charge", src);
            // the others come to the middle, the tuner rises
            var p0 = rest.Select(m => m.transform.position).ToList(); var t0 = tuner ? tuner.transform.position : Vector3.zero; var up = src + Up * .22f;
            yield return s.Over(.45f, t => { float e = Stage.Ease(t); for (int i = 0; i < rest.Count; i++) if (rest[i]) { rest[i].transform.position = Vector3.Lerp(p0[i], s.W(at + (rest.Count > 1 ? On(i * 6.283f / rest.Count, .13f) : Vector3.zero) + Up * .1f), e); rest[i].Light(green, t * .5f); } if (tuner) { tuner.transform.position = t0 + Up * .22f * s.U * e; tuner.Light(green, .3f + t * .7f); } for (int i = 0; i < minis.Count; i++) { minis[i].root.localPosition = Vector3.Lerp(s.L(hand), at + V((i - (minis.Count - 1) / 2f) * .2f, .4f, 0), e); s.Grow(minis[i], .12f, e); } });
            // it falls apart into rings
            s.Sound("synchro", up); s.Ring(up, .5f, green, .45f, Vector3.back); s.Sparks(up, green, 45, .9f); if (tuner) s.Go(s.Over(.45f, t => { if (!tuner) return; tuner.Gone = t; tuner.transform.localScale = Vector3.one * (1 + t * .35f); if (t >= 1) tuner.through = true; }));
            var rings = new List<Hoop>(); float R = .3f + .03f * rest.Count; for (int i = 0; i < n; i++)
            {
                var h = MakeHoop(s, up, .05f, green); rings.Add(h); int j = i; float y = .12f + high * (n == 1 ? .5f : (float)i / (n - 1)); var q = UnityEngine.Random.rotation; float lift = Rnd(.15f, .4f); s.Go(s.Over(.55f, t => { float e = Stage.Ease(t); h.Age = Mathf.Clamp01(t * 3); h.Size = Mathf.Lerp(.05f, R, e); h.At = Vector3.Lerp(up, at + Up * y, e) + Up * Mathf.Sin(t * Mathf.PI) * lift; h.Turn = Quaternion.Slerp(q, Quaternion.identity, e); if (UnityEngine.Random.value < .5f) s.Sparks(Vector3.Lerp(up, at + Up * y, e), green, 1, .1f, .03f, .2f); }));
                s.After(.55f, () => { s.Sound("tap", at); s.Ring(at + Up * y, R * 1.3f, green, .3f); }); yield return s.Wait(.07f);
            }
            yield return s.Wait(.5f);
            // the one inside becomes light and stars
            s.Sound("magic", at); var st = new List<Part>(); for (int i = 0; i < stars; i++) { var p = s.Part("stern", at + Up * (.14f + high * (stars == 1 ? .5f : (float)i / (stars - 1))), .11f, 0, Hex("fff3b0", 1.5f)); p.Emit(1.7f); p.Dissolve = 1; st.Add(p); }
            foreach (var c in minis) s.Go(s.Over(.4f, t => c.Dissolve = t)); bool tilt = false; yield return s.Over(.55f, t =>
            {
                foreach (var m in rest) if (m) { m.Light(green, 1); m.Gone = Mathf.Clamp01(t * 1.25f); m.transform.localScale = new Vector3(1 - t * .55f, 1 + t * .25f, 1 - t * .55f); } for (int i = 0; i < stars; i++) { st[i].Dissolve = Mathf.Clamp01(1.2f - t * 1.6f); st[i].t.localRotation = Quaternion.Euler(0, t * 540 + i * 40, 0); }
                float w = Mathf.Sin(t * Mathf.PI); for (int i = 0; i < n; i++) rings[i].Turn = Quaternion.Euler(w * 14 * (i % 2 == 0 ? 1 : -1), t * 200, 0); if (!tilt && t > .6f) { tilt = true; s.Say(at + Up * (high + .38f), n + " + " + stars + " = " + lvl, Hex("caffdc", 1.2f), .11f, 1.3f); }
            });
            foreach (var m in rest) if (m) m.through = true; if (tuner) tuner.through = true;
            // the beam through all rings
            var beam = s.Pillar(at, .05f, 3.2f, Hex("e6fff0", 2), .55f); beam.Age = 1; s.Sound("power", at); s.Sound("boom", at); s.Sparks(at + Up * .5f, green, 70, 1.6f, .05f, .2f); s.Ring(at + Up * .03f, 1.4f, green, .7f); s.Go(s.Over(.22f, t => { if (beam.Alive) beam.t.localScale = V(Mathf.Lerp(.05f, .34f, t), 3.2f, Mathf.Lerp(.05f, .34f, t)); })); k.brisk = true; yield return s.Wait(.12f);
            foreach (var p in st) s.Go(s.Fade(p, .12f)); for (int i = 0; i < n; i++) { var h = rings[i]; int j = i; s.Go(s.Over(.6f, t => { h.Size = R + t * (.35f + j * .06f); h.Age = 1 - t; })); } s.Go(k.Settle()); yield return s.Wait(.4f); s.Go(s.Shut(beam, 0, .55f)); for (float t = 0; !k.Settled && t < 5; t += Time.deltaTime) yield return null; s.Dim(0);
        }
        static IEnumerator Later(Stage s, float t, IEnumerator e) { yield return s.Wait(t); yield return e; }
        /// <summary>The materials fly up in the middle of the field, small, circling into each other. Out of the light comes the new monster and goes to its place.</summary>
        static IEnumerator Fusion(Stage s, FieldCard k)
        {
            var ids = s.view.Used.Take(5).ToList(); s.view.Used.Clear(); int n = ids.Count; var mid = V(0, .66f, 0); var a = Hex("ff9a3c", 1.5f); var b = Hex("7d8bff", 1.5f); s.Dim(.45f); s.Sound("vortex", mid); var v = s.Round(Sheet.Vortex, mid, .6f, s.ToEye(mid) * Vector3.back, a, Hex("5a6bff", 1.4f), new Vector4(2, 5, .02f, 0)); s.Go(s.Open(v, .5f)); var l = ids.Select(x => s.Figure(x, V(0, .05f, 0), .6f)).ToList();
            yield return s.Over(n > 0 ? 1.3f : .6f, t =>
            {
                float e = Stage.Ease(t); for (int i = 0; i < n; i++) if (l[i]) { float w = i * 6.283f / n + t * t * 9; var p = V(Mathf.Sin(w) * .62f, Mathf.Lerp(.06f, .5f, e), Mathf.Cos(w) * .4f); p.x *= 1 - e * e; p.z *= 1 - e * e; l[i].localPosition = p; l[i].localRotation = s.ToEye(p) * Quaternion.Euler(0, 180, 0); l[i].localScale = Vector3.one * .6f * (1 - .8f * e * e); }
                if (UnityEngine.Random.value < .5f) s.Sparks(mid + UnityEngine.Random.insideUnitSphere * .5f, UnityEngine.Random.value < .5f ? a : b, 1, .2f, .03f);
            });
            foreach (var g in l) if (g) g.gameObject.SetActive(false); s.Sound("boom", mid); s.Ring(mid, .9f, Light, .5f, Vector3.back); s.Sparks(mid, Light, 45, 1.2f); s.Go(Later(s, .6f, s.Open(v, .5f, 0))); yield return Emerge(s, k, mid + Up * -.2f, .5f);
        }
        /// <summary>The monster appears somewhere else, small, and from there goes to its place.</summary>
        static IEnumerator Emerge(Stage s, FieldCard k, Vector3 from, float scale)
        {
            var home = k.transform.position; var p = s.W(from); k.transform.position = p; k.transform.localScale = Vector3.one * scale; s.Go(k.Settle()); while (!k.Settled) yield return null;
            s.Sound("whoosh", from); yield return s.Over(.4f, t => { if (!k || k.dying) return; float e = Stage.Ease(t); k.transform.position = Vector3.Lerp(p, home, e) + Up * Mathf.Sin(t * 3.14f) * .2f * s.U; k.transform.localScale = Vector3.one * Mathf.Lerp(scale, 1, e); }); s.Dust(s.Foot(k), .3f); s.Sound("place", s.Foot(k));
        }
        /// <summary>A blow glances off somebody under protection.</summary>
        public static void Blessed(Vector3 p, FieldCard k, float unit, Vector3 dir) { Sfx.Play("holy", p); Sfx.Play("shield", p); for (int i = 0; i < 3; i++) Fx.Ring(p, (.6f + i * .4f) * unit, Light, .4f + i * .12f, dir); Fx.Burst(p, Light, 40, .8f * unit, .04f * unit, .1f * unit); if (k) k.StartCoroutine(k.Pulse(Light, .9f)); }
        static IEnumerator Ritual(Stage s, FieldCard k)
        {
            var at = s.Foot(k); s.Dim(.55f); s.Sound("ghost", at); var r = s.Flat(Sheet.Circle, at, .62f, Hex("6fb8ff", 1.5f), Violet, new Vector4(6, .6f, 0, 0)); s.Go(s.Open(r, .9f)); for (int i = 0; i < 7; i++) { var c = s.Part("kerze", at + On(i * .8976f, .62f), .3f); s.Go(s.Rise(c, .3f)); yield return s.Wait(.09f); }
            var l = s.Pillar(at, .4f, 1.9f, Hex("6fb8ff", 1.3f), 1.2f); yield return s.Open(l, .3f); s.Go(k.Settle()); yield return s.Wait(.8f); yield return s.Open(l, .5f, 0); while (!k.Settled) yield return null;
        }
        static IEnumerator Tribute(Stage s, FieldCard k)
        {
            var at = s.Foot(k); s.Sound("boom", at); var c = CardFace.AttrColor(k.Def.attr) * 1.5f; var r = s.Flat(Sheet.Crack, at, .7f, c, Black, new Vector4(at.x * 9, 0, 0, 0)); k.rise = true; s.Go(s.Open(r, .4f)); s.Dust(at, .35f); var l = s.Pillar(at, .3f, 1.3f, c, 1.3f); yield return s.Open(l, .25f); s.Go(k.Settle()); yield return s.Wait(.5f); s.Go(s.Open(l, .5f, 0)); while (!k.Settled) yield return null; yield return s.Open(r, .4f, 0);
        }
        /// <summary>Flip summon: the card goes over, light breaks out from under it and dust flies to both sides.</summary>
        static IEnumerator Flipped(Stage s, FieldCard k)
        {
            var at = s.Foot(k); var c = CardFace.AttrColor(k.Def.attr) * 1.5f; s.Go(k.Settle()); var l = s.Pillar(at, .24f, .5f, c, 1.4f); yield return s.Wait(.12f); yield return s.Open(l, .3f); s.Dust(at, .4f); s.Ring(at + Up * .03f, .8f, c, .45f); s.Go(s.Open(l, .45f, 0)); while (!k.Settled) yield return null;
        }

        // ------------------------------------------------------------------ elements: how a monster (or a card without its own show) hits something
        /// <summary>A shot from the card to a place and what is left of the thing there.</summary>
        static IEnumerator Shoot(Stage s, Vector3 from, Vector3 to, string attr)
        {
            var c = Element(attr); switch ((attr ?? "").ToUpperInvariant())
            {
                case "LIGHT": { var p = s.Pillar(V(to.x, 0, to.z), .16f, 2f, Light, .7f); s.Sound("holy", to); yield return s.Open(p, .16f); s.Ring(V(to.x, .03f, to.z), .5f, Light, .4f); s.Go(s.Shut(p, .25f, .4f)); break; }
                case "FIRE": { var f = s.Part("flamme", from, .2f, Quaternion.LookRotation(Vector3.Cross(Vector3.right, to - from), from - to)); s.Sound("fire", from); s.Always(dt => { if (f.Alive && f.Dissolve < .5f) s.Sparks(f.t.localPosition, Fire, 1, .15f, .05f); }); yield return s.Fly(f.t, to, .12f, .32f); f.Dissolve = 1; s.Sparks(to, Fire, 35, 1, .05f); s.Sound("boom", to); break; }
                case "WATER": { for (int i = 0; i < 4; i++) { var e = s.Part("kristall", from + UnityEngine.Random.insideUnitSphere * .08f, .16f, Quaternion.FromToRotation(Up, to - from), Hex("bfe9ff")); s.Go(s.Fly(e.t, to + UnityEngine.Random.insideUnitSphere * .06f, 0, .3f, default, .8f)); s.After(.3f, () => e.Dissolve = 1); yield return s.Wait(.05f); } s.Sound("ice", to); yield return s.Wait(.26f); break; }
                case "WIND": { var w = s.Tornado(V(from.x, 0, from.z), .7f, .4f, Hex("d8ffe9", 1.1f), Hex("6fd6a5"), 1.6f); s.Go(s.Open(w, .15f)); s.Sound("wind", from); yield return s.Fly(w.t, V(to.x, 0, to.z), 0, .4f); s.Go(s.Shut(w, .7f, .4f)); break; }
                case "EARTH": { int n = 5; for (int i = 1; i <= n; i++) { var p = Vector3.Lerp(from, to, i / (float)n); p.y = 0; var r = s.Part("felsnadel", p, i == n ? .5f : .26f, Rnd(0, 360)); s.Go(s.Rise(r, .2f, 1)); s.Sound("rock", p); yield return s.Wait(.06f); } break; }
                default: { var b = s.Round(Sheet.Vortex, from, .13f, Vector3.back, Violet, Black, new Vector4(2, 6, .4f, 0), 1); b.Turn(s.ToEye(from) * Quaternion.Euler(-90, 0, 0)); s.Sound("dark", from); yield return s.Fly(b.t, to, .1f, .36f, default, 1.7f); s.Go(s.Shut(b, .25f, .35f)); s.Sparks(to, Violet, 25, .8f); break; }
            }
        }
        static Color Element(string attr) { switch ((attr ?? "").ToUpperInvariant()) { case "LIGHT": return Light; case "FIRE": return Fire; case "WATER": return Ice; case "WIND": return Hex("bfffe0", 1.3f); case "EARTH": return Sand * 1.2f; default: return Violet; } }
        static IEnumerator Struck(Stage s, FieldCard k, string attr)
        {
            var p = s.Foot(k); switch ((attr ?? "").ToUpperInvariant()) { case "LIGHT": return s.Shatter(k, Light); case "FIRE": return s.Burn(k, Fire); case "WATER": return s.Freeze(k); case "WIND": return s.Whirl(k, p, 1.2f, 1.1f, Hex("bfffe0", 1.4f)); case "EARTH": return s.Shatter(k, Sand * 1.3f, "stein1"); default: return s.Suck(k, p + Up * .35f, 1.2f, .8f); }
        }
        /// <summary>The usual attack of an effect: a shot at each target, then the target goes. Without targets everything trembles first.</summary>
        static Show Hit(string attr) => new Show
        {
            open = s => HitOpen(s, attr), leave = (s, k) => Struck(s, k, attr), gap = .2f
        };
        static IEnumerator HitOpen(Stage s, string attr)
        {
            var from = s.Card ? s.Chest(s.Card) : s.Home + Up * .45f; var l = s.Targets.ToList(); if (l.Count == 0) { var c = Element(attr); s.Sound("magic", from); s.Ring(V(from.x, .03f, from.z), 1.3f, c, .7f); s.Sparks(from, c, 30, 1f); yield return s.Wait(.35f); yield break; }
            foreach (var k in l) { s.Go(Shoot(s, from, s.Chest(k), attr)); yield return s.Wait(.14f); } yield return s.Wait(.3f);
        }

        // ------------------------------------------------------------------ no show of its own: look at what the card does
        static Show Fitting(CardDef d, int effect)
        {
            if (d.IsSpell && d.Is(Sub.Field)) return Land(d); var sc = Library.Pool.ScriptOf(d); var e = effect >= 0 && effect < sc.effects.Count ? sc.effects[effect] : sc.effects.FirstOrDefault(x => x.kind == EKind.Card) ?? sc.effects.FirstOrDefault(); if (e == null) return d.Is(Sub.Continuous) ? new Show { hold = Glimmer } : Plain;
            var steps = Flat(e.steps).ToList(); bool Has(params Op[] o) => steps.Any(x => o.Contains(x.op)); string attr = d.IsMonster ? d.attr : d.IsTrap ? "DARK" : "LIGHT"; string name = d.name.ToLowerInvariant(); bool foe = steps.Any(x => x.sel?.f != null && x.sel.f.who == Who.Opp) || e.targets.Any(t => t.who == Who.Opp);
            if (Regexes(name, "fire|flame|burn|volcan|blaze|inferno|hell")) attr = "FIRE"; else if (Regexes(name, "ice|frost|cold|water|sea|tidal|aqua|snow")) attr = "WATER"; else if (Regexes(name, "wind|storm|tornado|hurricane|feather|wing")) attr = "WIND"; else if (Regexes(name, "rock|stone|earth|ground|quake|iron|metal")) attr = "EARTH"; else if (Regexes(name, "dark|shadow|evil|curse|death|demon|doom")) attr = "DARK"; else if (Regexes(name, "light|holy|solar|sun|star")) attr = "LIGHT";
            Show a;
            if (Has(Op.NegateActivation, Op.NegateEffect)) a = new Show { open = s => Deny(s, Element(attr)), leave = (s, k) => s.Shatter(k, Element(attr)) };
            else if (Has(Op.Destroy, Op.Banish, Op.ToGrave) && (e.targets.Count > 0 || steps.Any(x => x.sel?.f != null && (x.sel.f.loc & Loc.Field) != 0))) a = Hit(attr);
            else if (Has(Op.ToHand, Op.ToDeck, Op.ToDeckTop, Op.ToDeckBottom) && steps.Any(x => x.sel?.kind == SelKind.Targets) && e.targets.Any(t => (t.loc & Loc.Grave) == 0)) a = new Show { open = s => HitOpen(s, "WIND"), leave = (s, k) => ToHand(s, k) };
            else if (Has(Op.Control)) a = Strings("spielkreuz", Hex("e0c9ff", 1.2f));
            else if (Has(Op.Token)) a = new Show { open = s => Poof(s, .5f) };
            else if (Has(Op.FusionSummon)) a = new Show { arrive = Fusion }; else if (Has(Op.RitualSummon)) a = new Show { arrive = Ritual };
            else if (Has(Op.Summon)) { bool grave = steps.Any(x => x.op == Op.Summon && x.sel?.f != null && (x.sel.f.loc & Loc.Grave) != 0) || e.targets.Any(t => (t.loc & Loc.Grave) != 0); a = grave ? new Show { open = s => Fog(s), arrive = FromGrave } : new Show { arrive = (s, k) => FromCircle(s, k, Element(attr)) }; }
            else if (Has(Op.Draw)) a = new Show { open = s => Fountain(s, Element(attr)), draw = true };
            else if (Has(Op.Damage)) a = new Show { open = s => Strike(s, attr) };
            else if (Has(Op.Heal)) a = new Show { open = Healing };
            else if (Has(Op.Atk, Op.SetAtk, Op.DoubleAtk)) a = new Show { open = s => Boost(s, Element(attr)) }; else if (Has(Op.HalfAtk, Op.Def, Op.FaceDown, Op.ToDef, Op.PosChange, Op.ToAtk)) a = new Show { open = s => Rings(s, Element(attr)) };
            else if (Has(Op.ToHand)) a = new Show { open = s => Search(s, Element(attr)) }; else if (Has(Op.Discard, Op.DiscardRandom, Op.DiscardHand, Op.LookHand)) a = new Show { open = s => AtHand(s, "virus", Violet) };
            else if (Has(Op.NegateAttack)) a = new Show { open = s => s.view.Attacker ? Whirl(s) : Cover(s, Sky) };
            else if (Has(Op.ShieldAll, Op.NoDamageThisTurn, Op.EndBattle, Op.SkipBattle)) a = new Show { open = s => Cover(s, Sky) };
            else a = new Show { open = s => Rings(s, Element(attr)) };
            if (d.IsTrap && d.Is(Sub.Continuous) || d.IsSpell && d.Is(Sub.Continuous)) a.hold = Glimmer; else if (d.Is(Sub.Equip) && d.IsSpell) a.hold = (s, fresh) => Worn(s, "kristall", Element(attr)); return a;
        }
        static bool Regexes(string s, string p) => System.Text.RegularExpressions.Regex.IsMatch(s, "\\b(" + p + ")");
        static IEnumerable<Step> Flat(List<Step> l) { if (l == null) yield break; foreach (var x in l) { yield return x; if (x.branches != null) foreach (var b in x.branches) foreach (var y in Flat(b)) yield return y; foreach (var y in Flat(x.later)) yield return y; } }
    }
}
