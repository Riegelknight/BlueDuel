using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>A deck as a box in the air. The picture of a card is wrapped around it; the lid opens and the cards come out.</summary>
    public class DeckBox
    {
        public const float W = .07f, H = .1f, D = .036f, LidH = .024f;
        public readonly Transform root; readonly Transform lid; readonly Material wrap; readonly GameObject stack; readonly TextMeshPro title, line; Texture2D art; static Mesh lower, upper; int cover = -1; bool dead; float dissolve;

        public DeckBox(Transform parent)
        {
            root = new GameObject("Deckbox").transform; root.SetParent(parent, false); wrap = new Material(Shader.Find("Duell/Solid")); wrap.SetFloat("_Lit", .4f); wrap.SetFloat("_Grain", 45); wrap.SetFloat("_Cull", 0); wrap.SetColor("_BaseColor", Look.Slate); wrap.SetColor("_Edge", Look.Mint * 1.6f);
            if (!lower) lower = Shell(0, H - LidH, false); if (!upper) upper = Shell(H - LidH, H, true);
            Part("Unten", root, lower, Vector3.zero); lid = new GameObject("Deckel").transform; lid.SetParent(root, false); lid.localPosition = new Vector3(0, H / 2 - LidH, D / 2); Part("Oben", lid, upper, -lid.localPosition);
            stack = Look.Prim(PrimitiveType.Cube, root, new Vector3(0, -.004f, 0), new Vector3(W * .9f, H * .9f, D * .8f), Look.Hex("#D8D2C4")); stack.SetActive(false);
            title = Look.Text(root, new Vector3(0, -H / 2 - .014f, 0), new Vector2(.13f, .018f), .0125f, "", Look.Paper); title.fontStyle = FontStyles.Bold; line = Look.Text(root, new Vector3(0, -H / 2 - .029f, 0), new Vector2(.13f, .013f), .009f, "", Look.Dim);
        }
        void Part(string n, Transform p, Mesh m, Vector3 at) { var g = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(p, false); g.transform.localPosition = at; g.GetComponent<MeshFilter>().sharedMesh = m; g.GetComponent<Renderer>().sharedMaterial = wrap; }

        /// <summary>One picture runs once around left side, front and right side; the back shows it again.</summary>
        static Mesh Shell(float y0, float y1, bool top)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); float x = W / 2, z = D / 2, all = W + 2 * D, a = y0 - H / 2, b = y1 - H / 2; float V(float y) => .5f + y / all;
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 nor, float u0, float u1, float v0, float v1) { int k = v.Count; v.AddRange(new[] { p0, p1, p2, p3 }); for (int i = 0; i < 4; i++) n.Add(nor); uv.AddRange(new[] { new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0) }); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
            float s = D / all, e = 1 - s; Quad(new Vector3(-x, a, z), new Vector3(-x, b, z), new Vector3(-x, b, -z), new Vector3(-x, a, -z), Vector3.left, 0, s, V(a), V(b)); Quad(new Vector3(-x, a, -z), new Vector3(-x, b, -z), new Vector3(x, b, -z), new Vector3(x, a, -z), Vector3.back, s, e, V(a), V(b));
            Quad(new Vector3(x, a, -z), new Vector3(x, b, -z), new Vector3(x, b, z), new Vector3(x, a, z), Vector3.right, e, 1, V(a), V(b)); Quad(new Vector3(x, a, z), new Vector3(x, b, z), new Vector3(-x, b, z), new Vector3(-x, a, z), Vector3.forward, s, e, V(a), V(b));
            float c = top ? b : a; if (top) Quad(new Vector3(-x, c, -z), new Vector3(-x, c, z), new Vector3(x, c, z), new Vector3(x, c, -z), Vector3.up, s, e, V(c), V(c - D)); else Quad(new Vector3(-x, c, z), new Vector3(-x, c, -z), new Vector3(x, c, -z), new Vector3(x, c, z), Vector3.down, s, e, V(c), V(c + D));
            var m = new Mesh { name = "Deckbox" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }

        /// <summary>null = an empty place for a new deck, shown as a ghost.</summary>
        public void Set(Deck d, int slot)
        {
            bool empty = d == null || d.main.Count + d.extra.Count == 0; title.text = d != null && d.name != "" ? d.name : empty ? Txt.Of("shelf.new") : Txt.Of("deck.slot", slot + 1); line.text = empty ? "" : d.Playable ? $"{d.main.Count} + {d.extra.Count}" : $"<color=#FFC857>{d.main.Count} + {d.extra.Count}  ·  {Txt.Of("shelf.part")}</color>"; wrap.SetFloat("_Grey", empty || d.Playable ? 0 : .8f); Base = empty ? .5f : 0; Cover(empty ? 0 : d.Cover);
        }
        /// <summary>How much of the box is missing when it is at rest.</summary>
        public float Base { get; private set; }
        public void Cover(int id)
        {
            if (cover == id) return; cover = id; if (id == 0) { wrap.SetTexture("_BaseMap", null); wrap.SetColor("_BaseColor", Look.Slate); return; }
            Runner.I.StartCoroutine(Library.Art(id.ToString(), t => { if (dead || cover != id) { if (t) Object.Destroy(t); return; } if (art) Object.Destroy(art); art = t; wrap.SetTexture("_BaseMap", t); wrap.SetColor("_BaseColor", t ? Color.white : CardFace.FrameColor(Library.Get(id))); }));
        }
        public float Dissolve { get => dissolve; set { dissolve = value; wrap.SetFloat("_Dissolve", value); bool on = value < .99f; foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) if (r.sharedMaterial == wrap) r.enabled = on; } }
        public void Glow(Color c, float a) { c.a = a; wrap.SetColor("_Glow", c); }
        public void Words(float a) { title.alpha = a; line.alpha = a; }
        /// <summary>0 = closed, 1 = lid folded back.</summary>
        public void Open(float t) { lid.localRotation = Quaternion.Euler(-125 * t, 0, 0); stack.SetActive(t > .02f); }
        public void Fill(float t) { stack.transform.localScale = new Vector3(W * .9f, H * .9f, Mathf.Max(.001f, D * .8f * t)); stack.SetActive(t > .01f); }
        public Vector3 Mouth => root.TransformPoint(new Vector3(0, H / 2, 0));
        public void Dispose() { dead = true; if (art) Object.Destroy(art); Object.Destroy(wrap); if (root) Object.Destroy(root.gameObject); }
    }
}
