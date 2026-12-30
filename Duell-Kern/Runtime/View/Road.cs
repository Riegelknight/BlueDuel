using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The real ground, for everything the motorbikes leave behind on it: smoke, skid marks, traces of light. While the player rides the virtual world goes along with them (Rig.Carry); this here stays where it is in the room and falls behind.
    /// </summary>
    public class Road
    {
        class Strip { public Transform t; public Mesh mesh; public Material mat; public float width, life, step; public readonly List<(Vector3 at, Vector3 side, float born, bool joined)> dots = new List<(Vector3, Vector3, float, bool)>(); public bool open; }
        readonly Transform root; readonly ParticleSystem smoke, sparks; readonly Dictionary<string, Strip> strips = new Dictionary<string, Strip>(); readonly List<string> dead = new List<string>();
        readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<Color> col = new List<Color>(); readonly List<int> tri = new List<int>();
        public Road() { root = new GameObject("Strasse").transform; smoke = Stage.Puffs("Reifenrauch", 420, root); sparks = Fx.MakeSparks("Strassenfunken", root); var m = sparks.main; m.gravityModifier = .8f; m.maxParticles = 500; Follow(); }
        public Transform Root => root; public Vector3 In(Vector3 p) => root.InverseTransformPoint(p); public Vector3 Out(Vector3 p) => root.TransformPoint(p); public Vector3 InWay(Vector3 d) => root.InverseTransformDirection(d); public Vector3 OutWay(Vector3 d) => root.TransformDirection(d); public Quaternion InTurn(Quaternion q) => Quaternion.Inverse(root.rotation) * q; public Quaternion OutTurn(Quaternion q) => root.rotation * q;
        /// <summary>Metal on stone.</summary>
        public void Sparks(Vector3 at, Vector3 blow, int n) { for (int i = 0; i < n; i++) { var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y); sparks.Emit(new ParticleSystem.EmitParams { position = In(at), velocity = InWay(blow + d * Random.Range(.6f, 2.8f)), startColor = Color.Lerp(new Color(2.2f, 1.1f, .3f), new Color(2.4f, 2f, 1.3f), Random.value), startSize = Random.Range(.012f, .034f), startLifetime = Random.Range(.25f, .75f) }, 1); } }
        /// <summary>Before anything is put on it: the ground lies where the room is now.</summary>
        public void Follow() => root.SetPositionAndRotation(Rig.Carried.position, Rig.Carried.rotation);

        /// <param name="blow">metres a second over the ground, in the world</param>
        public void Smoke(Vector3 at, Vector3 blow, Color c, int n, float size, float spread, float life)
        {
            for (int i = 0; i < n; i++) { var d = Random.insideUnitSphere; d.y = Mathf.Abs(d.y); smoke.Emit(new ParticleSystem.EmitParams { position = root.InverseTransformPoint(at + Random.insideUnitSphere * spread), velocity = root.InverseTransformDirection(blow * Random.Range(.5f, 1.1f) + d * .7f + Vector3.up * .25f), startColor = c * Random.Range(.85f, 1.1f), startSize = size * Random.Range(.7f, 1.35f), startLifetime = life * Random.Range(.7f, 1.3f), rotation = Random.Range(0, 360f) }, 1); }
        }
        /// <summary>Goes on with a line over the ground, from where it was drawn last. on = false: it ends here, the next point begins a new one.</summary>
        public void Draw(string name, bool on, Vector3 at, Vector3 side, float width, float life, Color c)
        {
            if (!strips.TryGetValue(name, out var s))
            {
                if (!on) return; s = strips[name] = new Strip { width = width, life = life, step = width < .06f ? .2f : .12f, mat = Fx.Mat(width < .06f ? 0 : 6, c, .2f), mesh = new Mesh { name = name } }; s.mesh.MarkDynamic(); var g = new GameObject(name); s.t = g.transform; s.t.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = s.mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = s.mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (!on) { s.open = false; return; } var p = root.InverseTransformPoint(at); if (s.open && (s.dots[s.dots.Count - 1].at - p).sqrMagnitude < s.step * s.step) return; s.dots.Add((p, root.InverseTransformDirection(side).normalized, Clock.Now, s.open)); s.open = true; if (s.dots.Count > 140) s.dots.RemoveAt(0);
        }
        public void Tick()
        {
            foreach (var x in strips)
            {
                var s = x.Value; while (s.dots.Count > 0 && Clock.Now - s.dots[0].born > s.life) s.dots.RemoveAt(0); if (s.dots.Count == 0) { s.open = false; dead.Add(x.Key); continue; }
                v.Clear(); uv.Clear(); col.Clear(); tri.Clear(); for (int i = 0; i < s.dots.Count; i++)
                {
                    var d = s.dots[i]; float k = Mathf.Clamp01((1 - (Clock.Now - d.born) / s.life) * 2); var w = d.side * s.width / 2; v.Add(d.at - w); v.Add(d.at + w); uv.Add(new Vector2(0, .5f)); uv.Add(new Vector2(1, .5f)); var c = new Color(1, 1, 1, k); col.Add(c); col.Add(c);
                    if (i > 0 && d.joined) { int n = i * 2; tri.Add(n - 2); tri.Add(n - 1); tri.Add(n); tri.Add(n); tri.Add(n - 1); tri.Add(n + 1); }
                }
                s.mesh.Clear(); s.mesh.SetVertices(v); s.mesh.SetUVs(0, uv); s.mesh.SetColors(col); s.mesh.SetTriangles(tri, 0);
            }
            foreach (var n in dead) { Kill(strips[n]); strips.Remove(n); } dead.Clear();
        }
        static void Kill(Strip s) { Object.Destroy(s.mesh); Object.Destroy(s.mat); if (s.t) Object.Destroy(s.t.gameObject); }
        public void Dispose() { foreach (var s in strips.Values) Kill(s); strips.Clear(); foreach (var p in new[] { smoke, sparks }) if (p) Object.Destroy(p.GetComponent<Renderer>().sharedMaterial); if (root) Object.Destroy(root.gameObject); }
        /// <summary>For the test.</summary>
        public int Puffs => smoke ? smoke.particleCount : 0;
        public bool Has(string strip) => strips.ContainsKey(strip);
    }

    /// <summary>
    /// How a motorbike comes, driven by itself: from about fifty metres away, fast, in two swings to the left and right, straight towards its player; then it brakes hard, throws its rear around and slides sideways with smoking tyres to its place.
    /// The way hangs only on the place where it stands in the end, so both headsets see the same.
    /// </summary>
    public class Arrival
    {
        const float Fast = 17, Brake = 8, Slide = 8.5f; const int N = 600; static Vector3[] way; static float[] far; float t, tilt;
        public Arrival(float wait = 0) { t = -wait; }
        /// <summary>
        /// Where the bike of the player at "me" stops. Both bikes look exactly at each other, as the two halves did before the places were confirmed; only the whole picture is turned around the middle between the players, by about 20 degrees, so that each bike stands at the right side of its player. At a short distance a little more: nobody stands inside of it.
        /// </summary>
        public static Pose Park(Vector3 me, Vector3 foe)
        {
            me.y = foe.y = 0; var d = foe - me; float far = Mathf.Max(d.magnitude, .5f); var mid = (me + foe) / 2; float turn = 2 * Mathf.Asin(Mathf.Clamp(Mathf.Clamp(far * .1737f, 1.1f, 2.2f) / far, 0, .5f)) * Mathf.Rad2Deg; var q = Quaternion.Euler(0, -turn, 0); if (d.sqrMagnitude < .01f) d = Vector3.forward;
            // as far from the middle as the player; but the bike reaches a long way to the front, and its nose stops before the laid cards. So where both stand close it stops farther back on the same line
            float half = Mathf.Max(far / 2, Ride.Row(Ride.Size(far * FieldView.Share)) + Bike.Nose); return new Pose(mid - q * d.normalized * half, q * Quaternion.LookRotation(d));
        }
        static Vector3 On(float u)
        {
            Vector3 a = new Vector3(38, 0, 44), b = new Vector3(26, 0, 19), c = new Vector3(12.6f, 0, 3.4f); float r = 1 - u; var p = a * r * r * r + b * 3 * r * r * u + c * 3 * r * u * u; var d = (b - a) * r * r + (c - b) * 2 * r * u - c * u * u; float left = p.magnitude;
            return p + Vector3.Cross(Vector3.up, d.normalized) * Mathf.Sin((left - 9) * Mathf.PI / 12) * 1.7f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9, 17, left));
        }
        static void Lay() { if (way != null) return; far = new float[N + 1]; way = new Vector3[N + 1]; for (int i = 0; i <= N; i++) { way[i] = On(1 - i / (float)N); if (i > 0) far[i] = far[i - 1] + (way[i] - way[i - 1]).magnitude; } }
        /// <summary>The place with so many metres left to go, seen from where it stops and how it stands there.</summary>
        static Vector3 At(float left) { int i = 1; while (i < N && far[i] < left) i++; return Vector3.LerpUnclamped(way[i - 1], way[i], (left - far[i - 1]) / Mathf.Max(1e-4f, far[i] - far[i - 1])); }
        static float Heading(float left) { var d = At(left) - At(left + .5f); return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
        /// <summary>Moves the bike on. True once it stands.</summary>
        public bool Tick(Bike bike, Pose park, float dt, Road road)
        {
            Lay(); t += dt; float stop = Fast / Brake, whole = far[N], even = (whole - Fast * stop / 2) / Fast; bike.root.gameObject.SetActive(t >= 0); if (t < 0) return false;
            float left, pace; if (t < even) { left = whole - Fast * t; pace = Fast; } else { float r = Mathf.Max(0, even + stop - t); left = Brake * r * r / 2; pace = Brake * r; }
            var front = park.rotation; float yaw = Heading(left), slip = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Slide, .5f, left)), bend = left > 1 ? Mathf.DeltaAngle(Heading(left + 1), Heading(left - 1)) * Mathf.Deg2Rad / 2 : 0;
            // it leans into the bends, and in the slide away from where it slides to, wheels first
            tilt = Mathf.Lerp(tilt, -Mathf.Clamp(Mathf.Atan(pace * pace * bend * .5f / 9.81f) * Mathf.Rad2Deg, -34, 34), 1 - Mathf.Exp(-dt * 9)); float lean = tilt * (1 - slip) - 24 * Mathf.Sin(slip * Mathf.PI * .5f) * Mathf.Clamp01(pace / 5), dive = t < even ? 0 : 3.5f * Mathf.Clamp01((t - even) * 4) * (1 - slip) * Mathf.Clamp01(pace / 3);
            var at = park.position + front * At(left); bike.root.SetPositionAndRotation(at, front * Quaternion.Euler(0, Mathf.LerpAngle(yaw, 0, slip), 0) * Quaternion.Euler(dive, 0, lean)); var blow = front * Quaternion.Euler(0, yaw, 0) * Vector3.forward * pace;
            bike.Roll(pace * Mathf.Lerp(1, .25f, slip)); bike.Fire(t < even ? 1 : 0, dt); bike.Sound(t < even ? 1.35f : Mathf.Lerp(.7f, 1.2f, pace / Fast), .9f, dt); bike.Tail(road, pace > 3); bike.Skid(road, t >= even && pace > .4f, slip, blow, dt); return left <= 0;
        }
    }
}
