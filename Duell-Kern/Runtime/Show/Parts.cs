using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Duell
{
    /// <summary>The own small models (made by Werkstatt~/machen.sh, one file for all) and a few simple shapes for effects. Sizes are in units of the field.</summary>
    public static class Parts
    {
        static Dictionary<string, Mesh> all; static Mesh disc, tube, funnel, ball, upright;
        public static bool Has(string name) { Read(); return all.ContainsKey(name); }
        public static IEnumerable<string> Names { get { Read(); return all.Keys; } }
        public static Mesh Get(string name) { Read(); if (all.TryGetValue(name, out var m)) return m; Debug.LogError("[Duell] Teil fehlt: " + name); return all["stein1"]; }
        static void Read()
        {
            if (all != null && all["stein1"]) return; all = new Dictionary<string, Mesh>(); var b = Resources.Load<TextAsset>("Teile").bytes; int p = 0; int Int() { int v = System.BitConverter.ToInt32(b, p); p += 4; return v; }
            for (int n = Int(); n > 0; n--)
            {
                int l = b[p++]; string name = Encoding.ASCII.GetString(b, p, l); p += l; int nv = Int(), ni = Int(); var v = new Vector3[nv]; var no = new Vector3[nv]; var c = new Color32[nv]; var ix = new int[ni];
                for (int i = 0; i < nv; i++, p += 20) { v[i] = new Vector3(System.BitConverter.ToSingle(b, p), System.BitConverter.ToSingle(b, p + 4), System.BitConverter.ToSingle(b, p + 8)); no[i] = new Vector3((sbyte)b[p + 12], (sbyte)b[p + 13], (sbyte)b[p + 14]) / 127f; c[i] = new Color32(b[p + 16], b[p + 17], b[p + 18], b[p + 19]); }
                for (int i = 0; i < ni; i++, p += 2) ix[i] = System.BitConverter.ToUInt16(b, p);
                var m = new Mesh { name = name, vertices = v, normals = no, colors32 = c, triangles = ix }; m.RecalculateBounds(); all[name] = m;
            }
        }
        /// <summary>Flat round plate, radius 1, looks up.</summary>
        public static Mesh Disc => disc ? disc : disc = Grid("Scheibe", 1, 48, (a, y) => a == 0 && y == 0 ? Vector3.zero : new Vector3(Mathf.Cos(a) * y, 0, Mathf.Sin(a) * y), p => new Vector2(p.x, p.z) * .5f + Vector2.one * .5f, _ => Vector3.up);
        /// <summary>Open pipe, radius 1, height 1.</summary>
        public static Mesh Tube => tube ? tube : tube = Grid("Rohr", 4, 40, (a, y) => new Vector3(Mathf.Cos(a), y, Mathf.Sin(a)), null, p => new Vector3(p.x, 0, p.z));
        /// <summary>Tornado: thin below, wide above, height 1, radius about .5 at the top, bent a little.</summary>
        public static Mesh Funnel => funnel ? funnel : funnel = Grid("Trichter", 22, 40, (a, y) => { float r = .05f + .42f * Mathf.Pow(y, 1.7f) + .05f * Mathf.Sin(y * 9); return new Vector3(Mathf.Cos(a) * r + Mathf.Sin(y * 5) * .06f * y, y, Mathf.Sin(a) * r + Mathf.Cos(y * 4) * .05f * y); }, null, p => new Vector3(p.x, .15f, p.z));
        public static Mesh Ball => ball ? ball : ball = Grid("Kugel", 24, 40, (a, y) => { float b = (y - .5f) * Mathf.PI; return new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b)); }, null, p => p);
        static Mesh burst;
        /// <summary>An explosion: many jets out of one point, up and to all sides, thin at the bottom, wide further out. uv: around, along; colour: r = a number of its own for each, g = how steep.</summary>
        public static Mesh Burst
        {
            get
            {
                if (burst) return burst; var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<Vector2>(); var c = new List<Color>(); var f = new List<int>(); const int count = 30, seg = 9, rows = 9; var rnd = new System.Random(5); float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
                for (int i = 0; i < count; i++)
                {
                    float k = i / (count - 1f), up = Mathf.Lerp(88, 14, Mathf.Pow(k, .75f)) * Mathf.Deg2Rad, w = i * 2.4f + R(-.25f, .25f), length = Mathf.Lerp(1, .8f, k) * R(.72f, 1.12f), thick = R(.75f, 1.3f); var d = new Vector3(Mathf.Cos(w) * Mathf.Cos(up), Mathf.Sin(up), Mathf.Sin(w) * Mathf.Cos(up)); var x = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized; var z = Vector3.Cross(x, d); int b = v.Count; float seed = R(0, 1);
                    for (int y = 0; y <= rows; y++) for (int s = 0; s <= seg; s++) { float h = y / (float)rows, a = s / (float)seg * Mathf.PI * 2, r = (.022f + .105f * Mathf.Pow(h, .8f) * (1 - .75f * Mathf.Pow(h, 5))) * thick; var o = x * Mathf.Cos(a) + z * Mathf.Sin(a); v.Add(d * (h * length) + o * r + Vector3.down * (.10f * h * h * (1 - d.y))); n.Add((o - d * .1f).normalized); t.Add(new Vector2(s / (float)seg, h)); c.Add(new Color(seed, d.y, 0, 1)); }
                    for (int y = 0; y < rows; y++) for (int s = 0; s < seg; s++) { int a = b + y * (seg + 1) + s, e = a + seg + 1; f.AddRange(new[] { a, e, a + 1, a + 1, e, e + 1 }); }
                }
                burst = new Mesh { name = "Ausbruch" }; burst.SetVertices(v); burst.SetNormals(n); burst.SetUVs(0, t); burst.SetColors(c); burst.SetTriangles(f, 0); burst.RecalculateBounds(); return burst;
            }
        }
        /// <summary>Upright sheet 1 x 1, foot at 0, looks to -z.</summary>
        public static Mesh Upright { get { if (upright) return upright; upright = new Mesh { name = "Blatt", vertices = new[] { new Vector3(-.5f, 0), new Vector3(-.5f, 1), new Vector3(.5f, 1), new Vector3(.5f, 0) }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] { 0, 1, 2, 0, 2, 3 }, normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back }, colors = new[] { Color.white, Color.white, Color.white, Color.white } }; return upright; } }
        static Mesh Grid(string name, int rows, int seg, System.Func<float, float, Vector3> at, System.Func<Vector3, Vector2> uv, System.Func<Vector3, Vector3> normal)
        {
            var v = new List<Vector3>(); var t = new List<Vector2>(); var n = new List<Vector3>(); var f = new List<int>(); var c = new List<Color>();
            for (int y = 0; y <= rows; y++) for (int s = 0; s <= seg; s++) { var p = at(s / (float)seg * Mathf.PI * 2 + 1e-4f, y / (float)rows); v.Add(p); t.Add(uv != null ? uv(p) : new Vector2(s / (float)seg, y / (float)rows)); n.Add(normal(p).normalized); c.Add(Color.white); }
            for (int y = 0; y < rows; y++) for (int s = 0; s < seg; s++) { int a = y * (seg + 1) + s, b = a + seg + 1; f.Add(a); f.Add(b); f.Add(a + 1); f.Add(a + 1); f.Add(b); f.Add(b + 1); }
            var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, t); m.SetNormals(n); m.SetColors(c); m.SetTriangles(f, 0); m.RecalculateBounds(); return m;
        }
    }

    /// <summary>One prop on the stage.</summary>
    public class Part
    {
        public readonly Transform t; readonly Material m; readonly Renderer r; float dissolve; /// <summary>A real figure with a skeleton instead of a simple shape.</summary>
        public readonly Puppet puppet; public Vector3 home; public float size;
        static readonly int Diss = Shader.PropertyToID("_Dissolve"), Fl = Shader.PropertyToID("_Floor"), Gl = Shader.PropertyToID("_Glow"), Base = Shader.PropertyToID("_BaseColor"), Ed = Shader.PropertyToID("_Edge"), Em = Shader.PropertyToID("_Emit"), Gr = Shader.PropertyToID("_Grain"), Sf = Shader.PropertyToID("_Soft"), Ho = Shader.PropertyToID("_Hole");
        public Part(string name, Transform parent, Vector3 at, float size, Quaternion? turn = null, Color? tint = null)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); t = g.transform; t.SetParent(parent, false); t.localPosition = home = at; t.localRotation = turn ?? Quaternion.identity; this.size = size; t.localScale = Vector3.one * size;
            // the arm of a figure is no prop of its own any more: only its direction counts
            if (name.EndsWith("arm") && parent && parent.GetComponentInChildren<Puppet>() is Puppet body && body) { body.arm = t; Object.Destroy(g.GetComponent<MeshRenderer>()); return; }
            if (Puppet.Has(name)) { puppet = Puppet.Make(name, t); m = puppet.skin; m.SetFloat(Gr, 9f / Mathf.Max(.05f, size * (parent ? parent.lossyScale.x : 1))); Object.Destroy(g.GetComponent<MeshRenderer>()); return; }
            g.GetComponent<MeshFilter>().sharedMesh = Parts.Get(Puppet.Plain(name)); r = g.GetComponent<Renderer>(); m = new Material(Shader.Find("Duell/Part")); m.SetFloat(Gr, 9f / Mathf.Max(.05f, size * (parent ? parent.lossyScale.x : 1))); if (tint.HasValue) m.SetColor(Base, tint.Value); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        public bool Alive => t;
        public float Dissolve { get => dissolve; set { dissolve = value; if (!t || !m) return; m.SetFloat(Diss, value); if (puppet) puppet.Seen = value < .999f; else r.enabled = value < .999f; } }
        /// <summary>World height below which nothing is drawn.</summary>
        public Part Floor(float y) { if (t && m) m.SetFloat(Fl, y); return this; }
        /// <summary>It lies in a round pit: what is under the floor (at, in the world) is only seen through the opening with this radius.</summary>
        public Part Hole(Vector3 at, float radius) { if (t && m) m.SetVector(Ho, new Vector4(at.x, at.y, at.z, radius)); return this; }
        /// <summary>How far above the floor it fades in instead of being cut off, in metres.</summary>
        public Part Soft(float h) { if (t && m) m.SetFloat(Sf, h); return this; }
        public Part Edge(Color c) { if (t && m) m.SetColor(Ed, c); return this; }
        public Part Glow(Color c, float a) { if (t && m) { c.a = a; m.SetColor(Gl, c); } return this; }
        /// <summary>A figure has its own colours.</summary>
        public Part Tint(Color c) { if (t && m && !puppet) m.SetColor(Base, c); return this; }
        public Part Emit(float v) { if (t && m) m.SetFloat(Em, v); return this; }
        public Part Scale(float x, float y, float z) { if (t) t.localScale = new Vector3(x, y, z) * size; return this; }
        /// <summary>A movement of a figure; the simple shapes have none.</summary>
        public Part Play(string move, bool round = false, float quick = 1) { if (puppet) puppet.Play(move, round, quick); return this; }
        public void Kill() { if (t) Object.Destroy(t.gameObject); if (m) Object.Destroy(m); }
    }

    /// <summary>One large see-through effect (Show.shader). What is closed is not drawn at all: even unseen it would cost as much.</summary>
    public class Sheet
    {
        public readonly Transform t; public readonly Material m; float age; readonly Renderer r; readonly int form;
        public const int Pit = 0, Vortex = 1, Tornado = 2, Smoke = 3, Flame = 4, Circle = 5, Dome = 6, Pillar = 7, Dark = 8, Rift = 9, Slash = 10, Shock = 11, Crack = 12, Water = 13, Rays = 14, Blade = 16, Star = 17, Blood = 18, Gloom = 19, Jets = 20, Front = 21, Fireball = 22;
        public Sheet(int form, Mesh mesh, Transform parent, Vector3 at, Vector3 scale, Color c, Color c2, Vector4? p = null, float open = 1)
        {
            Noise(); this.form = form; var g = new GameObject("Schein", typeof(MeshFilter), typeof(MeshRenderer)); t = g.transform; t.SetParent(parent, false); t.localPosition = at; t.localScale = scale; g.GetComponent<MeshFilter>().sharedMesh = mesh; r = g.GetComponent<Renderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m = new Material(Shader.Find(form == Gloom ? "Duell/Fog" : form == Blood ? "Duell/Blood" : "Duell/Show")); m.SetFloat("_Form", form); m.SetColor("_BaseColor", Lin(c)); m.SetColor("_Color2", Lin(c2)); m.SetVector("_P", p ?? new Vector4(1, 1, 0, 0)); Age = open; r.sharedMaterial = m;
        }
        static Texture2D noise, clouds;
        /// <summary>The random values for the clouds in the shader. Working them out for every point cost ten times as much: a pillar of light around the player took 24 ms per picture on the PICO.</summary>
        public static void Noise()
        {
            if (noise) return; const int n = 256; noise = new Texture2D(n, n, TextureFormat.R8, false, true) { name = "Rauschen", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave }; var b = new byte[n * n]; new System.Random(7).NextBytes(b); noise.LoadRawTextureData(b); noise.Apply(false, true); Shader.SetGlobalTexture("_DuellNoise", noise);
            // the finished clouds (three layers, F2 in the shader), eight steps wide and without a seam: fire that fills the whole picture looks them up once instead of adding them up out of twelve values for every point
            var l = new System.Random(11); var grid = new float[3][]; for (int o = 0; o < 3; o++) { int w = 8 << o; grid[o] = new float[w * w]; for (int i = 0; i < w * w; i++) grid[o][i] = (float)l.NextDouble(); } var k = new[] { .55f, .29f, .16f }; var c = new byte[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float v = 0; for (int o = 0; o < 3; o++) { int w = 8 << o, s = n / w, x0 = x / s, y0 = y / s, x1 = (x0 + 1) % w, y1 = (y0 + 1) % w; float fx = (x % s) / (float)s, fy = (y % s) / (float)s; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); var g = grid[o]; float a = g[y0 * w + x0], d = g[y1 * w + x0]; a += (g[y0 * w + x1] - a) * fx; d += (g[y1 * w + x1] - d) * fx; v += (a + (d - a) * fy) * k[o]; } c[y * n + x] = (byte)(v * 255); }
            clouds = new Texture2D(n, n, TextureFormat.R8, false, true) { name = "Wolken", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave }; clouds.LoadRawTextureData(c); clouds.Apply(false, true); Shader.SetGlobalTexture("_DuellClouds", clouds);
        }
        public bool Alive => t;
        public float Age { get => age; set { age = value; if (m) m.SetFloat("_Age", value); if (r) r.enabled = form == Smoke || (form == Shock ? value < 1 : value > 0); } }
        public Color Color { set { if (m) m.SetColor("_BaseColor", Lin(value)); } }
        /// <summary>The colours are written as on a screen; the shader calculates with light.</summary>
        static Color Lin(Color c) { float k = Mathf.Max(1, c.maxColorComponent); var l = new Color(c.r / k, c.g / k, c.b / k).linear * k; l.a = c.a; return l; }
        public Vector4 P { set { if (m) m.SetVector("_P", value); } }
        public Sheet Turn(Quaternion q) { t.localRotation = q; return this; }
        public Sheet Order(int q) { m.renderQueue = 3000 + q; return this; }
        /// <summary>Always drawn over everything, for the darkened room.</summary>
        public Sheet Over() { m.SetFloat("_Test", 8); return this; }
        public void Kill() { if (t) Object.Destroy(t.gameObject); if (m) Object.Destroy(m); }
    }
}
