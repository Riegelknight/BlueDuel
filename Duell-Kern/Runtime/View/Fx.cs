using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>Short light effects in the room: rings, sparks, beams, rising numbers.</summary>
    public static class Fx
    {
        static ParticleSystem sparks;
        static readonly int Base = Shader.PropertyToID("_BaseColor"), Size = Shader.PropertyToID("_Size");
        public static Transform Eye;

        public static Material Mat(float form, Color c, float solid = .35f) { var m = new Material(Shader.Find("Duell/Glow")); m.SetFloat("_Form", form); m.SetColor(Base, c); m.SetFloat("_Solid", solid); return m; }
        public static GameObject Quad(string name, Transform parent, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad); g.name = name; var col = g.GetComponent<Collider>(); col.enabled = false; Object.Destroy(col);
            g.transform.SetParent(parent, false); g.GetComponent<Renderer>().sharedMaterial = m; return g;
        }
        static void Kill(GameObject g) { if (!g) return; Object.Destroy(g.GetComponent<Renderer>().sharedMaterial); Object.Destroy(g); }

        /// <summary>A ring that runs outwards, lying flat unless normal says otherwise.</summary>
        public static void Ring(Vector3 pos, float size, Color c, float time = .6f, Vector3? normal = null) { if (Runner.I) Runner.I.StartCoroutine(RingRun(pos, size, c, time, normal ?? Vector3.up)); }
        static IEnumerator RingRun(Vector3 pos, float size, Color c, float time, Vector3 normal)
        {
            var m = Mat(1, c); var g = Quad("Ring", null, m); g.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > .9f ? Vector3.forward : Vector3.up));
            for (float t = 0; t < 1; t += Time.deltaTime / time) { float e = 1 - (1 - t) * (1 - t); g.transform.localScale = Vector3.one * size * Mathf.Lerp(.2f, 1f, e); var k = c; k.a = c.a * (1 - t); m.SetColor(Base, k); yield return null; }
            Kill(g);
        }

        public static void Burst(Vector3 pos, Color c, int n, float speed, float size, float spread = .1f, float lift = .4f)
        {
            if (!sparks) sparks = MakeSparks();
            for (int i = 0; i < n; i++)
            {
                var d = Random.onUnitSphere;
                sparks.Emit(new ParticleSystem.EmitParams { position = pos + Random.insideUnitSphere * spread, velocity = d * speed * Random.Range(.3f, 1f) + Vector3.up * speed * lift, startColor = Color.Lerp(c, Color.white, Random.value * .4f), startSize = size * Random.Range(.4f, 1.2f), startLifetime = Random.Range(.4f, 1.1f) }, 1);
            }
        }
        static ParticleSystem rockets;
        /// <summary>A firework: a ball of sparks shoots out to this radius in metres, hangs there, sinks and goes out. The second colour is its core.</summary>
        public static void Firework(Vector3 pos, Color c, Color core, float radius)
        {
            if (!rockets) { rockets = MakeSparks(); rockets.name = "Feuerwerk"; var m = rockets.main; m.maxParticles = 900; m.gravityModifier = .05f; var v = rockets.limitVelocityOverLifetime; v.enabled = true; v.dampen = .13f; v.limit = .12f; }
            for (int i = 0; i < 130; i++) { bool inner = i >= 95; var d = Random.onUnitSphere; rockets.Emit(new ParticleSystem.EmitParams { position = pos, velocity = d * radius * (inner ? 2.6f : 5.4f) * Random.Range(.9f, 1.06f), startColor = Color.Lerp(inner ? core : c, Color.white, Random.value * .25f), startSize = Random.Range(.03f, .055f), startLifetime = Random.Range(1.1f, 1.9f) }, 1); }
            Ring(pos, radius * .9f, core, .3f, Eye ? Eye.position - pos : Vector3.up);
        }
        public static ParticleSystem MakeSparks(string name = "Funken", Transform on = null)
        {
            var g = new GameObject(name); g.SetActive(false); if (on) g.transform.SetParent(on, false); var p = g.AddComponent<ParticleSystem>();
            var m = p.main; m.simulationSpace = on ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World; m.maxParticles = 1500; m.playOnAwake = true; m.loop = true; m.gravityModifier = .06f;
            var e = p.emission; e.enabled = false; var s = p.shape; s.enabled = false;
            var z = p.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Mat(0, Color.white, .25f); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.SetActive(true); p.Play(); return p;
        }

        /// <summary>The line from an attacker to its target. It stands until End is called and does not depend on slow motion.</summary>
        public class Pointer
        {
            bool off; public void End() => off = true;
            public Pointer(System.Func<Vector3> from, System.Func<Vector3> to, float width, Color c) { if (Runner.I) Runner.I.StartCoroutine(Run(from, to, width, c)); }
            IEnumerator Run(System.Func<Vector3> from, System.Func<Vector3> to, float width, Color c)
            {
                var m = Mat(2, c, .3f); var h = new GameObject("Angriffslinie").transform; var q = new List<Transform>(); for (int i = 0; i < 3; i++) { var g = Quad("s", h, m).transform; g.localRotation = Quaternion.Euler(0, i * 60, 0); q.Add(g); }
                for (float up = 0, gone = 0; gone < 1; gone += off ? Clock.Delta / .12f : 0)
                {
                    up = Mathf.Min(1, up + Clock.Delta / .2f); var a = from(); var b = to(); h.SetPositionAndRotation(a, Quaternion.FromToRotation(Vector3.up, b - a)); float len = Vector3.Distance(a, b) * up;
                    foreach (var g in q) { g.localScale = new Vector3(width * (1 - gone), len, 1); g.localPosition = new Vector3(0, len / 2, 0); } yield return null;
                }
                Object.Destroy(m); Object.Destroy(h.gameObject);
            }
        }
        public static void Beam(Vector3 a, Vector3 b, float width, Color c, float time) { if (Runner.I) Runner.I.StartCoroutine(BeamRun(a, b, width, c, time)); }
        static IEnumerator BeamRun(Vector3 a, Vector3 b, float width, Color c, float time)
        {
            var m = Mat(2, c, .3f); var h = new GameObject("Strahl").transform; h.SetPositionAndRotation(a, Quaternion.FromToRotation(Vector3.up, b - a));
            float len = Vector3.Distance(a, b); var q = new List<Transform>();
            for (int i = 0; i < 3; i++) { var g = Quad("s", h, m).transform; g.localRotation = Quaternion.Euler(0, i * 60, 0); q.Add(g); }
            for (float t = 0; t < 1; t += Time.deltaTime / time)
            {
                float grow = Mathf.Clamp01(t * 4), w = width * (t > .7f ? (1 - t) / .3f : 1) * (1 + Mathf.Sin(Time.time * 60) * .08f);
                foreach (var g in q) { g.localScale = new Vector3(w, len * grow, 1); g.localPosition = new Vector3(0, len * grow / 2, 0); }
                yield return null;
            }
            Object.Destroy(m); Object.Destroy(h.gameObject);
        }

        /// <summary>A number or word that rises and fades, always readable for the player.</summary>
        public static void Say(Vector3 pos, string s, Color c, float height, float time = 1.4f, float rise = .25f) { if (Runner.I) Runner.I.StartCoroutine(SayRun(pos, s, c, height, time, rise)); }
        static IEnumerator SayRun(Vector3 pos, string s, Color c, float height, float time, float rise)
        {
            var t = Look.Text(null, pos, new Vector2(height * 14, height * 1.6f), height, s, c); t.fontStyle = FontStyles.Bold; var full = t.transform.localScale;
            for (float k = 0; k < 1; k += Time.deltaTime / time)
            {
                t.transform.position = pos + Vector3.up * rise * k; if (Eye) t.transform.rotation = Quaternion.LookRotation(t.transform.position - Eye.position);
                t.transform.localScale = full * Mathf.SmoothStep(.3f, 1f, k * 6); t.alpha = k > .7f ? (1 - k) / .3f : 1; yield return null;
            }
            Object.Destroy(t.gameObject);
        }

        /// <summary>All words that are meant for the player alone stand here: whose turn it is, what does not work and why, what to do at the fist bump. Clearly below the middle of the view, so that nothing covers what one looks at. It turns with the head but does not nod with it.</summary>
        public static Vector3 Place(float far = 1.6f) { var f = Vector3.ProjectOnPlane(Eye.forward, Vector3.up); if (f.sqrMagnitude < .01f) f = Vector3.ProjectOnPlane(Eye.up, Vector3.up); return Eye.position + (f.sqrMagnitude < .0001f ? Vector3.forward : f.normalized) * far + Vector3.down * ((Cockpit.On ? .34f : .17f) * far); }
        /// <summary>One size for these words, seen from 1.6 m; the change of turns is a little larger.</summary>
        public const float Small = .075f, Large = .1f;
        /// <summary>A short hint: why something does not work, or what is missing.</summary>
        public static void Note(string s, Color c, float time = 2.2f) => Tell(s, c, Small, time);
        /// <summary>The one announcement in front of the player. It stays with the gaze, long enough to read, and a new one takes the place of the old one.</summary>
        /// <summary>stay: as long as this is true the words do not fade.</summary>
        public static void Tell(string s, Color c, float height, float time, System.Func<bool> stay = null) { if (stay == null) shortTill = Time.time + time; if (Runner.I) Runner.I.StartCoroutine(TellRun(s, c, height, time, ++told, stay)); }
        static int told; static float shortTill;      // until then a short word stands there, and one that stays waits behind it
        static IEnumerator TellRun(string s, Color c, float height, float time, int nr, System.Func<bool> stay)
        {
            Vector3 Spot() => Place();
            if (!Eye) yield break; var t = Look.Text(null, Spot(), new Vector2(height * 20, height * 1.6f), height, s, c); t.fontStyle = FontStyles.Bold; t.outlineWidth = .16f; t.outlineColor = Color.black; var full = t.transform.localScale; var at = Spot(); float gone = 0;
            for (float k = 0; k < time && (gone < 1 || stay != null); k += Time.deltaTime)
            {
                if (!Eye) break; if (stay != null) { if (stay()) k = Mathf.Min(k, time - .4f); else k = Mathf.Max(k, time - .4f); } if (stay != null) gone = Mathf.MoveTowards(gone, Time.time < shortTill ? 1 : 0, Time.deltaTime / .15f); else if (nr != told) gone += Time.deltaTime / .15f; at = Vector3.Lerp(at, Spot(), 1 - Mathf.Exp(-Time.deltaTime * 3)); t.transform.SetPositionAndRotation(at, Quaternion.LookRotation(at - Eye.position));
                t.transform.localScale = full * Mathf.SmoothStep(.5f, 1, k / .22f); t.alpha = Mathf.Clamp01(k / .15f) * Mathf.Clamp01((time - k) / .4f) * (1 - Mathf.Clamp01(gone)); yield return null;
            }
            Object.Destroy(t.gameObject);
        }

        /// <summary>Small helper for all movements: calls step with 0..1.</summary>
        public static IEnumerator Over(float time, System.Action<float> step)
        {
            for (float t = 0; t < 1; t += Time.deltaTime / Mathf.Max(.01f, time)) { step(t); yield return null; }
            step(1);
        }
        public static float Ease(float t) => t * t * (3 - 2 * t);
    }

    /// <summary>All sounds are computed when the game starts, there are no sound files.</summary>
    public static class Sfx
    {
        const int Rate = 24000;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(); static AudioSource flat; static readonly System.Random rng = new System.Random(3);
        static float N() => (float)rng.NextDouble() * 2 - 1;
        static float S(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);
        static AudioClip Make(string name)
        {
            if (name.StartsWith("cry")) return Cry(name); float len = .3f; System.Func<float, float, float> f; float low = 0, low2 = 0, ph = 0;
            switch (name)      // f(time, part 0..1)
            {
                case "tap": len = .07f; f = (t, k) => S(1400 - 500 * k, t) * (1 - k) * .35f; break;
                case "draw": len = .28f; f = (t, k) => { low += (N() - low) * (.15f + k * .5f); return low * Mathf.Sin(k * Mathf.PI) * .8f; }; break;
                case "shuffle": len = .62f; f = (t, k) => { low += (N() - low) * .5f; return low * Mathf.Pow(Mathf.Abs(Mathf.Sin(k * Mathf.PI * 13)), 6) * Mathf.Sin(k * Mathf.PI) * .9f; }; break;
                case "place": len = .25f; f = (t, k) => (S(150 - 70 * k, t) * .9f + N() * .3f * Mathf.Exp(-k * 30)) * Mathf.Exp(-k * 7); break;
                case "summon": len = 1.3f; f = (t, k) => { low += (N() - low) * .06f; return (low * 2.2f + S(70 + 160 * k * k, t) * .35f + S(140 + 320 * k * k, t) * .2f) * Mathf.Sin(Mathf.Pow(k, .6f) * Mathf.PI) * .7f; }; break;
                case "activate": len = .9f; f = (t, k) => (S(523, t) + S(659, t) * Step(k, .12f) + S(784, t) * Step(k, .24f) + S(1046, t) * Step(k, .36f)) * .16f * (1 - k); break;
                case "attack": len = .45f; f = (t, k) => { low += (N() - low) * (.6f - k * .5f); return (low + S(320 - 240 * k, t) * .5f) * Mathf.Sin(Mathf.Sqrt(k) * Mathf.PI) * .7f; }; break;
                case "hit": len = .7f; f = (t, k) => { low += (N() - low) * .25f; return (low * 1.6f + S(95 - 50 * k, t)) * Mathf.Exp(-k * 6); }; break;
                case "destroy": len = .8f; f = (t, k) => { low += (N() - low) * (.7f - .6f * k); return low * Mathf.Exp(-k * 4) * (.7f + .3f * S(23, t)); }; break;
                case "damage": len = .6f; f = (t, k) => Mathf.Sign(S(190 - 90 * k, t)) * .18f * (1 - k) + S(60, t) * .4f * Mathf.Exp(-k * 5); break;
                case "heal": len = .7f; f = (t, k) => (S(660 + 440 * k, t) + S(990 + 660 * k, t) * .5f) * .22f * Mathf.Sin(k * Mathf.PI); break;
                case "negate": len = .5f; f = (t, k) => (S(330 - 160 * k, t) + S(347 - 160 * k, t)) * .3f * (1 - k); break;
                case "turn": len = .8f; f = (t, k) => (S(392, t) * (1 - Step(k, .4f)) + S(587, t) * Step(k, .4f)) * .3f * (1 - k * .8f); break;
                case "win": len = 2f; f = (t, k) => (S(523, t) + S(659, t) + S(784, t) + S(1046, t) * Step(k, .3f)) * .16f * Mathf.Min(1, k * 12) * (1 - k); break;
                case "heart": len = .55f; f = (t, k) => (S(58, t) * Mathf.Exp(-k * 14) + S(52, t) * Step(k, .38f) * Mathf.Exp(-Mathf.Max(0, k - .38f) * 16) * .8f) * 1.1f; break;
                case "triumph": len = 3.4f; f = (t, k) => { float a = 0; float[] hz = { 392, 523, 659, 784, 1046 }; float[] on = { 0, .1f, .2f, .3f, .42f }; for (int i = 0; i < 5; i++) { float e = Step(k, on[i]) * Mathf.Exp(-Mathf.Max(0, k - on[i]) * (i == 4 ? 2.2f : 4)); a += (S(hz[i], t) + S(hz[i] * 2.003f, t) * .45f + S(hz[i] * 3.01f, t) * .2f) * e; } return a * .15f * Mathf.Min(1, (1 - k) * 5); }; break;
                case "lose": len = 1.8f; f = (t, k) => (S(220 - 60 * k, t) + S(262 - 70 * k, t)) * .28f * (1 - k); break;
                // ---- the floor breaks (Abyss)
                case "snap": len = 1.1f; f = (t, k) => { float a = Mathf.Exp(-t * 60) + .55f * Mathf.Exp(-Mathf.Abs(t - .045f) * 90) + .4f * Mathf.Exp(-Mathf.Abs(t - .11f) * 70) + .2f * Mathf.Exp(-Mathf.Abs(t - .21f) * 60); low += (N() - low) * .06f; return N() * a * .9f + (low * 3 + S(58 - 20 * k, t) * .6f) * Mathf.Exp(-k * 6); }; break;
                case "collapse": len = 4.2f; f = (t, k) => { if (rng.NextDouble() < .0016f * (1 - k)) low2 = 1; low2 *= .9965f; low += (N() - low) * (.03f + .12f * low2); return low * (2.4f + 2.6f * low2) * Mathf.Min(1, k * 20) * Mathf.Pow(1 - k, 1.6f) + S(34 + 3 * S(.7f, t), t) * .5f * (1 - k) * Mathf.Min(1, k * 14); }; break;
                case "deep": len = 7f; f = (t, k) => { float g = 36 + 2 * S(.23f, t); ph += g / Rate; low += (N() - low) * (.012f + .008f * S(.4f, t)); return (Mathf.Sin(ph * 6.283f) * .4f + Mathf.Sin(ph * 6.283f * 1.06f) * .35f + Mathf.Sin(ph * 6.283f * 2.83f) * .06f + low * 5.5f) * .6f * Mathf.Min(1, k * 5) * Mathf.Min(1, (1 - k) * 4); }; break;
                case "plunge": len = 1.7f; f = (t, k) => { float a = .02f + .5f * k * k; low += (N() - low) * a; low2 += (low - low2) * a * 1.6f; float g = 95 * Mathf.Exp(-k * 1.4f); ph += g / Rate; return (low2 * 3.2f * k + Mathf.Sin(ph * 6.283f) * .45f * (1 - k)) * Mathf.Min(1, k * 15) * Mathf.Min(1, (1 - k) * 7); }; break;
                case "clunk": len = .5f; f = (t, k) => (N() * .6f * Mathf.Exp(-t * 130) + S(118, t) * .8f * Mathf.Exp(-t * 26) + S(1730, t) * .1f * Mathf.Exp(-t * 34) + Mathf.Sign(S(100, t)) * .08f * Mathf.Exp(-t * 14)); break;
                case "moan": len = 2.9f; f = (t, k) => { float a = 0; for (int i = 0; i < 4; i++) { float g = (96 + i * 23.7f) * (1 - .22f * k) * (1 + .03f * S(3.1f + i, t)); a += Mathf.Pow(.5f + .5f * Mathf.Sin(g * 6.283f * t + i * 2 + 1.4f * S(1.3f + i * .4f, t)), 5) - .25f; } low += (a * .5f + N() * .5f - low) * (.07f + .06f * Mathf.Sin(k * Mathf.PI)); low2 += (N() * a - low2) * .35f; return (low * 1.7f + low2 * .16f) * Mathf.Sin(Mathf.Pow(k, .8f) * Mathf.PI); }; break;
                case "lunge": len = .55f; f = (t, k) => { float g = 140 + 620 * k * k; ph += g / Rate; low += (N() - low) * (.1f + .6f * k); return ((Mathf.Repeat(ph, 1) - .5f) * .35f + (Mathf.Repeat(ph * 1.37f, 1) - .5f) * .3f + low * .9f) * k * k * Mathf.Min(1, (1 - k) * 30); }; break;
                case "slam": len = 2.4f; f = (t, k) => { low += (N() - low) * (.7f * Mathf.Exp(-t * 30) + .025f); return low * (1.4f * Mathf.Exp(-t * 26) + 4.5f * Mathf.Exp(-t * 3.2f)) + S(44 - 14 * k, t) * 1.2f * Mathf.Exp(-t * 4.5f); }; break;
                // ---- effects
                case "boom": len = 1.5f; f = (t, k) => { low += (N() - low) * (.35f * Mathf.Exp(-k * 5) + .02f); return (low * 2.6f + S(62 - 30 * k, t) * 1.1f) * Mathf.Exp(-k * 4.5f); }; break;
                case "rock": len = .75f; f = (t, k) => { low += (N() - low) * .09f; return low * 3f * (.55f + .45f * Mathf.Abs(S(11 + 6 * k, t))) * Mathf.Sin(Mathf.Sqrt(k) * Mathf.PI); }; break;
                case "motor": len = 1; f = (t, k) => { float o = 0; for (int h = 1; h < 9; h++) o += (S(46 * h, t) + S(46 * h + 1, t) * .6f) / h * (h % 2 == 0 ? 1.1f : .8f); return o * .17f * (.85f + .15f * S(23, t)) + (S(610, t) + S(613, t)) * .035f; }; break;      // whole numbers of swings in one second: it can go round and round
                case "screech": len = 1.9f; f = (t, k) => { ph += (1240 - 420 * k + 55 * Mathf.Sin(t * 43) + N() * 260) / Rate; low += (N() - low) * .5f; return (Mathf.Sin(ph * 6.283f) * .26f + Mathf.Sin(ph * 9.42f) * .13f + low * .4f) * Mathf.Min(1, t * 9) * Mathf.Pow(1 - k, .8f); }; break;
                case "crash": len = 1.2f; f = (t, k) => { low += (N() - low) * (.75f * Mathf.Exp(-t * 14) + .06f); float o = 0; for (int i = 0; i < 6; i++) o += S(171 + 137 * i + 41 * i * i, t) * Mathf.Exp(-t * (7 + 3 * i)); return low * 1.5f * Mathf.Exp(-t * 7) + o * .17f + S(66 - 20 * k, t) * .7f * Mathf.Exp(-t * 11); }; break;
                case "scrape": len = 1.3f; f = (t, k) => { low += (N() - low) * .62f; low2 += (low - low2) * .18f; return (low - low2) * (.55f + .3f * S(31, t) + .15f * S(47, t)) * Mathf.Min(1, t * 14) * (1 - k) + S(1480 + 90 * Mathf.Sin(t * 19), t) * .035f * (1 - k); }; break;
                case "puff": len = .55f; f = (t, k) => { low += (N() - low) * (.34f - .26f * k); return (low * 1.5f + S(78 - 30 * k, t) * .4f) * Mathf.Min(1, t * 60) * Mathf.Exp(-k * 5); }; break;
                case "wind": len = 1.7f; f = (t, k) => { float a = .04f + .09f * (.5f + .5f * S(.9f, t)); low += (N() - low) * a; low2 += (low - low2) * a * 2; return low2 * 5f * Mathf.Sin(k * Mathf.PI); }; break;
                case "storm": len = 2.6f; f = (t, k) => { float a = .05f + .1f * (.5f + .5f * S(1.6f + k, t)); low += (N() - low) * a; low2 += (low - low2) * a * 2; return (low2 * 5.5f + S(48 + 5 * S(3, t), t) * .25f) * Mathf.Sin(Mathf.Pow(k, .6f) * Mathf.PI); }; break;
                case "wave": len = 2.3f; f = (t, k) => { low += (N() - low) * (.05f + .4f * k * k); return low * 2f * Mathf.Sin(Mathf.Pow(k, 1.4f) * Mathf.PI) + S(70, t) * .15f * k * (1 - k) * 4; }; break;
                case "magic": len = .95f; f = (t, k) => { float a = 0; for (int i = 0; i < 5; i++) a += S(880 * Mathf.Pow(1.189f, i * 2), t) * Mathf.Exp(-Mathf.Max(0, k - i * .11f) * 9) * Step(k, i * .11f); return a * .13f; }; break;
                case "holy": len = 1.9f; f = (t, k) => (S(392, t) + S(494, t) + S(587, t) + S(784, t) * .6f + S(785.5f, t) * .4f + S(1175, t) * .25f * k) * .13f * Mathf.Sin(Mathf.Pow(k, .55f) * Mathf.PI); break;
                case "synchro": len = 1.7f; f = (t, k) => { float g = 262 * Mathf.Pow(4, k * k); ph += g / Rate; return (Mathf.Sin(ph * 6.283f) + Mathf.Sin(ph * 6.283f * 1.5f) * .6f + Mathf.Sin(ph * 6.283f * 2.01f) * .4f) * .2f * Mathf.Sin(Mathf.Pow(k, .8f) * Mathf.PI); }; break;
                case "ghost": len = 1.7f; f = (t, k) => { float g = 330 + 90 * S(.8f, t) + 9 * S(6, t); ph += g / Rate; low += (N() - low) * .12f; return (Mathf.Sin(ph * 6.283f) * .28f + Mathf.Sin(ph * 6.283f * 1.013f) * .2f + low * .35f) * Mathf.Sin(k * Mathf.PI); }; break;
                case "dark": len = 1.2f; f = (t, k) => { low += (N() - low) * .05f; return (S(82 - 24 * k, t) + S(87 - 25 * k, t) + S(116 - 30 * k, t) * .5f) * .3f * Mathf.Sin(Mathf.Sqrt(k) * Mathf.PI) + low * k * (1 - k) * 3; }; break;
                case "vortex": len = 1.4f; f = (t, k) => { float a = .1f + .25f * (.5f + .5f * S(5 + 14 * k, t)); low += (N() - low) * a; return (low * .9f + S(60 + 70 * k, t) * .3f) * Mathf.Sin(k * Mathf.PI); }; break;
                case "blackhole": len = 3f; f = (t, k) => { low += (N() - low) * (.03f + .08f * k); float g = 38 + 14 * S(.7f, t) + 26 * k; ph += g / Rate; return (Mathf.Sin(ph * 6.283f) * .55f + Mathf.Sin(ph * 12.566f) * .22f + low * 2.2f * (.5f + .5f * S(3 + 9 * k, t))) * Mathf.Min(1, k * 5) * Mathf.Min(1, (1 - k) * 4); }; break;
                case "warp": len = 1f; f = (t, k) => { float g = 900 * Mathf.Exp(-k * 3.2f) + 60; ph += g / Rate; return (Mathf.Sin(ph * 6.283f + 2.4f * S(37, t)) * .4f) * Mathf.Sin(Mathf.Sqrt(k) * Mathf.PI); }; break;
                case "teleport": len = .9f; f = (t, k) => { float g = 200 + 2200 * k * k; ph += g / Rate; return Mathf.Sin(ph * 6.283f) * (.5f + .5f * S(28, t)) * .35f * Mathf.Sin(k * Mathf.PI); }; break;
                case "psychic": len = 1f; f = (t, k) => { float g = 520 + 160 * S(9, t); ph += g / Rate; return (Mathf.Sin(ph * 6.283f) + Mathf.Sin(ph * 6.283f * 1.41f) * .7f) * .22f * Mathf.Sin(k * Mathf.PI); }; break;
                case "control": len = 1f; f = (t, k) => { float g = 300 - 120 * k + 40 * S(5, t); ph += g / Rate; return (Mathf.Sin(ph * 6.283f) + S(150, t) * .5f) * .28f * Mathf.Sin(k * Mathf.PI); }; break;
                case "fire": len = 1.3f; f = (t, k) => { low += (N() - low) * .13f; float c0 = rng.NextDouble() < .004 ? 1 : 0; low2 = Mathf.Max(low2 * .985f, c0); return (low * 1.5f + N() * low2 * .5f) * Mathf.Sin(Mathf.Pow(k, .45f) * Mathf.PI); }; break;
                case "ice": len = .95f; f = (t, k) => { float a = 0; for (int i = 0; i < 6; i++) a += S(1900 + 437 * i, t) * Mathf.Exp(-Mathf.Max(0, k - i * .09f) * 16) * Step(k, i * .09f); return a * .12f + N() * .12f * Mathf.Exp(-k * 9); }; break;
                case "glass": len = .8f; f = (t, k) => { float a = 0; for (int i = 0; i < 7; i++) a += S(2300 + 613 * i, t) * Mathf.Exp(-Mathf.Max(0, k - i * .05f) * 20) * Step(k, i * .05f); return a * .11f + N() * .45f * Mathf.Exp(-k * 22); }; break;
                case "thunder": len = 1.7f; f = (t, k) => { low += (N() - low) * (.6f * Mathf.Exp(-k * 9) + .035f); return low * (1.1f * Mathf.Exp(-k * 14) + 3.2f * Mathf.Exp(-k * 3.5f) * (.6f + .4f * S(7, t))); }; break;
                case "slash": len = .34f; f = (t, k) => { low += (N() - low) * (.85f - .6f * k); return (N() - low) * .4f * Mathf.Sin(Mathf.Sqrt(k) * Mathf.PI) + S(2600 - 900 * k, t) * .1f * (1 - k); }; break;
                case "shield": len = .9f; f = (t, k) => (S(440, t) + S(660, t) * .7f + S(1108, t) * .4f) * .24f * Mathf.Exp(-k * 3.4f) * Mathf.Min(1, k * 25); break;
                case "chain": len = .5f; f = (t, k) => { float q = Mathf.Repeat(k * 6, 1); return (S(3100, t) + S(4270, t) * .7f + N() * .4f) * .22f * Mathf.Exp(-q * 9) * (1 - k * .5f); }; break;
                case "coin": len = .75f; f = (t, k) => (S(2093, t) * Mathf.Exp(-k * 7) + S(2794, t) * Step(k, .1f) * Mathf.Exp(-Mathf.Max(0, k - .1f) * 6)) * .28f; break;
                case "bell": len = 2f; f = (t, k) => (S(523, t) + S(1046.5f, t) * .6f + S(1256, t) * .45f + S(1570, t) * .3f + S(262, t) * .5f) * .22f * Mathf.Exp(-k * 4.2f); break;
                case "gears": len = 1.1f; f = (t, k) => { float q = Mathf.Repeat(k * 13, 1); low += (N() - low) * .3f; return (low + S(210, t) * .5f) * Mathf.Exp(-q * 7) * .8f + S(55, t) * .15f; }; break;
                case "horn": len = 1.1f; f = (t, k) => { float g = k < .3f ? 262 : 392, a = 0; for (int i = 1; i < 6; i++) a += S(g * i, t) / i; return a * .2f * Mathf.Min(1, k * 15) * Mathf.Min(1, (1 - k) * 5); }; break;
                case "drum": len = 1.2f; f = (t, k) => { float q = Mathf.Repeat(k * 8, 1); low += (N() - low) * .5f; return (S(130 - 60 * q, t) + low * .7f) * Mathf.Exp(-q * 6) * .7f; }; break;
                case "charge": len = .6f; f = (t, k) => { float g = 160 + 900 * k * k; ph += g / Rate; return (Mathf.Sin(ph * 6.283f) + N() * .15f) * .35f * k * Mathf.Min(1, (1 - k) * 12); }; break;
                case "power": len = 1f; f = (t, k) => { float g = 110 * Mathf.Pow(4, k); ph += g / Rate; float a = Mathf.Repeat(ph, 1) * 2 - 1; low += (a - low) * .25f; return low * .4f * Mathf.Sin(Mathf.Sqrt(k) * Mathf.PI); }; break;
                case "shrink": len = .8f; f = (t, k) => { float g = 380 + 1300 * k + 60 * S(16, t); ph += g / Rate; return Mathf.Sin(ph * 6.283f) * .33f * (1 - k * .7f); }; break;
                case "fall": len = .9f; f = (t, k) => { float g = 1250 - 950 * k; ph += g / Rate; return Mathf.Sin(ph * 6.283f) * .25f * Mathf.Min(1, k * 12) * (1 - k * .4f); }; break;
                case "spring": len = .7f; f = (t, k) => { float g = 190 + 170 * k + 70 * S(24, t) * (1 - k); ph += g / Rate; return Mathf.Sin(ph * 6.283f) * .5f * (1 - k); }; break;
                case "poof": len = .4f; f = (t, k) => { low += (N() - low) * (.3f - .22f * k); return low * 1.9f * Mathf.Exp(-k * 5) * Mathf.Min(1, k * 25); }; break;
                case "plop": len = .13f; f = (t, k) => { float g = 260 + 700 * k; ph += g / Rate; return Mathf.Sin(ph * 6.283f) * .5f * Mathf.Sin(k * Mathf.PI); }; break;
                case "dig": len = .32f; f = (t, k) => { low += (N() - low) * .35f; return low * 1.3f * Mathf.Sin(Mathf.Sqrt(k) * Mathf.PI) * (.6f + .4f * S(40, t)); }; break;
                case "dice": len = .7f; f = (t, k) => { float q = Mathf.Repeat(Mathf.Sqrt(k) * 6, 1); return (N() * .5f + S(1150, t)) * .4f * Mathf.Exp(-q * 13); }; break;
                case "page": len = .5f; f = (t, k) => { low += (N() - low) * .55f; return (N() - low) * .3f * Mathf.Sin(k * Mathf.PI) * (.5f + .5f * S(13, t)); }; break;
                case "grow": len = 1.1f; f = (t, k) => { float g = 180 + 260 * k + 25 * S(11, t); ph += g / Rate; low += (N() - low) * .2f; return (Mathf.Sin(ph * 6.283f) * .28f + low * .35f * (.5f + .5f * S(17, t))) * Mathf.Sin(k * Mathf.PI); }; break;
                case "roar": len = 1.7f; f = (t, k) => { float g = 82 + 45 * Mathf.Sin(k * Mathf.PI) + 9 * S(23, t); ph += g / Rate; float a = Mathf.Repeat(ph, 1) * 2 - 1; low += (a + N() * .8f - low) * .16f; return low * 1.25f * (.75f + .25f * S(29, t)) * Mathf.Sin(Mathf.Pow(k, .5f) * Mathf.PI); }; break;
                case "burp": len = .55f; f = (t, k) => { float g = 95 - 25 * k; ph += g / Rate; float a = Mathf.Repeat(ph, 1) < .3f ? 1 : -.4f; low += (a - low) * .18f; return low * .8f * (.6f + .4f * S(31, t)) * Mathf.Sin(Mathf.Sqrt(k) * Mathf.PI); }; break;
                case "giggle": len = .8f; f = (t, k) => { float q = Mathf.Repeat(k * 5, 1); float g = 620 + 160 * (1 - q) - 90 * k; ph += g / Rate; return (Mathf.Sin(ph * 6.283f) + Mathf.Sin(ph * 12.566f) * .5f) * .27f * Mathf.Sin(q * Mathf.PI); }; break;
                case "sheep": len = .95f; f = (t, k) => { float g = 390 - 50 * k + 24 * S(11, t); ph += g / Rate; float a = Mathf.Repeat(ph, 1) * 2 - 1; low += (a - low) * .4f; return low * .4f * (.55f + .45f * S(11, t)) * Mathf.Sin(Mathf.Pow(k, .5f) * Mathf.PI); }; break;
                case "alarm": len = 1.6f; f = (t, k) => { float g = 620 + 260 * S(1.9f, t); ph += g / Rate; return Mathf.Sin(ph * 6.283f) * .28f * Mathf.Min(1, (1 - k) * 6) * Mathf.Min(1, k * 12); }; break;
                default: len = .12f; f = (t, k) => S(880, t) * (1 - k) * .3f; break;
            }
            int n = (int)(len * Rate); var d = new float[n]; for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)Rate, i / (float)n), -1, 1) * (name == "motor" ? 1 : Mathf.Min(1, (n - i) / 200f));
            var c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(d, 0); return c;
        }
        // A shouted word: a rough throat tone through three moving resonances (vowels), hisses and stops between them. start, length, F1, F2, F3, pitch, loudness
        static readonly float[][] army = { new[] { .03f, .15f, 480, 1650, 2500, 165, .7f }, new[] { .3f, .34f, 720, 1650, 2550, 235, 1.1f }, new[] { .73f, .3f, 330, 850, 2350, 175, .75f } };
        static readonly float[][] armyEn = { new[] { .02f, .1f, 380, 1900, 2600, 170, .6f }, new[] { .16f, .1f, 350, 2100, 2800, 180, .6f }, new[] { .34f, .28f, 520, 900, 2450, 240, 1.1f }, new[] { .72f, .12f, 480, 1500, 2500, 185, .6f }, new[] { .88f, .14f, 480, 1600, 2500, 165, .6f } };
        static AudioClip Cry(string name)
        {
            bool de = name == "cry.de"; var say = de ? army : armyEn; float len = 1.12f; int n = (int)(len * Rate); var d = new float[n]; var y1 = new float[3]; var y2 = new float[3]; float ph = 0, was = 0, f1 = 500, f2 = 1500, f3 = 2500, pitch = 170, loud = 0;
            // hisses: start, length, brightness, loudness
            var hiss = de ? new[] { new[] { 0f, .04f, .3f, .1f }, new[] { .19f, .1f, .75f, .22f }, new[] { .69f, .035f, .6f, .3f } } : new[] { new[] { .3f, .05f, .5f, .12f }, new[] { .62f, .09f, .9f, .2f }, new[] { 1.03f, .07f, .9f, .16f } };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, want = 0; foreach (var s in say) if (t >= s[0] && t < s[0] + s[1]) { float e = 1 - Mathf.Exp(-1f / Rate * 45); f1 += (s[2] - f1) * e; f2 += (s[3] - f2) * e; f3 += (s[4] - f3) * e; pitch += (s[5] * (1.08f - .16f * (t - s[0]) / s[1]) - pitch) * e; want = s[6]; }
                loud += (want - loud) * (1 - Mathf.Exp(-1f / Rate * (want > loud ? 110 : 50))); ph += pitch * (1 + .012f * N()) / Rate; ph -= Mathf.Floor(ph); float glot = ph < .55f ? Mathf.Sin(ph / .55f * Mathf.PI) : -.35f, x = (glot - was) * 2.2f + glot * .12f + N() * .05f; was = glot; float o = 0;
                for (int k = 0; k < 3; k++) { float f = k == 0 ? f1 : k == 1 ? f2 : f3, bw = k == 0 ? 90 : k == 1 ? 120 : 190, r = Mathf.Exp(-Mathf.PI * bw / Rate), c = 2 * r * Mathf.Cos(2 * Mathf.PI * f / Rate); float y = x * (1 - r) * 6 + c * y1[k] - r * r * y2[k]; y2[k] = y1[k]; y1[k] = y; o += y * (k == 0 ? 1 : k == 1 ? .8f : .45f); }
                d[i] = o * loud; foreach (var h in hiss) if (t >= h[0] && t < h[0] + h[1]) { float z = N(); low3 += (z - low3) * (1 - h[2] * .7f); d[i] += (z - low3) * h[3] * Mathf.Sin((t - h[0]) / h[1] * Mathf.PI); }
            }
            float top = .01f; foreach (float v in d) top = Mathf.Max(top, Mathf.Abs(v)); for (int i = 0; i < n; i++) d[i] = (float)System.Math.Tanh(d[i] / top * 1.9f) * .85f * Mathf.Min(1, (n - i) / 600f); var a = AudioClip.Create(name, n, 1, Rate, false); a.SetData(d, 0); return a;
        }
        static float low3;
        static float Step(float k, float a) => Mathf.Clamp01((k - a) * 30);
        public static readonly string[] Names = "motor screech puff crash scrape concrete snap collapse deep echo plunge clunk moan lunge slam heart doom triumph win lose turn boom rock wind storm wave magic holy synchro ghost dark vortex blackhole warp teleport psychic control fire ice glass thunder slash shield chain coin bell gears horn drum charge power shrink fall spring poof plop dig dice page grow roar burp giggle sheep alarm cry.de cry.en tap draw shuffle place summon activate attack hit destroy damage heal negate".Split(' ');
        /// <summary>Computes the sounds one by one while nothing happens, so that no effect has to wait for its noise.</summary>
        public static System.Collections.IEnumerator Warm() { foreach (var n in Names) { if (!clips.TryGetValue(n, out var c) || !c) clips[n] = Make(n); yield return null; } }
        /// <summary>For a sound that goes on.</summary>
        public static AudioClip Clip(string name) { if (!clips.TryGetValue(name, out var c) || !c) clips[name] = c = Make(name); return c; }
        static readonly Dictionary<string, float> last = new Dictionary<string, float>();
        public static void Play(string name, Vector3? at = null)
        {
            float v = Settings.Now.sound; if (v <= 0 || !Application.isPlaying) return; if (last.TryGetValue(name, out float l) && Mathf.Abs(Time.time - l) < .045f) return; last[name] = Time.time;
            if (!clips.TryGetValue(name, out var c)) clips[name] = c = Make(name);
            if (at.HasValue) AudioSource.PlayClipAtPoint(c, at.Value, v);
            else { if (!flat) { flat = new GameObject("Ton").AddComponent<AudioSource>(); flat.spatialBlend = 0; } flat.PlayOneShot(c, v); }
        }
    }
}
