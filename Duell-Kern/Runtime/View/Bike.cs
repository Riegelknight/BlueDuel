using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The virtual motorbike with its speedometer. Its root is where the feet of the rider are (below the head), +z is to the front. Own work out of Resources/Motorrad.bytes, built by Werkstatt~/Motorrad/bauen.py:
    /// one design, "Nachtklinge", once in black and once in red paint. Nothing of it rises behind the rider: that would be drawn over the real person. Saddle and grips sit where they are on a bicycle for somebody of 1.80 m; the wheels have nothing in their middle.
    /// The own one is half transparent while somebody is on it: the real ground before the feet stays visible.
    /// </summary>
    public class Bike
    {
        // the end of the exhausts: beside the middle, height, how far back
        /// <summary>How far it reaches to the front of its rider.</summary>
        public const float Nose = 1.54f; static readonly Vector3 Jet = new Vector3(.12f, 1.0f, -1.0f); static readonly Color Tyre = new Color(.72f, .74f, .77f, .72f), Steam = new Color(.8f, .84f, .88f, .42f);
        readonly Material flame; readonly bool red; readonly Transform dash; readonly List<Transform> flames = new List<Transform>(); AudioSource motor; float fire, loud, stood = 9, puffAt = -9, smokeDue, paceWas, push, bank, yawWas; bool moved, skids; Transform rear;
        public readonly Transform root; readonly List<Transform> wheels = new List<Transform>(); readonly List<Renderer> ticks = new List<Renderer>(); readonly Material paint, glass, again; readonly TextMeshPro number; readonly bool own; bool ridden, ghost; int shown = -1, lit = -1; const float Wheel = .32f, Top = 40; const int Ticks = 21;
        static Dictionary<string, List<(string name, Vector3 at, Mesh mesh)>> all;
        static List<(string name, Vector3 at, Mesh mesh)> Parts(bool red)
        {
            if (all == null || all.Values.Any(l => l.Any(p => !p.mesh)))
            {
                all = new Dictionary<string, List<(string, Vector3, Mesh)>>(); using var r = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Motorrad").bytes));
                for (int bikes = r.ReadByte(); bikes > 0; bikes--)
                {
                    var l = new List<(string, Vector3, Mesh)>(); all[r.ReadString()] = l;
                    for (int parts = r.ReadByte(); parts > 0; parts--)
                    {
                        string name = r.ReadString(); var at = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); int n = r.ReadInt32(), k = r.ReadInt32(); var v = new Vector3[n]; var m = new Vector3[n]; var c = new Color32[n]; var t = new int[k];
                        for (int i = 0; i < n; i++) { v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); m[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()).normalized; c[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte()); }
                        for (int i = 0; i < k; i++) t[i] = r.ReadUInt16(); if (name == "Rumpf") hulls[l] = Task.Run(() => Cut(v, m, c, t)); var mesh = new Mesh { name = name, vertices = v, normals = m, colors32 = c, triangles = t }; mesh.UploadMeshData(true); l.Add((name, at, mesh));
                    }
                }
            }
            return all[red ? "Nachtklinge rot" : "Nachtklinge"];
        }
        // ------------------------------------------------------------------ for the end of it (Wreck): the hull is made of many single parts that only touch each other. They are put together to a few large pieces that can come off: front, both sides, tail, seat; the rest is the frame
        static readonly string[] Zones = { "Rahmen", "Front", "Seite links", "Seite rechts", "Heck", "Sitz" }; class Slab { public string name; public Vector3 mid, half; public Vector3[] v, n; public Color32[] c; public int[] t; } static readonly Dictionary<List<(string, Vector3, Mesh)>, Task<List<Slab>>> hulls = new Dictionary<List<(string, Vector3, Mesh)>, Task<List<Slab>>>();
        static List<Slab> Cut(Vector3[] v, Vector3[] n, Color32[] c, int[] t)
        {
            var same = new Dictionary<(int, int, int), int>(); var up = new int[v.Length]; int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; } for (int i = 0; i < v.Length; i++) { up[i] = i; var k = (Mathf.RoundToInt(v[i].x * 4000), Mathf.RoundToInt(v[i].y * 4000), Mathf.RoundToInt(v[i].z * 4000)); if (same.TryGetValue(k, out int o)) up[i] = Top(o); else same[k] = i; }
            for (int i = 0; i < t.Length; i += 3) { up[Top(t[i])] = Top(t[i + 1]); up[Top(t[i + 1])] = Top(t[i + 2]); } var parts = new Dictionary<int, (Vector3 lo, Vector3 hi)>(); for (int i = 0; i < v.Length; i++) { int k = Top(i); parts[k] = parts.TryGetValue(k, out var b) ? (Vector3.Min(b.lo, v[i]), Vector3.Max(b.hi, v[i])) : (v[i], v[i]); }
            // what belongs together comes off together, as pieces one knows again. Told by where they are (Werkstatt~/Motorrad/bauen.py)
            int Zone((Vector3 lo, Vector3 hi) b)
            {
                var m = (b.lo + b.hi) / 2; if (Mathf.Abs(m.x) < .02f) return b.lo.y > .78f && b.hi.y > .95f && b.hi.z < .1f ? 5 : 0; if (Mathf.Abs(m.x) < .06f) return 0;
                if (b.lo.z > .55f && m.y > .6f) return 1; if (m.z < -.45f && b.lo.y > .6f) return 4; return m.y < .6f && m.z > 0 && m.z < .73f || b.hi.y < .32f && b.hi.z - b.lo.z > .6f ? m.x < 0 ? 2 : 3 : 0;
            }
            var goes = parts.ToDictionary(p => p.Key, p => Zone(p.Value));
            var l = new List<Slab>(); for (int k = 0; k < Zones.Length; k++) { var nr = new Dictionary<int, int>(); var tri = new List<int>(); foreach (int i in t) { if (goes[Top(i)] != k) continue; if (!nr.TryGetValue(i, out int j)) nr[i] = j = nr.Count; tri.Add(j); } var old = nr.Keys.ToArray(); if (old.Length == 0) continue; Vector3 lo = v[old[0]], hi = lo; foreach (int i in old) { lo = Vector3.Min(lo, v[i]); hi = Vector3.Max(hi, v[i]); } var mid = k == 0 ? Vector3.zero : (lo + hi) / 2; l.Add(new Slab { name = Zones[k], mid = mid, half = (hi - lo) / 2, v = old.Select(i => v[i] - mid).ToArray(), n = old.Select(i => n[i]).ToArray(), c = old.Select(i => c[i]).ToArray(), t = tri.ToArray() }); }
            return l;
        }
        readonly List<Mesh> cut = new List<Mesh>(); Wreck wreck; /// <summary>Its player has lost.</summary>
        public Wreck Wreck => wreck;
        public void Crash(Road road, System.Action<float> hit, int seed = 0) { if (wreck == null) wreck = new Wreck(this, road, seed) { Hit = hit }; }
        /// <summary>The hull becomes single pieces, still in their places. Tells everything that can come off.</summary>
        public List<(Transform, Vector3, Vector3)> Break()
        {
            var l = new List<(Transform, Vector3, Vector3)>(); var hull = root.Find("Rumpf"); hull.gameObject.SetActive(false); var parts = hulls[Parts(red)].Result; for (int i = 0; i < parts.Count; i++) { var p = parts[i]; var mesh = new Mesh { name = "Stueck", vertices = p.v, normals = p.n, colors32 = p.c, triangles = p.t }; cut.Add(mesh); var g = new GameObject(p.name); g.transform.SetParent(root, false); g.transform.localPosition = p.mid; g.AddComponent<MeshFilter>().sharedMesh = mesh; var m = g.AddComponent<MeshRenderer>(); m.sharedMaterial = paint; Veil.Keep(m, again, Solid); m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (i > 0) l.Add((g.transform, p.mid, p.half)); }
            foreach (var w in wheels) l.Add((w, w.localPosition, w.GetComponent<MeshFilter>().sharedMesh.bounds.extents)); return l;
        }
        /// <summary>It is away from its rider: solid from now on.</summary>
        public void Whole() { ridden = ghost = false; Clear(); }
        public void Lamps(float k) { paint.SetFloat("_Lamps", k); again.SetFloat("_Lamps", k); dash.gameObject.SetActive(k > .5f); }
        public void Shatter() { var v = root.Find("Visier"); if (!v || !v.gameObject.activeSelf) return; v.gameObject.SetActive(false); Sfx.Play("glass", v.position); Fx.Burst(root.TransformPoint(new Vector3(0, 1.05f, .7f)), new Color(.7f, .9f, 1f), 26, 1.6f, .02f, .15f); }
        /// <param name="own">the bike of this player</param><param name="red">which of the two; both headsets show the same one for the same player</param>
        public Bike(bool own, bool red)
        {
            this.own = own; this.red = red; root = new GameObject(own ? "Motorrad" : "Motorrad Gegner").transform; paint = new Material(Shader.Find("Duell/Lack")); glass = new Material(paint) { renderQueue = own ? 3000 : 3001 }; glass.SetFloat("_Glass", 1); glass.SetFloat("_Depth", 0); glass.SetFloat("_Near", .12f); glass.SetShaderPassEnabled("SRPDefaultUnlit", false); again = new Material(paint) { renderQueue = 3000 }; See(paint, 1); again.CopyPropertiesFromMaterial(paint); again.SetShaderPassEnabled("SRPDefaultUnlit", false); again.renderQueue = 3000; Mine(false);
            foreach (var (name, at, mesh) in Parts(red))
            {
                var g = new GameObject(name); g.transform.SetParent(root, false); g.transform.localPosition = at; g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = name == "Visier" ? glass : paint; if (name != "Visier") Veil.Keep(r, again, Solid); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (name.StartsWith("Rad")) wheels.Add(g.transform); if (name == "RadHinten") rear = g.transform;
            }
            // two flames, each of two crossed planes; they are seen only while it speeds up
            flame = Fx.Mat(0, Color.clear, .1f); for (int i = 0; i < 4; i++) { var q = Fx.Quad("Flamme", root, flame).transform; q.localRotation = Quaternion.Euler(90, 0, 0) * Quaternion.Euler(0, i % 2 * 90, 0); flames.Add(q); }
            // the instruments lie before the handlebar, tilted towards the eyes
            dash = new GameObject("Tacho").transform; dash.SetParent(root, false); dash.localPosition = new Vector3(0, .985f, .675f); dash.localRotation = Quaternion.Euler(50, 0, 0); { var g = new GameObject("Tachoplatte"); g.transform.SetParent(dash, false); g.AddComponent<MeshFilter>().sharedMesh = Plate(); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = Dial(Look.Ink); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            for (int i = 0; i < Ticks; i++) { float a = Mathf.Lerp(-118, 118, i / (Ticks - 1f)) * Mathf.Deg2Rad; var g = Look.Prim(PrimitiveType.Cube, dash, new Vector3(Mathf.Sin(a) * .105f, Mathf.Cos(a) * .062f + .006f, -.002f), new Vector3(.006f, .02f, .004f), Look.Slate); g.transform.localRotation = Quaternion.Euler(0, 0, -a * Mathf.Rad2Deg); ticks.Add(g.GetComponent<Renderer>()); }
            number = Look.Text(dash, new Vector3(0, .008f, -.006f), new Vector2(.16f, .07f), .062f, "0", Look.Paper); number.fontStyle = FontStyles.Bold; var unit = Look.Text(dash, new Vector3(0, -.048f, -.006f), new Vector2(.12f, .024f), .018f, "km/h", Look.Dim); if (!own) { foreach (var r in dash.GetComponentsInChildren<Renderer>()) if (r.sharedMaterial.renderQueue == 3000 && !r.GetComponent<TMP_Text>()) Veil.Late(r, 1); Veil.Late(number.GetComponent<Renderer>(), 2); Veil.Late(unit.GetComponent<Renderer>(), 2); } Show(0, false);
        }
        static Mesh board;
        /// <summary>What the instruments lie on: round like the row of ticks, straight at the bottom. Square its corners came out through the screen.</summary>
        static Mesh Plate()
        {
            if (board) return board; const int n = 51; const float front = .002f, thick = .012f; var v = new List<Vector3>(); var m = new List<Vector3>(); var t = new List<int>(); Vector3 P(int i, float z) { float a = Mathf.Lerp(-125, 125, i / (n - 1f)) * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a) * .118f, Mathf.Max(-.066f, Mathf.Cos(a) * .075f + .006f), z); }
            foreach (float z in new[] { front, thick }) { int o = v.Count; bool f = z == front; for (int i = 0; i < n; i++) { v.Add(P(i, z)); m.Add(f ? Vector3.back : Vector3.forward); } for (int i = 1; i < n - 1; i++) { t.Add(o); t.Add(o + (f ? i : i + 1)); t.Add(o + (f ? i + 1 : i)); } }
            for (int i = 0; i < n; i++) { int o = v.Count; Vector3 a = P(i, front), b = P((i + 1) % n, front), c = P(i, thick), d = P((i + 1) % n, thick), out_ = Vector3.Cross(b - a, Vector3.back).normalized; v.AddRange(new[] { a, b, c, d }); for (int k = 0; k < 4; k++) m.Add(out_); t.AddRange(new[] { o, o + 2, o + 1, o + 1, o + 2, o + 3, o, o + 1, o + 2, o + 1, o + 3, o + 2 }); }
            board = new Mesh { name = "Tachoplatte" }; board.SetVertices(v); board.SetNormals(m); board.SetTriangles(t, 0); return board;
        }
        /// <summary>Somebody is on it.</summary>
        public void Mine(bool on) { ridden = on; Clear(); }
        bool Solid() => !ridden;
        void Clear() => See(paint, !ridden ? 1 : ghost ? .34f : .62f);
        /// <summary>Solid or half transparent. Whatever comes close to the eyes fades away in both cases.</summary>
        static void See(Material m, float alpha) { bool solid = alpha > .995f; m.renderQueue = solid ? -1 : 2940; m.SetFloat("_Alpha", alpha); m.SetFloat("_Depth", solid ? 1 : 0); m.SetFloat("_Near", .22f); m.SetShaderPassEnabled("SRPDefaultUnlit", !solid); }
        public void Roll(float pace) { foreach (var w in wheels) if (w) w.Rotate(pace / Wheel * Mathf.Rad2Deg * Clock.Delta, 0, 0, Space.Self); }
        /// <summary>The instruments fill up while the player stands on it.</summary>
        public void Charge(float k) => Light(Mathf.RoundToInt(Mathf.Clamp01(k) * Ticks), Dial(Look.Gold));
        void Light(int n, Material on) { if (n == lit) return; lit = n; for (int i = 0; i < Ticks; i++) ticks[i].sharedMaterial = i < n ? on : Dial(Look.Slate); }
        // the instruments of the other bike are drawn after the body of its rider, as the bike itself (Veil)
        static readonly Dictionary<Color, Material> dials = new Dictionary<Color, Material>(); Material Dial(Color c) { if (own) return Look.Mat(c); if (!dials.TryGetValue(c, out var m) || !m) dials[c] = m = new Material(Look.Mat(c)) { renderQueue = 3000 }; return m; }
        public void Show(float pace, bool fast)
        {
            int kmh = Mathf.RoundToInt(pace * 3.6f); Light(Mathf.Clamp(Mathf.CeilToInt(kmh / Top * Ticks), 0, Ticks), Dial(kmh > 25 ? Look.Coral : kmh > 12 ? Look.Gold : Look.Mint)); if (own && ghost != fast) { ghost = fast; Clear(); } if (kmh == shown) return; shown = kmh; number.text = kmh.ToString();
        }
        /// <summary>How hard it speeds up, 0 to 1: the flames at the rear.</summary>
        public void Fire(float want, float dt)
        {
            fire = Mathf.Lerp(fire, want, 1 - Mathf.Exp(-dt * (want > fire ? 9 : 4))); bool on = fire > .03f; float flicker = 1 + .14f * Mathf.Sin(Clock.Now * 71) + .09f * Mathf.Sin(Clock.Now * 113), len = (.12f + .75f * fire) * flicker; var c = red ? new Color(.45f, 1.5f, 1.7f) : new Color(1.0f, 1.7f, .35f); c.a = Mathf.Clamp01(fire * 1.3f); flame.SetColor("_BaseColor", c);
            for (int i = 0; i < 4; i++) { var q = flames[i]; q.gameObject.SetActive(on); if (!on) continue; q.localPosition = new Vector3(Jet.x * (i < 2 ? -1 : 1), Jet.y, Jet.z - len * .22f); q.localScale = new Vector3(.17f, len, 1); }
        }
        /// <summary>The motor: pitch 1 = calm driving, and how loud. Silent it is off.</summary>
        public void Sound(float pitch, float volume, float dt)
        {
            loud = Mathf.MoveTowards(loud, volume, dt * 1.4f); float v = loud * Settings.Now.sound; if (v <= .001f || !Application.isPlaying) { if (motor && motor.isPlaying) motor.Stop(); return; }
            if (!motor) { motor = root.gameObject.AddComponent<AudioSource>(); motor.clip = Sfx.Clip("motor"); motor.loop = true; motor.spatialBlend = 1; motor.dopplerLevel = 0; motor.minDistance = 2.5f; motor.maxDistance = 90; motor.playOnAwake = false; } motor.volume = v; motor.pitch = Mathf.Lerp(motor.pitch, pitch, 1 - Mathf.Exp(-dt * 6)); if (!motor.isPlaying) motor.Play();
        }
        /// <summary>Two thin traces of light behind it, as from a lamp at night.</summary>
        public void Tail(Road road, bool on) { for (int s = -1; s < 2; s += 2) road.Draw(root.name + " Licht " + s, on, root.TransformPoint(new Vector3(s * (Jet.x + .1f), Jet.y, Jet.z)), Vector3.up, .035f, .55f, red ? new Color(1.7f, .35f, .2f, .8f) : new Color(1.0f, 1.6f, .3f, .7f)); }
        /// <summary>The tyres block: smoke, a dark line on the ground, and it screams.</summary>
        public void Skid(Road road, bool on, float slip, Vector3 blow, float dt)
        {
            if (on && !skids) Sfx.Play("screech", root.position); skids = on; foreach (var w in wheels) { bool back = w == rear; var at = root.TransformPoint(new Vector3(0, 0, w.localPosition.z)); at.y = .012f; road.Draw(root.name + " Spur " + w.name, on && (back || slip > .15f), at, Vector3.Cross(Vector3.up, blow.sqrMagnitude > .01f ? blow : root.forward), back ? .3f : .22f, 12, new Color(0, 0, 0, .75f)); }
            if (!on) return; smokeDue += dt * Mathf.Lerp(38, 95, slip); int n = (int)smokeDue; smokeDue -= n; for (int i = 0; i < n; i++) { var w = i % 3 == 2 && slip > .2f && wheels.Count > 1 ? wheels.First(x => x != rear) : rear; var at = w.position; at.y = .08f; road.Smoke(at, blow * .32f, Tyre, 1, Mathf.Lerp(.45f, .85f, slip), .12f, 1.7f); }
        }
        /// <summary>It has stopped by itself: it still rocks a little, then everything is quiet.</summary>
        public void Stand(Pose at, float dt, Road road)
        {
            stood = Mathf.Min(9, stood + dt); float k = Mathf.Exp(-stood * 3.2f), w = Mathf.Sin(stood * 10) * k; root.gameObject.SetActive(true); root.SetPositionAndRotation(at.position, at.rotation * Quaternion.Euler(w * 1.6f, 0, w * 5)); Fire(0, dt); Sound(.65f, stood < .8f ? .3f : 0, dt); Tail(road, false); Skid(road, false, 0, Vector3.zero, dt); moved = false;
        }
        public void Stopped() => stood = 0;
        /// <summary>
        /// Somebody rides it: it leans into the bends, lifts its nose when it speeds up and dips it when it slows down, the flames grow, and a strong start blows a cloud out of the back. No smoke all the time: that looks like a broken motor and hides the road.
        /// Its place is set by the caller; this gives the tilt.
        /// </summary>
        /// <param name="way">1: forwards, -1: it rolls backwards, without flames and quietly</param>
        public Quaternion Drive(float pace, float yaw, float dt, Road road, float way = 1)
        {
            if (!moved) { moved = true; paceWas = pace; yawWas = yaw; push = bank = 0; } dt = Mathf.Max(dt, 1e-4f); float gain = (pace - paceWas) / dt, turn = Mathf.DeltaAngle(yawWas, yaw) / dt; paceWas = pace; yawWas = yaw; push = Mathf.Lerp(push, Mathf.Clamp(gain, -6, 6), 1 - Mathf.Exp(-dt * 5)); bank = Mathf.Lerp(bank, Mathf.Clamp(-Mathf.Atan(pace * turn * Mathf.Deg2Rad / 9.81f) * Mathf.Rad2Deg * 1.5f, -16, 16), 1 - Mathf.Exp(-dt * 4));
            float front = Mathf.Clamp01(way), go = Mathf.Clamp01(push / 1.6f) * front; Rolls = pace * way; Fire(pace > .5f ? Mathf.Clamp01(go + .22f * front * Mathf.Clamp01(pace / 6)) : 0, dt); Sound(.7f + .1f * Mathf.Min(8, pace) + .25f * go, pace <= 0 ? 0 : (own ? .1f : .3f) + (own ? .06f : .3f) * Mathf.Clamp01(pace / 7) + (own ? .06f : .2f) * go, dt); Tail(road, pace > 2.2f && !own); Roll(Rolls);
            if (push > .9f && pace > .8f && way > .5f && Clock.Now - puffAt > 1.4f) { puffAt = Clock.Now; Sfx.Play("puff", root.position); }
            if (Clock.Now - puffAt < .3f) { smokeDue += dt * 50; int n = (int)smokeDue; smokeDue -= n; for (int i = 0; i < n; i++) road.Smoke(root.TransformPoint(new Vector3(Jet.x * (i % 2 == 0 ? 1 : -1), Jet.y, Jet.z - .1f)), root.forward * (pace * .3f - 1.8f), Steam, 1, .3f, .05f, 1.1f); }
            if (push < -2.2f && pace > 1 && way > .5f) { smokeDue += dt * 26; int n = (int)smokeDue; smokeDue -= n; var at = rear.position; at.y = .06f; if (n > 0) road.Smoke(at, root.forward * pace * .3f, Tyre, n, .26f, .06f, .9f); }
            float nose = Mathf.Clamp(-push * way * 1.5f, -5, 4) + (pace > 1 ? .25f * Mathf.Sin(Clock.Now * 23) : 0), part = own ? .3f : 1; return Quaternion.Euler(nose * part, 0, bank * part);
        }
        /// <summary>For the test: how far it leans, and how strong its flames are.</summary>
        public float Rolls { get; private set; } public float Bank => bank; public float Flames => fire;
        public void Dispose() { wreck?.Dispose(); foreach (var m in cut) Object.Destroy(m); Object.Destroy(flame); if (root) Object.Destroy(root.gameObject); Object.Destroy(paint); Object.Destroy(glass); Object.Destroy(again); }
    }
}
