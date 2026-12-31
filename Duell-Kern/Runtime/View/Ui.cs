using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Duell
{
    public static class Look
    {
        public static readonly Color Ink = Hex("#0B1030"), Slate = Hex("#1D2D69"), Coral = Hex("#CF3F2E"), Mint = Hex("#5FE3D6"), Paper = Hex("#F6F0DF"), Dim = Hex("#9AA9D0"), Gold = Hex("#D9AE4C");
        /// <summary>What a key does shows in its colour: green goes on (yes, start, done), red ends something, blue is one of several choices, gold is the special one, Slate is everything beside that. Mint and Coral are no keys: they mark what can be chosen or is switched on, and what is hit.</summary>
        public static readonly Color Green = Hex("#3FBE62"), Red = Hex("#E0323C"), Blue = Hex("#2C74E0"), Amber = Hex("#FFC857");
        static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
        static Mesh hex;
        public static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.magenta;
        public static Material Mat(Color c)
        {
            if (mats.TryGetValue(c, out var m) && m) return m;
            m = new Material(Shader.Find("Duell/Solid"));
            m.SetColor("_BaseColor", c); m.SetFloat("_Lit", .45f);
            return mats[c] = m;
        }
        /// <summary>TextMesh Pro names this differently in Unity 2022 (Pico) and Unity 6 (Quest).</summary>
        public static void Wrap(TMP_Text t, bool on)
        {
#if UNITY_6000_0_OR_NEWER
            t.textWrappingMode = on ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
#else
            t.enableWordWrapping = on;
#endif
        }
        static Material deep;
        /// <summary>Background of the panels: blue that gets darker towards the bottom.</summary>
        public static Material Deep
        {
            get
            {
                if (deep) return deep; var t = new Texture2D(1, 32, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp }; for (int i = 0; i < 32; i++) t.SetPixel(0, i, Color.Lerp(Hex("#070A20"), Hex("#22357D"), Mathf.Pow(i / 31f, 1.6f))); t.Apply();
                deep = new Material(Shader.Find("Duell/Solid")); deep.SetTexture("_BaseMap", t); deep.SetFloat("_Lit", 0); return deep;
            }
        }
        static readonly Dictionary<(Vector2, float, float, float), Mesh> slabs = new Dictionary<(Vector2, float, float, float), Mesh>();
        /// <summary>Every plate and every key is one single body: a flat front with round corners and around it a slanted rim (second material). front and back: where it begins and ends in z.</summary>
        public static Renderer Slab(Transform parent, Vector2 size, float corner, float rim, float front, float back, Material face, Material edge)
        {
            var key = (size, corner, front, back); if (!slabs.TryGetValue(key, out var m) || !m)
            {
                const int n = 4; var v = new List<Vector3>(); var uv = new List<Vector2>(); var a = new List<int>(); var b = new List<int>(); int all = 4 * (n + 1); corner = Mathf.Min(corner, Mathf.Min(size.x, size.y) / 2 - .0002f);
                Vector3 P(int i, float wide, float z) { i %= all; int q = i / (n + 1); float w = (q + i % (n + 1) / (float)n) * Mathf.PI / 2; return new Vector3((q == 0 || q == 3 ? 1 : -1) * (size.x / 2 - corner) + Mathf.Cos(w) * (corner + wide), (q < 2 ? 1 : -1) * (size.y / 2 - corner) + Mathf.Sin(w) * (corner + wide), z); }
                void Tri(List<int> t, Vector3 x, Vector3 y, Vector3 z) { foreach (var p in new[] { x, y, z }) { t.Add(v.Count); v.Add(p); uv.Add(new Vector2(p.x / size.x + .5f, Mathf.Clamp01(p.y / size.y + .5f))); } }
                void Four(Vector3 p, Vector3 q, Vector3 r, Vector3 s) { Tri(b, p, q, r); Tri(b, p, r, s); }
                float mid = Mathf.Min(front + rim * .7f, back);
                for (int i = 0; i < all; i++)
                {
                    Tri(a, new Vector3(0, 0, front), P(i + 1, 0, front), P(i, 0, front)); Tri(b, new Vector3(0, 0, back), P(i, rim, back), P(i + 1, rim, back));
                    Four(P(i, 0, front), P(i + 1, 0, front), P(i + 1, rim, mid), P(i, rim, mid)); Four(P(i, rim, mid), P(i + 1, rim, mid), P(i + 1, rim, back), P(i, rim, back));
                }
                m = new Mesh { name = "Platte" }; m.SetVertices(v); m.SetUVs(0, uv); m.subMeshCount = 2; m.SetTriangles(a, 0); m.SetTriangles(b, 1); m.RecalculateNormals(); m.RecalculateBounds(); slabs[key] = m;
            }
            var g = new GameObject("Platte", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.GetComponent<MeshFilter>().sharedMesh = m; var r2 = g.GetComponent<Renderer>(); r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r2.sharedMaterials = new[] { face, edge }; return r2;
        }
        /// <summary>Writing lies this far on its plate: near enough to look printed on it, far enough not to flicker.</summary>
        public const float Print = .0004f;
        /// <summary>Card picture on the front of a key; null removes it.</summary>
        public static void Picture(PokeButton key, Texture tex, Vector2 size, float up = 0f)
        {
            if (key.picture) { key.picture.SetActive(false); if (Application.isPlaying) UnityEngine.Object.Destroy(key.picture); else UnityEngine.Object.DestroyImmediate(key.picture); }
            key.picture = null;
            if (!tex) return;
            float fit = Mathf.Min(size.x / tex.width, size.y / tex.height);
            key.picture = Prim(PrimitiveType.Quad, key.cap, new Vector3(0, up, PokeButton.Face), new Vector3(tex.width * fit, tex.height * fit, 1f), Color.white);
            key.picture.GetComponent<Renderer>().sharedMaterial = Pic(tex);
        }
        public static Material Pic(Texture tex) { if (!pictures.TryGetValue(tex, out var m) || !m) { m = new Material(Shader.Find("Duell/Solid")); m.SetFloat("_Lit", 0f); m.SetTexture("_BaseMap", tex); pictures[tex] = m; } return m; }
        static readonly Dictionary<Texture, Material> pictures = new Dictionary<Texture, Material>();
        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c)
        {
            var g = GameObject.CreatePrimitive(t);
            var col = g.GetComponent<Collider>();
            if (Application.isPlaying) UnityEngine.Object.Destroy(col); else UnityEngine.Object.DestroyImmediate(col);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return g;
        }
        /// <summary>Flat hexagonal plate, 1 across, front at -z like everything else in the UI.</summary>
        public static GameObject HexPlate(Transform parent, Vector3 pos, Vector3 scale, Color c)
        {
            if (hex == null)
            {
                var v = new List<Vector3>(); var t = new List<int>();
                Vector3 P(int i, float z) { float a = i * Mathf.PI / 3f; return new Vector3(Mathf.Cos(a) * .5f, Mathf.Sin(a) * .5f, z); }
                void Tri(Vector3 a, Vector3 b, Vector3 d) { t.Add(v.Count); v.Add(a); t.Add(v.Count); v.Add(b); t.Add(v.Count); v.Add(d); }
                for (int i = 0; i < 6; i++)
                {
                    Vector3 a = P(i, -.5f), b = P(i + 1, -.5f), a2 = P(i, .5f), b2 = P(i + 1, .5f);
                    Tri(new Vector3(0, 0, -.5f), b, a); Tri(new Vector3(0, 0, .5f), a2, b2);
                    Tri(a, b, b2); Tri(a, b2, a2);
                }
                hex = new Mesh { name = "HexPlate" };
                hex.SetVertices(v); hex.SetTriangles(t, 0); hex.RecalculateNormals(); hex.RecalculateBounds();
            }
            var g = new GameObject("Hex", typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<MeshFilter>().sharedMesh = hex;
            g.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return g;
        }
        public static TextMeshPro Text(Transform parent, Vector3 pos, Vector2 box, float height, string s, Color c, TextAlignmentOptions al = TextAlignmentOptions.Center)
        {
            var g = new GameObject("Text");
            var t = g.AddComponent<TextMeshPro>();
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            // TMP fits sizes in steps of 0.05: far too coarse at real scale, so lay out 100x larger and shrink
            g.transform.localScale = Vector3.one * 0.01f;
            t.rectTransform.sizeDelta = box * 100f;
            t.fontSizeMax = height * 1000f; t.fontSizeMin = height * 500f; t.enableAutoSizing = true;
            t.alignment = al; t.color = c; t.text = s;
            return t;
        }
    }

    /// <summary>A key. A bare hand pushes a fingertip through its front (-z) face; a controller points at it and pulls the trigger, touching it does nothing.</summary>
    public class PokeButton
    {
        public static readonly List<PokeButton> All = new List<PokeButton>();
        public readonly Transform root; /// <summary>The part that goes in when it is pressed. Whatever is printed on the key belongs here, at z = Face.</summary>
        public readonly Transform cap; const float Front = -.004f; public const float Face = Front - Look.Print;
        public readonly TextMeshPro label;
        public GameObject picture;
        /// <summary>Only to look at (the other player's device).</summary>
        public bool quiet; /// <summary>No longer there although its place still is.</summary>
        public bool dead;
        readonly Renderer plate; Material face, edge;
        readonly Vector2 size;
        readonly Action action;
        readonly Color color, rim;   // soft: round and without the golden edge, for keys that float in the air
        readonly float[] lastZ = { 1f, 1f };
        float flashUntil;
        static float blockedUntil;
        /// <summary>While a card is held between the fingers no key reacts.</summary>
        public static bool Blocked;

        public PokeButton(Transform parent, Vector3 pos, Vector2 size, string text, Color color, Action action, float textHeight = 0.016f, bool soft = false)
        {
            this.size = size; this.action = action; this.color = color;
            root = new GameObject("Key " + text).transform;
            root.SetParent(parent, false); root.localPosition = pos;
            cap = new GameObject("Kappe").transform; cap.SetParent(root, false); float small = Mathf.Min(size.x, size.y); plate = Look.Slab(cap, size, small * (soft ? .48f : .16f), Mathf.Min(.0016f, small * .08f), Front, .004f, face = Look.Mat(color), edge = Look.Mat(rim = soft ? color : Look.Gold));
            label = Look.Text(cap, new Vector3(0, 0, Face), size * 0.9f, textHeight, text, color.grayscale > 0.5f ? Look.Ink : Look.Paper);
            label.fontStyle = FontStyles.Bold; Look.Wrap(label, false);   // long card names shrink a little instead of breaking
            All.Add(this);
        }
        GameObject frame;
        /// <summary>The place is part of something else: nothing to see until the ray points at it, then a frame.</summary>
        public PokeButton Bare()
        {
            plate.enabled = false; frame = new GameObject("Rahmen"); frame.transform.SetParent(root, false); const float d = .0014f; foreach (int k in new[] { -1, 1 }) { Look.Prim(PrimitiveType.Cube, frame.transform, new Vector3(k * size.x / 2, 0, -.002f), new Vector3(d, size.y + d, d), Color.white); Look.Prim(PrimitiveType.Cube, frame.transform, new Vector3(0, k * size.y / 2, -.002f), new Vector3(size.x + d, d, d), Color.white); }
            frame.SetActive(false); return this;
        }
        void Mark(bool on) { if (frame) frame.SetActive(on); else { edge = Look.Mat(on ? Color.white : rim); plate.sharedMaterials = new[] { face, edge }; } }
        public void SetColor(Color c) { face = Look.Mat(c); plate.sharedMaterials = new[] { face, edge }; label.color = c.grayscale > 0.5f ? Look.Ink : Look.Paper; }

        static readonly Color Off = Look.Hex("#2A3044");
        /// <summary>Not possible at the moment: the key stays in its place, but looks switched off.</summary>
        public void Dull(bool on) { SetColor(on ? Off : color); if (on) label.color = new Color(.5f, .54f, .64f); }

        /// <summary>5D's: the plate that lies low before the disk, or none. Where it is, finger and ray mean its keys and never those of the disk that reaches through it.</summary>
        public static Panel Front_;
        void Poke(int finger, Vector3 tip)
        {
            var p = root.InverseTransformPoint(tip);
            bool over = Mathf.Abs(p.x) < size.x * .5f && Mathf.Abs(p.y) < size.y * .5f && p.z > -0.08f && p.z < 0.05f;
            float z = over ? p.z : 1f, was = lastZ[finger];
            lastZ[finger] = z;
            // only a move from the front to the back counts: pulling the hand out never presses
            if (!over || was > Front || z < Front || Clock.Now < blockedUntil) return;
            Press();
        }
        void Press()
        {
            if (dead) return;
            blockedUntil = Clock.Now + 0.35f;
            flashUntil = Clock.Now + 0.15f;
            Sfx.Play("tap", root.position);
            action();
        }

        /// <summary>The key the controller points at, and where the ray meets it.</summary>
        public static PokeButton Aimed { get; private set; } public static Vector3 AimedAt { get; private set; }
        /// <summary>Comes first in every frame: a trigger pull on a key belongs to this key alone.</summary>
        public static void Point(Rig rig)
        {
            var old = Aimed; Aimed = null;
            if (!Blocked && rig.Beam is Ray r)
            {
                float best = 3; bool plate = Front_ != null && Front_.Hit(r) < 3; foreach (var b in All)
                {
                    if (b.quiet || b.dead || !b.root || !b.root.gameObject.activeInHierarchy || plate && b.root.IsChildOf(Disk)) continue; var o = b.root.InverseTransformPoint(r.origin); var d = b.root.InverseTransformVector(r.direction); if (d.z < 1e-4f) continue;
                    float t = (Front - o.z) / d.z; var p = o + d * t; if (t < 0 || t > best || Mathf.Abs(p.x) > b.size.x * .5f + .002f || Mathf.Abs(p.y) > b.size.y * .5f + .002f) continue; best = t; Aimed = b; AimedAt = r.GetPoint(t);
                }
            }
            if (Aimed != old) { if (old != null && old.root) old.Mark(false); if (Aimed != null) { Aimed.Mark(true); rig.Buzz(.15f); } }
            if (Aimed == null || !rig.RightPinchDown) return; rig.UsePinch(); if (Clock.Now < blockedUntil) return; rig.Buzz(.5f, .04f); Aimed.Press();
        }

        /// <summary>Only the playing hand presses keys: while the disk is being fitted, the hand that wears it is right in front of them.</summary>
        public static bool OneHand; /// <summary>The own disk with everything on it.</summary>
        public static Transform Disk;
        public static void Tick(Rig rig, Transform armConsole)
        {
            bool before = Front_ != null && rig.RightTracked && Front_.Near(rig.RightTip);
            for (int i = All.Count - 1; i >= 0; i--)
            {
                if (i >= All.Count) continue;           // a press may rebuild the menu
                var b = All[i];
                if (!b.root) { All.RemoveAt(i); continue; }
                if (!b.root.gameObject.activeInHierarchy) { b.lastZ[0] = b.lastZ[1] = 1f; continue; }
                float push = Clock.Now < b.flashUntil ? .003f : 0f;
                b.cap.localPosition = new Vector3(0, 0, push);
                // the console sits on the left arm, so the left finger can not mean it
                if (b.quiet || Blocked || !rig.Pokes || before && b.root.IsChildOf(armConsole)) { b.lastZ[0] = b.lastZ[1] = 1f; continue; }
                if (!rig.LeftTracked || OneHand) b.lastZ[0] = 1; else if (!b.root.IsChildOf(armConsole)) b.Poke(0, rig.LeftTip);
                if (!b.root) continue; if (rig.RightTracked) b.Poke(1, rig.RightTip); else b.lastZ[1] = 1;      // a hand that comes back behind the key has not pressed it
            }
        }
    }
}
