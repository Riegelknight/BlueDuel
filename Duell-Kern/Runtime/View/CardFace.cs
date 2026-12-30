using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Duell
{
    /// <summary>
    /// Builds the face of a card from its picture and its data: frame colour by kind, name, attribute, stars, picture,
    /// type line, text, ATK/DEF. The result is one texture per card, so a card in the world is a single quad.
    /// </summary>
    public static class CardFace
    {
        public const int W = 512, H = 744;
        class Item { public RenderTexture rt; public bool art, asked; public float used; }
        static readonly Dictionary<int, Item> items = new Dictionary<int, Item>();
        const int Keep = 110, BackId = int.MinValue;

        /// <summary>This face has been drawn already.</summary>
        public static bool Has(int id) => items.TryGetValue(id == 0 ? BackId : id, out var it) && it.asked && it.rt.IsCreated();
        /// <summary>The texture is ready at once; the picture is added as soon as it is loaded.</summary>
        public static Texture Get(int id)
        {
            if (!items.TryGetValue(id, out var it))
            {
                Trim();
                items[id] = it = new Item { rt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = false, anisoLevel = 8, mipMapBias = -.4f, filterMode = FilterMode.Trilinear, name = "Card " + id } };
                it.rt.Create();
            }
            it.used = Time.realtimeSinceStartup;
            if (!it.rt.IsCreated()) { it.rt.Create(); it.art = it.asked = false; }
            if (!it.asked)
            {
                it.asked = true;
                Bake(id, it.rt, null);
                if (Runner.I) Runner.I.StartCoroutine(Library.Art(id == BackId ? "rueckseite" : Library.ArtName(id), tex =>
                {
                    if (!tex) return;
                    if (items.TryGetValue(id, out var now) && now == it && it.rt) { Bake(id, it.rt, tex); it.art = true; }
                    Object.Destroy(tex);
                }));
            }
            return it.rt;
        }
        static readonly List<(int id, RenderTexture rt)> big = new List<(int, RenderTexture)>();
        /// <summary>The same card at double size for reading: long texts get more room, the picture then shows a wide part of the art.</summary>
        public static Texture Big(int id)
        {
            int at = big.FindIndex(b => b.id == id && b.rt && b.rt.IsCreated()); if (at >= 0) { var b = big[at]; big.RemoveAt(at); big.Add(b); return b.rt; }
            RenderTexture rt = null; if (big.Count >= 9) { rt = big[0].rt; big.RemoveAt(0); } if (!rt) rt = new RenderTexture(W * 2, H * 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = false, anisoLevel = 8, mipMapBias = -.4f, filterMode = FilterMode.Trilinear, name = "Karte gross" };
            if (!rt.IsCreated()) rt.Create(); big.Add((id, rt)); Bake(id, rt, null);
            if (Runner.I) Runner.I.StartCoroutine(Library.Art(Library.ArtName(id), tex => { if (!tex) return; if (rt && big.Any(b => b.id == id && b.rt == rt)) Bake(id, rt, tex); Object.Destroy(tex); }));
            return rt;
        }
        /// <summary>Own design; a file "rueckseite.jpg" beside the card pictures replaces it.</summary>
        public static Texture Back => Get(BackId);
        /// <summary>After a language change or new files: every face is drawn again.</summary>
        public static void Forget() { foreach (var o in own.Values) if (o) Object.Destroy(o); own.Clear(); foreach (var i in items.Values) i.asked = i.art = false; foreach (var b in big) if (b.rt) { b.rt.Release(); Object.Destroy(b.rt); } big.Clear(); foreach (var c in CardObj.All) c.Refresh(); }
        static void Trim()
        {
            if (items.Count < Keep) return;
            var shown = new HashSet<Texture>(CardObj.All.Select(c => c.Shown));
            foreach (var k in items.Where(k => !shown.Contains(k.Value.rt) && k.Key != BackId).OrderBy(k => k.Value.used).Take(20).ToList()) { k.Value.rt.Release(); Object.Destroy(k.Value.rt); items.Remove(k.Key); }
        }

        public static Color FrameColor(CardDef d)
        {
            if (d == null) return Look.Slate;
            switch (d.frame)
            {
                case "spell": return Look.Hex("#1B8A70"); case "trap": return Look.Hex("#A8437A"); case "fusion": return Look.Hex("#8A63B5"); case "synchro": return Look.Hex("#D9DBDE"); case "ritual": return Look.Hex("#6F96C8"); case "token": return Look.Hex("#8E959C"); case "normal": return Look.Hex("#D2AE5C"); default: return Look.Hex("#C4784A");
            }
        }
        /// <summary>Two kinds of cards show on their right half what they are besides: a quick-play spell the colour of the traps, a tuner white. Null = one colour.</summary>
        public static Color? Second(CardDef d) => d == null ? (Color?)null : d.IsSpell && d.Is(Sub.Quick) ? Look.Hex("#A8437A") : d.IsMonster && d.Is(Sub.Tuner) && d.frame != "synchro" ? Look.Hex("#ECEEF1") : (Color?)null;
        static Texture2D half;
        /// <summary>Nothing on the left, everything on the right, in the middle a soft passage.</summary>
        static Texture2D Half()
        {
            if (half) return half; half = new Texture2D(256, 1, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, name = "Haelfte" }; var p = new Color[256]; for (int i = 0; i < 256; i++) p[i] = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.36f, .64f, i / 255f))); half.SetPixels(p); half.Apply(false, true); return half;
        }
        public static Color AttrColor(string a)
        {
            switch (a) { case "LIGHT": return Look.Hex("#D9B83C"); case "DARK": return Look.Hex("#5E3F8C"); case "EARTH": return Look.Hex("#7A5B3A"); case "WATER": return Look.Hex("#2F6FC2"); case "FIRE": return Look.Hex("#C93A2B"); case "WIND": return Look.Hex("#3D9A57"); default: return Look.Hex("#B8902F"); }
        }

        // ------------------------------------------------------------------ drawing
        static Material flat; static Mesh quad, star; static Transform texts; static readonly List<TextMeshPro> pool = new List<TextMeshPro>(); static int used; static MaterialPropertyBlock block;
        static CommandBuffer cmd;
        static void Quad(float x, float y, float w, float h, Color c, Texture t = null, Mesh m = null)
        {
            block.SetTexture("_MainTex", t ? t : Texture2D.whiteTexture); block.SetColor("_Color", c);
            cmd.DrawMesh(m ? m : quad, Matrix4x4.TRS(new Vector3(x + w / 2, y + h / 2, 0), Quaternion.identity, new Vector3(w, h, 1)), flat, 0, 0, block);
        }
        static void Text(float x, float y, float w, float h, float size, string s, Color c, TextAlignmentOptions al, FontStyles st = FontStyles.Normal, bool wrap = false)
        {
            if (string.IsNullOrEmpty(s)) return;
            if (!texts) { texts = new GameObject("CardTexts").transform; texts.localScale = Vector3.one * 10; pool.Clear(); if (Application.isPlaying) Object.DontDestroyOnLoad(texts.gameObject); }
            if (used == pool.Count) { var g = new GameObject("t"); g.transform.SetParent(texts, false); var n = g.AddComponent<TextMeshPro>(); n.renderer.enabled = false; pool.Add(n); }
            var t = pool[used++];
            t.rectTransform.sizeDelta = new Vector2(w, h) / 10f; t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = size * .28f;     // 1 unit = 10 pixels; the parent has the same size, the edges of the letters are worked out from it
            Look.Wrap(t, wrap); t.overflowMode = TextOverflowModes.Truncate; t.alignment = al; t.fontStyle = st; t.color = c; t.text = s; t.lineSpacing = wrap ? -12 : 0;
            t.extraPadding = size < 40; t.ForceMeshUpdate(true, true);
            var at = Matrix4x4.TRS(new Vector3(x + w / 2, y + h / 2, 0), Quaternion.identity, Vector3.one * 10f);
            if (t.mesh) cmd.DrawMesh(t.mesh, at, size < 40 ? Firm(t.fontSharedMaterial) : t.fontSharedMaterial, 0, 0);
            foreach (var sub in t.GetComponentsInChildren<TMP_SubMesh>()) { sub.renderer.enabled = false; if (sub.mesh && sub.mesh.vertexCount > 0) cmd.DrawMesh(sub.mesh, at, sub.sharedMaterial, 0, 0); }
        }
        static readonly Dictionary<Material, Material> firm = new Dictionary<Material, Material>();
        /// <summary>Small letters a little stronger: thin strokes are the first thing that gets lost on the way to the eye.</summary>
        static Material Firm(Material m) { if (!m) return m; if (firm.TryGetValue(m, out var f) && f) return f; f = new Material(m) { name = m.name + " kraeftig" }; f.SetFloat("_FaceDilate", .09f); f.SetFloat("_Sharpness", .25f); return firm[m] = f; }
        static void Prepare()
        {
            if (flat) return;
            flat = new Material(Shader.Find("Duell/Bake")); block = new MaterialPropertyBlock(); cmd = new CommandBuffer { name = "Karte" };
            quad = new Mesh { name = "BakeQuad" };
            quad.SetVertices(new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f) }); quad.SetUVs(0, new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }); quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            wide = new Mesh { name = "Ausschnitt" }; wide.SetVertices(quad.vertices); wide.SetUVs(0, quad.uv); wide.SetTriangles(quad.triangles, 0);
            disc = new Mesh { name = "Scheibe" }; var dv = new List<Vector3> { Vector3.zero }; var dt = new List<int>(); for (int i = 0; i < 40; i++) { float a = i * Mathf.PI / 20; dv.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * .5f); dt.Add(0); dt.Add(i + 1); dt.Add((i + 1) % 40 + 1); } disc.SetVertices(dv); disc.SetUVs(0, dv.Select(p => new Vector2(.5f, .5f)).ToList()); disc.SetTriangles(dt, 0); Symbols();
            star = new Mesh { name = "Star" }; var v = new List<Vector3> { Vector3.zero }; var tri = new List<int>();
            for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2 + i * Mathf.PI / 5, r = i % 2 == 0 ? .5f : .22f; v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r)); tri.Add(0); tri.Add(i + 1); tri.Add((i + 1) % 10 + 1); }
            star.SetVertices(v); star.SetUVs(0, v.Select(p => new Vector2(p.x + .5f, p.y + .5f)).ToList()); star.SetTriangles(tri, 0);
        }

        static Mesh disc, wide; static readonly Dictionary<Sub, Mesh> symbol = new Dictionary<Sub, Mesh>(); static readonly Dictionary<string, Mesh> badge = new Dictionary<string, Mesh>();
        /// <summary>The small signs behind the kind of a spell or trap, drawn as shapes: no font has them.</summary>
        static void Symbols()
        {
            symbol.Clear(); badge.Clear(); Mesh Make(string n, List<Vector2> v, List<int> t) { var m = new Mesh { name = n }; m.SetVertices(v.Select(p => (Vector3)p).ToList()); m.SetUVs(0, v.Select(p => new Vector2(.5f, .5f)).ToList()); m.SetTriangles(t, 0); return m; }
            void Add(Sub s, List<Vector2> v, List<int> t) => symbol[s] = Make(s.ToString(), v, t);
            void Tri(List<Vector2> v, List<int> t, params float[] p) { for (int i = 0; i < p.Length; i += 2) { t.Add(v.Count); v.Add(new Vector2(p[i], p[i + 1])); } }
            void Band(List<Vector2> v, List<int> t, List<Vector2> path, float width)
            {
                int o = v.Count; for (int i = 0; i < path.Count; i++) { var d = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized; var n = new Vector2(-d.y, d.x) * width / 2; v.Add(path[i] + n); v.Add(path[i] - n); }
                for (int i = 0; i + 1 < path.Count; i++) { int k = o + i * 2; t.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 }); }
            }
            List<Vector2> vs; List<int> ts; void New() { vs = new List<Vector2>(); ts = new List<int>(); }
            // counter: an arrow that turns back
            New(); Band(vs, ts, Enumerable.Range(0, 25).Select(i => Mathf.Lerp(-150, 95, i / 24f) * Mathf.Deg2Rad).Select(a => new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * .32f).ToList(), .15f); Tri(vs, ts, .0f, .56f, -.02f, .08f, -.36f, .30f); Add(Sub.Counter, vs, ts);
            // continuous: the lying eight
            New(); Band(vs, ts, Enumerable.Range(0, 49).Select(i => i / 48f * Mathf.PI * 2).Select(a => new Vector2(Mathf.Cos(a), Mathf.Sin(a) * Mathf.Cos(a) * 1.15f) * .44f / (1 + Mathf.Sin(a) * Mathf.Sin(a) * .8f)).ToList(), .12f); Add(Sub.Continuous, vs, ts);
            New(); Tri(vs, ts, -.12f, -.45f, -.12f, .45f, .12f, .45f, -.12f, -.45f, .12f, .45f, .12f, -.45f, -.45f, -.12f, -.45f, .12f, .45f, .12f, -.45f, -.12f, .45f, .12f, .45f, -.12f); Add(Sub.Equip, vs, ts);
            // field: compass
            New(); for (int i = 0; i < 8; i++) { float a = i * 45 * Mathf.Deg2Rad, r = i % 2 == 0 ? .5f : .34f, w = .11f; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var n = new Vector2(-d.y, d.x) * w; Tri(vs, ts, d.x * r, d.y * r, n.x, n.y, -n.x, -n.y); } Add(Sub.Field, vs, ts);
            // quick-play: lightning
            New(); Tri(vs, ts, .16f, .5f, -.30f, -.06f, .06f, -.06f, -.16f, -.5f, .30f, .06f, -.06f, .06f); Add(Sub.Quick, vs, ts);
            // ritual: flame
            New(); var edge = Enumerable.Range(0, 24).Select(i => i / 24f * Mathf.PI * 2).Select(a => { float up = Mathf.Max(0, Mathf.Sin(a)); return new Vector2(Mathf.Cos(a) * .32f * (1 - up * .55f) + up * up * .07f, Mathf.Sin(a) * (Mathf.Sin(a) > 0 ? .66f * up : .34f) - .12f); }).ToList(); for (int i = 0; i < 24; i++) { var p = edge[i]; var q = edge[(i + 1) % 24]; Tri(vs, ts, 0, -.12f, p.x, p.y, q.x, q.y); } Add(Sub.Ritual, vs, ts); badge["FIRE"] = symbol[Sub.Ritual];
            // attributes: moon, sun, mountains, drop, flame, wind; spell and trap: a cut stone and a pit
            Vector2 On(float deg, float r) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * r;
            New(); for (int i = 0; i < 24; i++) { Vector2 Out(int k) => On(50 + k * 260f / 24, .48f); Vector2 In(int k) { float s = k / 24f; var a = On(50, .48f); var b = On(310, .48f); var m = (a + b) / 2; return m + (a - m) * Mathf.Cos(s * Mathf.PI) + new Vector2(-.36f, 0) * Mathf.Sin(s * Mathf.PI); } Vector2 p = Out(i), q = Out(i + 1), u = In(i), w = In(i + 1); Tri(vs, ts, p.x, p.y, q.x, q.y, u.x, u.y, q.x, q.y, w.x, w.y, u.x, u.y); } badge["DARK"] = Make("Mond", vs, ts);
            New(); for (int i = 0; i < 24; i++) { Vector2 p = On(i * 15, .24f), q = On(i * 15 + 15, .24f); Tri(vs, ts, 0, 0, p.x, p.y, q.x, q.y); } for (int i = 0; i < 8; i++) { Vector2 p = On(i * 45 - 11, .30f), q = On(i * 45 + 11, .30f), u = On(i * 45, .5f); Tri(vs, ts, p.x, p.y, q.x, q.y, u.x, u.y); } badge["LIGHT"] = Make("Sonne", vs, ts);
            New(); Tri(vs, ts, -.5f, -.32f, -.12f, .36f, .22f, -.32f, .08f, -.32f, .28f, .12f, .5f, -.32f, .08f, -.32f, .02f, -.02f, .28f, .12f); badge["EARTH"] = Make("Berge", vs, ts);
            New(); for (int i = 0; i < 24; i++) { Vector2 P(int k) { float a = k * 15; var c = On(a, .32f) + new Vector2(0, -.14f); if (a > 20 && a < 160) c = Vector2.Lerp(c, new Vector2(0, .5f), 1 - Mathf.Abs(a - 90) / 70); return c; } Vector2 p = P(i), q = P(i + 1); Tri(vs, ts, 0, -.14f, p.x, p.y, q.x, q.y); } badge["WATER"] = Make("Tropfen", vs, ts);
            New(); foreach (var (y, x0, x1) in new[] { (.24f, -.42f, .30f), (0f, -.5f, .42f), (-.24f, -.34f, .34f) }) Band(vs, ts, Enumerable.Range(0, 17).Select(i => new Vector2(Mathf.Lerp(x0, x1, i / 16f), y + Mathf.Sin(i / 16f * Mathf.PI * 2) * .07f)).ToList(), .11f); badge["WIND"] = Make("Wind", vs, ts);
            New(); Tri(vs, ts, 0, .5f, .4f, .05f, -.4f, .05f, -.4f, -.03f, .4f, -.03f, 0, -.5f); badge["SPELL"] = Make("Stein", vs, ts);
            New(); Tri(vs, ts, -.46f, .36f, .46f, .36f, 0, -.44f); badge["TRAP"] = Make("Grube", vs, ts);
        }
        public static Mesh Symbol(CardDef d) { if (d == null || d.IsMonster) return null; foreach (var s in symbol) if (d.Is(s.Key)) return s.Value; return null; }

        public static void Bake(int id, RenderTexture rt, Texture art)
        {
            Prepare(); used = 0; cmd.Clear();
            cmd.DisableShaderKeyword("STEREO_MULTIVIEW_ON"); cmd.DisableShaderKeyword("STEREO_INSTANCING_ON");
            cmd.SetRenderTarget(rt); cmd.ClearRenderTarget(true, true, Look.Ink);
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0, W, 0, H, -10, 10));
            cmd.SetGlobalVector("_ScreenParams", new Vector4(rt.width, rt.height, 1f + 1f / rt.width, 1f + 1f / rt.height));
            if (id == BackId) DrawBack(art); else DrawFront(Library.Get(id), art, rt.width > W);
            cmd.GenerateMips(rt);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        static void DrawBack(Texture art)
        {
            if (art) { Quad(0, 0, W, H, Color.white, art); return; }
            // light brown border, a brown whirl that gets darker towards the middle, there a black oval
            Color rim = Look.Hex("#C08A4E"), light = Look.Hex("#B5702F"), deep = Look.Hex("#4A2310"); Quad(0, 0, W, H, Look.Hex("#8A5A2C")); Quad(6, 6, W - 12, H - 12, rim); Quad(34, 34, W - 68, H - 68, Look.Hex("#3A1A0C")); float iw = W - 80, ih = H - 80; Quad(40, 40, iw, ih, deep);
            const int arms = 5, steps = 46; for (int k = 0; k < steps; k++) for (int a = 0; a < arms; a++)
            {
                float t = k / (steps - 1f), r = Mathf.Lerp(1.02f, .4f, t), w = a * 6.2832f / arms + t * 3.4f, x = W / 2f + Mathf.Cos(w) * r * iw * .43f, y = H / 2f + Mathf.Sin(w) * r * ih * .43f, s = Mathf.Lerp(104, 46, t); if (x - s / 2 < 40) x = 40 + s / 2; if (x + s / 2 > W - 40) x = W - 40 - s / 2; if (y - s / 2 < 40) y = 40 + s / 2; if (y + s / 2 > H - 40) y = H - 40 - s / 2;
                Quad(x - s / 2, y - s / 2, s, s, Color.Lerp(light, Look.Hex("#7A3E18"), Mathf.Abs(Mathf.Sin(t * 9 + a)) * .6f + t * .3f), null, disc);
            }
            void Oval(float w, float h, Color c) => Quad((W - w) / 2, (H - h) / 2, w, h, c, null, disc); Oval(236, 344, Look.Hex("#D9A25E")); Oval(222, 330, Look.Hex("#5A2C12")); Oval(206, 314, Look.Hex("#070404")); Oval(150, 240, Look.Hex("#120A08"));
        }

        // ------------------------------------------------------------------ the player's own template pictures
        static readonly Dictionary<string, Texture2D> own = new Dictionary<string, Texture2D>(); static Dictionary<string, Rect> places;
        /// <summary>A picture beside the card pictures: rahmen-effect, zeichen-dark, symbol-counter, stern ... (jpg or png). Null when there is none.</summary>
        static Texture2D Own(string name)
        {
            if (own.TryGetValue(name, out var t)) return t;
            var f = Library.ArtFile(name);
            if (f != null) { t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, name = name }; if (!t.LoadImage(File.ReadAllBytes(f))) { Debug.LogWarning("[Duell] Vorlage unlesbar: " + f); Object.DestroyImmediate(t); t = null; } }
            return own[name] = t;
        }
        /// <summary>Place on an own frame in pixels, from Resources/Kartenvorlage.txt.</summary>
        static Rect Place(string what)
        {
            if (places == null)
            {
                places = new Dictionary<string, Rect>(); var inv = System.Globalization.CultureInfo.InvariantCulture;
                foreach (var line in Resources.Load<TextAsset>("Kartenvorlage").text.Split('\n'))
                {
                    var c = line.Split(new[] { ' ', '\t', '\r' }, System.StringSplitOptions.RemoveEmptyEntries); if (c.Length < 5 || c[0].StartsWith("#")) continue;
                    var n = c.Skip(1).Take(4).Select(x => float.Parse(x, inv) / 100).ToArray(); places[c[0]] = new Rect(n[0] * W, (1 - n[1] - n[3]) * H, n[2] * W, n[3] * H);
                }
            }
            return places[what];
        }
        static void DrawOwn(CardDef d, Texture art, Texture2D frame)
        {
            var ink = new Color(.05f, .05f, .06f); bool de = Txt.German; var p = Place("bild"); bool window = frame.GetPixelBilinear(p.center.x / W, p.center.y / H).a < .5f;
            void Picture() { Quad(p.x, p.y, p.width, p.height, art ? Color.white : AttrColor(d.attr), art); if (!art) Text(p.x + 20, p.y + 20, p.width - 40, p.height - 40, 60, d.NameIn(de), Color.white, TextAlignmentOptions.Center, FontStyles.Bold, true); }
            if (window) Picture(); Quad(0, 0, W, H, Color.white, frame); if (!window) Picture();
            var n = Place("name"); Text(n.x, n.y, n.width, n.height, 42, d.NameIn(de), d.IsMonster ? ink : Color.white, TextAlignmentOptions.Left, FontStyles.Bold);
            Sign(d, Place("zeichen"), FrameColor(d));
            if (d.IsMonster) { var s = Place("sterne"); int c = Mathf.Clamp(d.level, 0, 12); float step = Mathf.Min(s.height * 1.06f, s.width / Mathf.Max(1, c)); for (int i = 0; i < c; i++) Star(s.xMax - (i + 1) * step, s.y, s.height); }
            else { var a = Place("art"); Text(a.x, a.y, a.width, a.height, 26, "[ " + Txt.TypeLine(d) + " ]", ink, TextAlignmentOptions.Right, FontStyles.Bold); }
            var x = Place("text"); float top = x.yMax; if (d.IsMonster) { Text(x.x, top - 24, x.width, 24, 21, "[ " + Txt.TypeLine(d) + " ]", ink, TextAlignmentOptions.Left, FontStyles.Bold); top -= 25; }
            Text(x.x, x.y, x.width, top - x.y, 21, (de == Txt.German ? Library.Text(d) : d.TextIn(de)), ink, TextAlignmentOptions.TopLeft, d.Is(Sub.Normal) ? FontStyles.Italic : FontStyles.Normal, true);
            if (d.IsMonster) { var v = Place("werte"); Text(v.x, v.y, v.width, v.height, 24, Values(d), ink, TextAlignmentOptions.Right, FontStyles.Bold); }
        }
        static string Values(CardDef d) => $"ATK/{(d.atk < 0 ? "?" : d.atk.ToString())}   DEF/{(d.def < 0 ? "?" : d.def.ToString())}";
        /// <summary>The places in Resources/Zeichen.png, 8 in a row: the first row the balls of the attributes, then the pictograms of the types. Painted by Werkstatt~/zeichen/zeichen.py, which has the same order.</summary>
        static readonly string[] balls = { "DARK", "LIGHT", "EARTH", "WATER", "FIRE", "WIND", "DIVINE" }, kinds = { "warrior", "machine", "fiend", "spellcaster", "dragon", "fairy", "beast", "insect", "aqua", "zombie", "rock", "winged beast", "reptile", "beast-warrior", "pyro", "plant", "thunder", "fish", "dinosaur", "psychic", "sea serpent", "divine-beast" };
        static Texture2D signs; static readonly Dictionary<int, Mesh> cells = new Dictionary<int, Mesh>();
        /// <summary>The ball of the attribute and the pictogram of the type, -1 = there is none.</summary>
        public static (int ball, int kind) Badge(CardDef d) => (System.Array.IndexOf(balls, (d.attr ?? "").ToUpperInvariant()), System.Array.IndexOf(kinds, (d.type ?? "").ToLowerInvariant()) is int k && k >= 0 ? k + 8 : -1);
        static Mesh Cell(int i)
        {
            if (cells.TryGetValue(i, out var m) && m) return m; m = new Mesh { name = "Zeichen " + i }; m.SetVertices(quad.vertices); m.SetUVs(0, quad.uv.Select(p => new Vector2((i % 8 + p.x) / 8, 1 - (i / 8 + 1 - p.y) / 4)).ToList()); m.SetTriangles(quad.triangles, 0); return cells[i] = m;
        }
        /// <summary>A monster shows its attribute as a coloured ball and on it its type as a pictogram. Spell and trap show there which kind they are (counter, continuous, ...); a normal one has no sign, colour and line say it.</summary>
        static void Sign(CardDef d, Rect r, Color f)
        {
            if (d.IsMonster && Badge(d) is var (ball, kind) && ball >= 0 && kind >= 0 && (signs ? signs : signs = Resources.Load<Texture2D>("Zeichen")))
            {
                float big = Mathf.Min(r.width, r.height) * 1.12f; Quad(r.center.x - big / 2, r.center.y - big / 2, big, big, Color.white, signs, Cell(ball)); Quad(r.center.x - big / 2, r.center.y - big / 2, big, big, Color.white, signs, Cell(kind)); return;
            }
            if (!d.IsMonster) { float w = Mathf.Min(r.width, r.height) * 1.04f; Kind(d, r.center.x - w / 2, r.center.y - w / 2, w, f); return; }
            string at = d.attr; var mine = Own("zeichen-" + at.ToLowerInvariant()); if (mine) { Quad(r.x, r.y, r.width, r.height, Color.white, mine); return; }
            var ac = AttrColor(d.attr); float s = Mathf.Min(r.width, r.height), x = r.center.x - s / 2, y = r.center.y - s / 2;
            Quad(x, y, s, s, Color.Lerp(ac, Color.black, .55f), null, disc); Quad(x + s * .05f, y + s * .05f, s * .9f, s * .9f, ac, null, disc); Quad(x + s * .2f, y + s * .2f, s * .6f, s * .6f, Color.white, null, badge.TryGetValue(at.ToUpperInvariant(), out var sg) ? sg : star);
        }
        static Texture2D OwnKind(CardDef d) { foreach (var s in symbol.Keys) if (d.Is(s)) return Own("symbol-" + s.ToString().ToLowerInvariant()); return null; }
        static void Star(float x, float y, float s) { var mine = Own("stern"); if (mine) { Quad(x, y, s, s, Color.white, mine); return; } Quad(x, y, s, s, Look.Hex("#7A1F12"), null, star); Quad(x + s * .125f, y + s * .125f, s * .75f, s * .75f, Look.Hex("#FFC83D"), null, star); }
        static void Kind(CardDef d, float x, float y, float s, Color f)
        {
            var mine = OwnKind(d); if (mine) { Quad(x, y, s, s, Color.white, mine); return; } var sign = Symbol(d); if (!sign) return;
            Quad(x, y, s, s, Color.white, null, disc); Quad(x + s * .075f, y + s * .075f, s * .85f, s * .85f, Color.Lerp(f, Color.black, .45f), null, disc); Quad(x + s * .2f, y + s * .2f, s * .6f, s * .6f, Color.white, null, sign);
        }

        static void DrawFront(CardDef d, Texture art, bool read)
        {
            var f = FrameColor(d); if (d == null) { Quad(12, 12, W - 24, H - 24, f); return; }
            var mine = Own("rahmen-" + (string.IsNullOrEmpty(d.frame) ? "effect" : d.frame)); if (mine) { DrawOwn(d, art, mine); return; }
            var ink = new Color(.07f, .07f, .09f); bool de = Txt.German, light = d.frame == "synchro" || d.frame == "normal";
            // every part of the frame lies around the middle of the card, so the passage is at the same place in all of them
            var g = Second(d); void Part(float x, float y, float w, float h, Color to, float k) { Quad(x, y, w, h, Color.Lerp(f, to, k)); if (g is Color o) Quad(x, y, w, h, Color.Lerp(o, to, k), Half()); }
            Quad(0, 0, W, H, Look.Hex("#17171B")); Part(12, 12, W - 24, H - 24, Color.white, .35f); Part(16, 16, W - 32, H - 32, Color.white, 0); Part(16, 16, W - 32, 330, Color.black, .12f);
            // name and attribute
            Part(24, H - 76, W - 48, 52, Color.white, .3f); Part(26, H - 74, W - 52, 48, Color.white, light ? .1f : .04f);
            var name = d.IsMonster ? ink : Color.white;
            Text(36, H - 74, d.IsMonster || Symbol(d) || OwnKind(d) ? 376 : W - 72, 48, 40, d.NameIn(de), name, TextAlignmentOptions.Left, FontStyles.Bold);
            Sign(d, new Rect(W - 92, H - 80, 60, 60), f);
            // stars or kind of spell
            if (d.IsMonster) { int n = Mathf.Clamp(d.level, 0, 12); for (int i = 0; i < n; i++) Star(W - 40 - (i + 1) * 34, H - 116, 32); }
            else
            {
                Text(40, H - 118, W - 80, 34, 26, "[ " + Txt.TypeLine(d) + " ]", Color.white, TextAlignmentOptions.Right, FontStyles.Bold);
            }
            // picture: the same place and size on every card, only the letters get smaller for long texts
            const float a = 392; float b = a, ax = (W - a) / 2, ay = H - 124 - b; Part(ax - 6, ay - 6, a + 12, b + 12, Color.black, .55f); Part(ax - 3, ay - 3, a + 6, b + 6, Color.white, .45f);
            float cut = 1 - b / a, v0 = cut * .4f, v1 = v0 + 1 - cut; wide.SetUVs(0, new[] { new Vector2(0, v0), new Vector2(0, v1), new Vector2(1, v1), new Vector2(1, v0) }); Quad(ax, ay, a, b, art ? Color.white : AttrColor(d.attr), art, wide);
            if (!art && d.Is(Sub.Token)) { var tone = AttrColor(d.attr); Quad(ax, ay, a, b, Color.Lerp(tone, Color.black, .45f)); Quad(W / 2f - 150, ay + 62, 300, 300, tone, null, disc); Quad(W / 2f - 95, ay + 117, 190, 190, Color.white, null, badge.TryGetValue((d.attr ?? "").ToUpperInvariant(), out var sg) ? sg : star); Text(ax + 20, ay + 8, a - 40, 50, 40, "Token", Color.white, TextAlignmentOptions.Center, FontStyles.Bold); }
            else if (!art) Text(ax + 20, ay + 20, a - 40, b - 40, 60, d.NameIn(de), new Color(1, 1, 1, .85f), TextAlignmentOptions.Center, FontStyles.Bold, true);
            // text box
            float top = ay - 14; Part(28, 28, W - 56, top - 28, Color.black, .5f); Quad(31, 31, W - 62, top - 34, Look.Hex("#EFE7D6"));
            float y = top - 32;
            if (d.IsMonster) { Text(40, y - 4, W - 80, 28, 22, "[ " + Txt.TypeLine(d) + " ]", ink, TextAlignmentOptions.Left, FontStyles.Bold); y -= 6; }
            else y = top - 8;
            float low = d.IsMonster ? 62 : 36;
            Text(40, low, W - 80, y - low, read ? 32 : 28, (de == Txt.German ? Library.Text(d) : d.TextIn(de)), ink, TextAlignmentOptions.TopLeft, d.Is(Sub.Normal) ? FontStyles.Italic : FontStyles.Normal, true);
            if (d.IsMonster) { Quad(40, 60, W - 80, 2, ink); Text(200, 32, W - 242, 28, 25, $"ATK/{(d.atk < 0 ? "?" : d.atk.ToString())}   DEF/{(d.def < 0 ? "?" : d.def.ToString())}", ink, TextAlignmentOptions.Right, FontStyles.Bold); }
        }
    }

    /// <summary>Runs coroutines for the static helpers.</summary>
    public class Runner : MonoBehaviour
    {
        public static Runner I;
        void Awake() => I = this;
        public static void After(float seconds, System.Action a) { if (I) I.StartCoroutine(Wait(seconds, a)); }
        static IEnumerator Wait(float s, System.Action a) { yield return new WaitForSeconds(s); a(); }
    }
}
