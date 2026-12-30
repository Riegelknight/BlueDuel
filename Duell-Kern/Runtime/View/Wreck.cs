using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// One stiff piece that falls, hits the ground, slides and rolls: gravity, blows with friction at its corners, nothing else. It is reckoned on the Road (the real ground), so a wreck stays where it lies while the player goes on.
    /// Own reckoning instead of Unity's physics: only this ground counts, and the world around the player moves.
    /// </summary>
    public class Chunk
    {
        const float Fine = 1 / 290f; public Vector3 at, speed, spin; public Quaternion turn; readonly Vector3 slow; readonly Vector3[] tips; readonly float bounce, grip; float still, rest, age;
        public bool Lies { get; private set; } public float Turned { get; private set; } /// <summary>The strongest blow of the last step and where; how fast it scrapes over the ground.</summary>
        public float Blow, Scrape; public Vector3 Where; public Vector3[] Tips => tips;
        public Chunk(Vector3 at, Quaternion turn, Vector3 half, Vector3[] tips, float bounce = .3f, float grip = .6f) { this.at = at; this.turn = turn; this.tips = tips; this.bounce = bounce; this.grip = grip; float x = half.x * half.x, y = half.y * half.y, z = half.z * half.z; slow = new Vector3(3 / (y + z), 3 / (x + z), 3 / (x + y)); }
        public static Vector3[] Corners(Vector3 h) { var l = new Vector3[8]; for (int i = 0; i < 8; i++) l[i] = new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z); return l; }
        /// <summary>How much this push turns it.</summary>
        Vector3 Twist(Vector3 push) => turn * Vector3.Scale(Quaternion.Inverse(turn) * push, slow);
        float Soft(Vector3 r, Vector3 d) => 1 + Vector3.Dot(Vector3.Cross(Twist(Vector3.Cross(r, d)), r), d);
        public void Step(float dt)
        {
            Blow = Scrape = 0; if (Lies) return; for (rest += Mathf.Min(dt, .1f); rest >= Fine; rest -= Fine) Small(Fine);
        }
        void Small(float dt)
        {
            speed.y -= 9.81f * dt; at += speed * dt; float rate = spin.magnitude; if (rate > 1e-4f) turn = Quaternion.AngleAxis(rate * dt * Mathf.Rad2Deg, spin / rate) * turn; Turned += rate * dt * Mathf.Rad2Deg; float deep = 0; bool down = false;
            foreach (var tip in tips)
            {
                var r = turn * tip; float y = at.y + r.y; if (y >= 0) continue; deep = Mathf.Max(deep, -y); down = true; var u = speed + Vector3.Cross(spin, r); if (u.y >= 0) continue;
                float j = -(1 + (u.y < -.8f ? bounce : 0)) * u.y / Soft(r, Vector3.up); speed.y += j; spin += Twist(Vector3.Cross(r, Vector3.up * j)); if (j > Blow) { Blow = j; Where = new Vector3(at.x + r.x, 0, at.z + r.z); }
                u = speed + Vector3.Cross(spin, r); u.y = 0; float s = u.magnitude; if (s < 1e-4f) continue; Scrape = Mathf.Max(Scrape, s); var t = u / s; float f = Mathf.Min(grip * j, s / Soft(r, t)); speed -= f * t; spin -= Twist(Vector3.Cross(r, t * f));
            }
            age += dt; float tired = down ? Mathf.Clamp(age - 2.5f, 0, 2) * 2.5f : 0;      // it does not rock on for ever
            at.y += deep * .35f; spin *= 1 - (.25f + tired) * dt; speed.x *= 1 - tired * dt; speed.z *= 1 - tired * dt; float late = Mathf.Clamp01((age - 2.2f) / 1.5f); still = down && speed.sqrMagnitude < .02f + .1f * late && spin.sqrMagnitude < .08f + .8f * late ? still + dt : 0; if (still > .25f) { Lies = true; speed = spin = Vector3.zero; }
        }
    }

    /// <summary>
    /// The end of a motorbike whose player has lost (5D's): it begins to shake under them, worse and worse. Then it hangs on how fast they are: standing it simply tips over where it is; on the move it shoots away to the front, breaks out sideways, blocks, and rolls over and over on the ground, the faster the farther. Every time a little different, and on both headsets the same.
    /// Panels, wheels and the back come off where it hits. No explosion: sparks, dust, scratches, and its lights go out.
    /// </summary>
    public class Wreck
    {
        const float Shake = 1.5f, Off = .75f, Full = 3; readonly float swing_, hop, over, twist; readonly System.Random any; int dents; float pace, push; Vector3 fromWas; bool seen; float Launch => .4f + 4 * push;      // on top of the own speed, and never more than that
        readonly Bike bike; readonly Road road; readonly float side; float t, blowAt = -9, scrapeAt = -9, lampAt, dustDue; int blows; Vector3 was; bool held, screamed; Chunk body; Vector3 middle;
        class Piece { public Transform t; public Vector3 half; public Chunk body; public Vector3 mid; public bool wheel; } readonly List<Piece> on = new List<Piece>(), off = new List<Piece>();
        /// <summary>A strong blow, for the hands of the one who lost.</summary>
        public System.Action<float> Hit;
        /// <summary>The ground it lies on, on the Road: uphill that is not the one where the duel began.</summary>
        float level; Vector3 In(Vector3 p) => road.In(p) - Vector3.up * level; Vector3 Out(Vector3 p) => road.Out(p + Vector3.up * level);
        public Wreck(Bike b, Road r, int seed = 0) { bike = b; road = r; any = new System.Random(seed * 7919 + 17); float In_(float a, float b_) => a + (b_ - a) * (float)any.NextDouble(); side = any.Next(2) == 0 ? 1 : -1; swing_ = In_(66, 84); hop = In_(1.8f, 2.3f); over = In_(6.2f, 7.8f); twist = In_(.3f, 1.4f); foreach (var (go, mid, half) in b.Break()) on.Add(new Piece { t = go, mid = mid, half = half, wheel = go.name.StartsWith("Rad") }); }
        /// <summary>It lies still, or it has taken long enough.</summary>
        public bool Done => body != null && body.Lies || t > 7.5f; /// <summary>For the test: degrees rolled, pieces that came off, where it is.</summary>
        public float Age => lay; float lay; /// <summary>For the test: seconds from the first flight to when the last piece came off.</summary>
        public float Last { get; private set; } public float Push => push;
        public float Turned => body?.Turned ?? 0; public int Lost => off.Count; public Vector3 At => bike.root.TransformPoint(middle);
        public void Tick(Pose from, float dt)
        {
            t += dt; if (!Done) lay = t; if (body == null) Driven(from, dt); else Thrown(dt); if (off.Count > 0) Part(dt); foreach (var p in off) { p.body.Step(dt); Put(p.t, p.body, Vector3.zero); if (p.body.Blow > 1.6f) { road.Sparks(Out(p.body.Where), Vector3.up, 5); Sfx.Play("clunk", p.t.position); } }
            // the lamps flicker, then they are out
            if (body != null && t > lampAt) { lampAt = t + Random.Range(.03f, .14f); bike.Lamps(t > Shake + Off + 1.4f ? 0 : Random.value < .5f ? .15f : 1); }
        }
        // ------------------------------------------------------------------ nothing lies inside of something else
        readonly Vector3[] ax = new Vector3[9];
        /// <summary>How deep two boxes stand in each other seen from above, and which way out is the shortest for the first one. 0: they do not touch.</summary>
        float Deep((Vector3 at, Quaternion turn, Vector3 half) a, (Vector3 at, Quaternion turn, Vector3 half) b, out Vector3 way)
        {
            way = Vector3.zero; var d = a.at - b.at; for (int i = 0; i < 3; i++) { var e = Vector3.zero; e[i] = 1; ax[i] = a.turn * e * a.half[i]; ax[3 + i] = b.turn * e * b.half[i]; ax[6 + i] = i == 0 ? d : i == 1 ? Vector3.Cross(ax[0], Vector3.up) : Vector3.Cross(ax[3], Vector3.up); }
            float tall = -Mathf.Abs(d.y); for (int i = 0; i < 6; i++) tall += Mathf.Abs(ax[i].y); if (tall <= 0) return 0; float least = 9;
            for (int k = 0; k < 9; k++) { var n = ax[k]; n.y = 0; float m = n.magnitude; if (m < 1e-3f) continue; n /= m; float pen = -Mathf.Abs(Vector3.Dot(d, n)); for (int i = 0; i < 6; i++) pen += Mathf.Abs(Vector3.Dot(ax[i], n)); if (pen <= 0) return 0; if (pen < least) { least = pen; way = Vector3.Dot(d, n) < 0 ? -n : n; } }
            return least > 8 ? 0 : least;
        }
        (Vector3, Quaternion, Vector3) Box(Piece p) => (p.body.at, p.body.turn, p.half * p.t.lossyScale.x * .85f); (Vector3, Quaternion, Vector3) Hull => (body.at, body.turn, new Vector3(.24f, .42f, 1.15f) * bike.root.lossyScale.x);
        /// <summary>While they are still rolling the pieces push each other apart, gently and only along the ground; what lies stays.</summary>
        void Part(float dt)
        {
            float most = 1.5f * dt; for (int i = 0; i < off.Count; i++)
            {
                var p = off[i]; if (!body.Lies || !p.body.Lies) { float pen = Deep(Box(p), Hull, out var way); if (pen > .01f) p.body.at += way * Mathf.Min(pen, most); }
                for (int k = i + 1; k < off.Count; k++) { var o = off[k]; if (p.body.Lies && o.body.Lies) continue; float pen = Deep(Box(p), Box(o), out var way); if (pen <= .01f) continue; way *= Mathf.Min(pen, most) / 2; p.body.at += way; o.body.at -= way; }
            }
        }
        /// <summary>For the test: how many pieces lie more than a hand deep in another one or in the bike.</summary>
        public int Mixed { get { int n = 0; for (int i = 0; i < off.Count; i++) { bool bad = Deep(Box(off[i]), Hull, out _) > .08f; for (int k = 0; k < off.Count && !bad; k++) bad = k != i && Deep(Box(off[i]), Box(off[k]), out _) > .08f; if (bad) n++; } return n; } }
        void Driven(Pose from, float dt)
        {
            level = road.In(from.position).y; { var p = In(from.position); if (seen && dt > 0 && t < Shake) { var d = p - fromWas; d.y = 0; pace = Mathf.Lerp(pace, Mathf.Min(d.magnitude / dt, 14), 1 - Mathf.Exp(-dt * 4)); push = Mathf.SmoothStep(0, 1, pace / Full); } seen = true; fromWas = p; }
            Vector3 f = from.rotation * Vector3.forward, r = from.rotation * Vector3.right; float k = Mathf.Clamp01(t / Shake), wave = t * 6.283f * 3.1f, swing = Mathf.Sin(wave) * (3 + 19 * k * k), roll = Mathf.Sin(wave + 1.1f) * (2 + 11 * k * k), go = Mathf.Max(0, t - Shake), out_ = Mathf.Clamp01(go / Off); out_ *= out_ * (3 - 2 * out_);
            float yaw = Mathf.Lerp(swing, swing_ * side * push, out_), lean = 12 * out_ * push; var way = from.position + f * (.5f * Launch / Off * go * go) + r * (Mathf.Sin(wave) * .07f * k * (1 - out_)); bool blocks = out_ > .45f;
            bike.root.gameObject.SetActive(true); bike.root.SetPositionAndRotation(way, Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, f)) * from.rotation * Quaternion.Euler(0, yaw, roll * (1 - out_) + 15 * side * (1 - push) * out_));
            bike.Fire(go > 0 ? blocks ? 0 : push : k > .3f && Mathf.Sin(t * 37) > .4f ? .6f : 0, dt); bike.Sound(go > 0 ? 1 + .6f * push : 1 + .35f * k * Mathf.Sin(t * 21), .85f, dt); bike.Roll(blocks ? 0 : (3 + 9 * out_) * push); bike.Tail(road, false); bike.Skid(road, k > .45f, blocks ? push : .14f * k * push, f * (Launch * go / Off), dt);
            if (go > .28f && !held) { held = true; bike.Whole(); } if (!screamed && k > .8f) { screamed = true; Hit?.Invoke(.5f); }
            // from here on it is on its own. How fast that is over the real ground tells its way since the last picture
            var now = In(bike.root.position); var speed = dt > 0 ? (now - was) / dt : Vector3.zero; was = now; if (go < Off) return; speed.y = 0; speed = Vector3.ClampMagnitude(speed.sqrMagnitude < .04f ? road.InWay(f) * Launch : speed, 18); float big = bike.root.lossyScale.x; middle = new Vector3(0, .6f, 0); var tips = Tips().Select(p => (p - middle) * big).ToArray();
            body = new Chunk(In(bike.root.TransformPoint(middle)), road.InTurn(bike.root.rotation), new Vector3(.42f, .55f, 1.35f) * big, tips) { speed = speed + Vector3.up * hop * push, spin = (Vector3.Cross(Vector3.up, speed.normalized) * over + Vector3.up * twist * side) * push + road.InWay(bike.root.forward) * side * 1.3f * (1 - push) }; bike.Skid(road, false, 0, Vector3.zero, dt); bike.Whole();
        }
        /// <summary>The corners it rolls over: wheels, grips, sides, nose, tail.</summary>
        static IEnumerable<Vector3> Tips()
        {
            const float a = 1.04f, b = -.84f; foreach (int s in new[] { -1, 1 }) foreach (var p in new[] { new Vector3(.12f, 0, a), new Vector3(.12f, 0, b), new Vector3(.1f, .62f, a + .3f), new Vector3(.1f, .62f, b - .3f), new Vector3(.36f, 1, .33f), new Vector3(.27f, .45f, 0), new Vector3(.22f, .75f, 1.4f), new Vector3(.26f, .86f, -1), new Vector3(.1f, 1.12f, .68f), new Vector3(.12f, .95f, -.4f) }) yield return new Vector3(p.x * s, p.y, p.z);
        }
        void Put(Transform o, Chunk c, Vector3 mid) => o.SetPositionAndRotation(Out(c.at - c.turn * mid * o.lossyScale.x), road.OutTurn(c.turn));
        void Thrown(float dt)
        {
            body.Step(dt); Put(bike.root, body, middle); bike.Fire(0, dt); bike.Sound(.5f, 0, dt); float since = t - Shake - Off; var hit = Out(body.Where);
            if (body.Blow > 1 && t - blowAt > .1f)
            {
                blowAt = t; blows++; Bang(hit, body.Blow); if (blows == 1) bike.Shatter();
                // only while it is still under way: when it tips over in the end and comes to lie, nothing jumps off any more
                float quick = new Vector2(body.speed.x, body.speed.z).magnitude; bool goes = push > .15f && quick > (since < 1.35f ? 1.1f : 2.5f); if (dents < 5) Dent(hit, body.Blow); if (goes) foreach (var p in on.Where(p => !p.wheel).OrderBy(p => (p.t.position - hit).sqrMagnitude).Take(body.Blow > 2 ? 2 : 1).ToList()) Loose(p, hit); if (goes && blows == 2) { var w = on.FirstOrDefault(p => p.t.name == "RadVorn"); if (w != null) Loose(w, hit); }
            }
            if (body.Scrape > 1.4f) { road.Sparks(hit, road.OutWay(body.speed) * .5f, 2); if (t - scrapeAt > 1.1f) { scrapeAt = t; Sfx.Play("scrape", hit); } } road.Draw(bike.root.name + " Kratzer", body.Scrape > .8f, hit + Vector3.up * .011f, Vector3.Cross(Vector3.up, road.OutWay(body.speed) + Vector3.forward * .001f), .1f, 14, new Color(0, 0, 0, .55f));
            // a thin smoke rises from the motor and grows less
            float thin = Mathf.Clamp01(1 - (since - .8f) / 6); if (since > .8f && thin > 0) { dustDue += dt * 9 * thin; if (dustDue > 1) { dustDue--; road.Smoke(At, Vector3.up * .5f, new Color(.5f, .52f, .55f, .4f), 1, .3f, .12f, 2); } }
        }
        void Bang(Vector3 at, float how) { Sfx.Play("crash", at); road.Sparks(at + Vector3.up * .03f, Vector3.up * 1.2f + road.OutWay(body.speed) * .4f, 10 + (int)(how * 9)); road.Smoke(at + Vector3.up * .05f, road.OutWay(body.speed) * .3f, new Color(.6f, .58f, .54f, .5f), 4, .4f, .15f, 1.2f); Hit?.Invoke(Mathf.Clamp01(how / 3)); }
        // ------------------------------------------------------------------ sheet metal gives way
        /// <summary>The frame gets a dent where it hits; its corners as well, so that it still lies on the ground.</summary>
        void Dent(Vector3 hit, float how)
        {
            dents++; var f = bike.root.Find("Rahmen"); if (!f) return; var mesh = f.GetComponent<MeshFilter>().sharedMesh; var v = mesh.vertices; float big = bike.root.lossyScale.x; Vector3 at = bike.root.InverseTransformPoint(hit), into = (new Vector3(0, .55f, at.z * .6f) - at).normalized * Mathf.Clamp(how * .055f, .05f, .15f); float side_ = at.x < 0 ? .05f : -.05f, first = dents == 1 ? push : 0;
            Vector3 Give(Vector3 p) { float d = (p - at).sqrMagnitude; var q = p + into * Mathf.Exp(-d / .11f); if (d < .5f) q += .014f * Mathf.Exp(-d / .2f) * new Vector3(Mathf.Sin(p.z * 23 + p.y * 9), Mathf.Sin(p.x * 21 + p.z * 17), Mathf.Sin(p.y * 25)); q.x += side_ * first * p.z * p.z; return q; }
            for (int i = 0; i < v.Length; i++) v[i] = Give(v[i]); mesh.vertices = v; mesh.RecalculateNormals(); mesh.RecalculateBounds(); var tips = body.Tips; for (int i = 0; i < tips.Length; i++) tips[i] = (Give(tips[i] / big + middle) - middle) * big;
        }
        /// <summary>A piece that is torn off is bent: bowed along its length, twisted, wavy, and pressed in where it was hit.</summary>
        void Crumple(Piece p, Vector3 hit)
        {
            var mesh = p.t.GetComponent<MeshFilter>().sharedMesh; var v = mesh.vertices; var h = p.half; int a = h.x >= h.y && h.x >= h.z ? 0 : h.y >= h.z ? 1 : 2, n = a == 0 ? h.y < h.z ? 1 : 2 : a == 1 ? h.x < h.z ? 0 : 2 : h.x < h.y ? 0 : 1, o = 3 - a - n; float In_(float x, float y) => x + (y - x) * (float)any.NextDouble(); float Way_() => any.Next(2) == 0 ? 1 : -1;
            float big = h[a], bow = In_(.2f, .36f) * Way_(), turn = In_(.25f, .55f) * Way_(), f1 = In_(0, 6), f2 = In_(0, 6), kink = In_(-.4f, .4f), fold = In_(.25f, .5f) * Way_(); var at = p.t.InverseTransformPoint(hit); at = Vector3.Max(-h, Vector3.Min(h, at)); var into = -at.normalized * .1f; if (p.t.name == "Sitz") { bow *= .4f; turn *= .4f; fold = 0; }
            Vector3 lo = Vector3.one * 9, hi = -lo; for (int i = 0; i < v.Length; i++)
            {
                var q = v[i]; float s = q[a] / big, w = q[o], d = (q - at).sqrMagnitude; q[n] += big * (bow * (s * s - .33f) + fold * Mathf.Max(0, s - kink) * .6f) + .02f * Mathf.Sin(w * 17 + s * 5 + f1) + .014f * Mathf.Sin(s * 11 + f2); q[a] -= big * s * s * s * bow * bow * .6f; float c = Mathf.Cos(turn * s), e = Mathf.Sin(turn * s), x = q[n], y = q[o]; q[n] = x * c - y * e; q[o] = x * e + y * c; q += into * Mathf.Exp(-d / .05f); v[i] = q; lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q);
            }
            var mid = (lo + hi) / 2; for (int i = 0; i < v.Length; i++) v[i] -= mid; mesh.vertices = v; mesh.RecalculateNormals(); mesh.RecalculateBounds(); p.t.position = p.t.TransformPoint(mid); p.half = (hi - lo) / 2;
        }
        /// <summary>For the test: how far the frame is dented, and the names of what came off.</summary>
        public int Dents => dents; public string Names => string.Join(", ", off.Select(p => p.t.name));
        void Loose(Piece p, Vector3 hit)
        {
            on.Remove(p); off.Add(p); if (!p.wheel) Crumple(p, hit); var mid = p.t.position; float big = p.t.lossyScale.x; var r = In(mid) - body.at; p.t.SetParent(road.Root, true); var h = Vector3.Max(p.half * big, Vector3.one * .012f); var tips = Chunk.Corners(h); if (p.wheel) { tips = new Vector3[36]; for (int i = 0; i < 36; i++) { float a = i / 2 * Mathf.PI / 9; tips[i] = new Vector3(i % 2 == 0 ? -h.x : h.x, Mathf.Sin(a) * h.y, Mathf.Cos(a) * h.z); } }
            var away = r; away.y = 0; p.body = new Chunk(In(mid), road.InTurn(p.t.rotation), h, tips, .35f, .5f) { speed = body.speed * .9f + Vector3.ClampMagnitude(Vector3.Cross(body.spin, r), 4) + away.normalized * .7f + Vector3.up * Random.Range(.25f, .6f) * Mathf.Min(3, body.Blow), spin = body.spin * .7f + Random.insideUnitSphere * 4 }; Last = t - Shake - Off;
        }
        public void Dispose() { foreach (var p in off) if (p.t) Object.Destroy(p.t.gameObject); }
    }
}
