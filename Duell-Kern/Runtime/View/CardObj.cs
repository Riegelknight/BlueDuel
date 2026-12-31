using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>One card in the world: 1 wide, 1.453 high, front towards -z like everything else that is read.</summary>
    public class CardObj
    {
        public const float Ratio = 1.453f;
        public static readonly List<CardObj> All = new List<CardObj>();
        public readonly Transform root;
        public int id { get; private set; } = -99;
        readonly Material front, back; readonly Renderer body; readonly GameObject rim; readonly Material rimMat;
        static Mesh mesh, rimMesh;
        static readonly int Diss = Shader.PropertyToID("_Dissolve"), GlowId = Shader.PropertyToID("_Glow"), Base = Shader.PropertyToID("_BaseColor"), Map = Shader.PropertyToID("_BaseMap");

        bool big;
        /// <summary>Held for reading: twice the resolution.</summary>
        public void Sharp(bool on) { if (big == on) return; big = on; Refresh(); }
        /// <param name="big">for reading: twice the resolution</param>
        public CardObj(Transform parent, float width, int id, bool big = false)
        {
            this.big = big; if (id > 0) Puppet.Warm(Library.Get(id)?.name);
            root = new GameObject("Karte").transform; root.SetParent(parent, false); root.localScale = Vector3.one * width;
            var g = new GameObject("Blatt", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(root, false);
            g.GetComponent<MeshFilter>().sharedMesh = mesh ? mesh : mesh = Build(1f, Ratio, .035f, .006f); body = g.GetComponent<Renderer>();
            front = Make(); back = Make(); body.sharedMaterials = new[] { front, back };
            rim = new GameObject("Rand", typeof(MeshFilter), typeof(MeshRenderer)); rim.transform.SetParent(root, false); rim.transform.localPosition = new Vector3(0, 0, .001f);
            rim.GetComponent<MeshFilter>().sharedMesh = rimMesh ? rimMesh : rimMesh = Build(1.07f, Ratio + .07f, .06f, .002f); rimMat = Make(); rim.GetComponent<Renderer>().sharedMaterials = new[] { rimMat, rimMat }; rim.SetActive(false);
            All.Add(this); Set(id);
        }
        /// <summary>A bare card without a picture, for the many that lie in a stack: only their edges are seen, so they all share two paints.</summary>
        public static Transform Sheet(Transform parent, bool light)
        {
            var g = new GameObject("Kante", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.GetComponent<MeshFilter>().sharedMesh = mesh ? mesh : mesh = Build(1f, Ratio, .035f, .006f);
            if (!pale0) { pale0 = Make(); pale0.SetColor(Base, Look.Hex("#D8C9A6")); pale1 = Make(); pale1.SetColor(Base, Look.Hex("#7A5B36")); } var m = light ? pale0 : pale1; g.GetComponent<Renderer>().sharedMaterials = new[] { m, m }; return g.transform;
        }
        static Material pale0, pale1;
        static Material Make() { var m = new Material(Shader.Find("Duell/Solid")); m.SetFloat("_Lit", 0f); m.SetFloat("_UvNoise", 1f); m.SetFloat("_Grain", 9f); m.SetFloat("_Fine", 1); return m; }

        public Texture Shown => front ? front.GetTexture(Map) : null;
        /// <summary>0 = unknown: both sides show the back.</summary>
        public void Set(int newId) { if (id == newId) return; id = newId; Refresh(); }
        public void Refresh() { if (!front) return; front.SetTexture(Map, id == 0 ? CardFace.Back : big ? CardFace.Big(id) : CardFace.Get(id)); back.SetTexture(Map, both ? front.GetTexture(Map) : CardFace.Back); if (peek > 0) { float v = peek; peek = -1; Peek(v, under); } }
        /// <summary>The picture on both sides: a light image of the card, to be read from wherever one stands.</summary>
        public void Both() { both = true; Refresh(); } bool both;
        /// <summary>A face-down card that the player knows: its back turns to glass and the picture of card id shines through, the right way up as if it lay open. 0 = not at all.</summary>
        public void Peek(float v, int of)
        {
            if (!front || of == 0) v = 0; if (peek == v && (v == 0 || under == of)) return; if (!front) return; peek = v; if (v > 0) { under = of; var t = CardFace.Get(of); front.SetTexture("_Under", t); back.SetTexture("_Under", t); } front.SetFloat("_Peek", id == 0 ? v : 0); back.SetFloat("_Peek", v);
        }
        float peek; int under;
        float dissolve;
        /// <summary>0 = whole, 1 = gone.</summary>
        public float Dissolve { get => dissolve; set { dissolve = value; if (!front) return; front.SetFloat(Diss, value); back.SetFloat(Diss, value); if (body) body.enabled = value < .999f; if (value > 0) Rim(null); } }
        /// <summary>World height below which the card is not drawn.</summary>
        public void Floor(float y) { if (!front) return; front.SetFloat("_Floor", y); back.SetFloat("_Floor", y); }
        public void EdgeColor(Color c) { if (!front) return; front.SetColor("_Edge", c); back.SetColor("_Edge", c); }
        public void Glow(Color c, float a) { if (!front) return; c.a = a; front.SetColor(GlowId, c); back.SetColor(GlowId, c); }
        public void Tint(float v) { if (!front || tint == v) return; tint = v; front.SetColor(Base, new Color(v, v, v, 1)); }
        /// <summary>1 = grey and dark, out of play for the moment.</summary>
        public void Pale(float v) { if (!front || pale == v) return; pale = v; tint = -1; float l = Mathf.Lerp(1, .32f, v); foreach (var m in new[] { front, back }) { m.SetFloat("_Grey", v); m.SetColor(Base, new Color(l, l, l, 1)); } } float pale, tint = 1;
        /// <summary>Coloured outline: this card can do something or is chosen.</summary>
        public void Rim(Color? c) { if (!rim) return; if (rim.activeSelf != c.HasValue) rim.SetActive(c.HasValue); if (c.HasValue) rimMat.SetColor(Base, c.Value); }
        public void Dispose()
        {
            All.Remove(this);
            if (root) Object.Destroy(root.gameObject);
            Object.Destroy(front); Object.Destroy(back); Object.Destroy(rimMat);
        }

        /// <summary>Thin plate with round corners; part 0 = front, part 1 = back and edge.</summary>
        static Mesh Build(float w, float h, float r, float d)
        {
            var p = new List<Vector2>();
            for (int c = 0; c < 4; c++)
            {
                var m = new Vector2((c == 0 || c == 3 ? 1 : -1) * (w / 2 - r), (c < 2 ? 1 : -1) * (h / 2 - r));
                for (int i = 0; i <= 4; i++) { float a = (c * 90 + i * 22.5f) * Mathf.Deg2Rad; p.Add(m + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
            }
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var f = new List<int>(); var b = new List<int>(); int k = p.Count;
            for (int s = 0; s < 2; s++) foreach (var q in p) { v.Add(new Vector3(q.x, q.y, s == 0 ? -d / 2 : d / 2)); n.Add(s == 0 ? Vector3.back : Vector3.forward); float u = q.x / w + .5f; uv.Add(new Vector2(s == 0 ? u : 1 - u, q.y / h + .5f)); }
            for (int i = 1; i < k - 1; i++) { f.Add(0); f.Add(i + 1); f.Add(i); b.Add(k); b.Add(k + i); b.Add(k + i + 1); }
            int o = v.Count;
            for (int i = 0; i < k; i++) for (int s = 0; s < 2; s++) { v.Add(v[i + s * k]); n.Add(new Vector3(p[i].x, p[i].y, 0).normalized); uv.Add(new Vector2(.02f, .02f)); }
            for (int i = 0; i < k; i++) { int a = o + i * 2, e = o + (i + 1) % k * 2; b.Add(a); b.Add(e); b.Add(a + 1); b.Add(e); b.Add(e + 1); b.Add(a + 1); }
            var x = new Mesh { name = "Karte", subMeshCount = 2 }; x.SetVertices(v); x.SetNormals(n); x.SetUVs(0, uv); x.SetTriangles(f, 0); x.SetTriangles(b, 1); x.RecalculateBounds(); return x;
        }
    }
}
