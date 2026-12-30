using System.Threading.Tasks;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Quiet music under the duel, computed like all other sounds. Four tracks of the same length run at the same time; the state of the duel decides which can be heard:
    /// a soft carpet, a bass in the battle phase, drums when it gets tight, and high strings near the end.
    /// </summary>
    public class Music : MonoBehaviour
    {
        public const int Rate = 22050, Tracks = 4; const float Beat = 60f / 84, Length = 32 * Beat;
        /// <summary>0 calm, 1 battle, 2 tight, 3 the last moments; below 0 silence.</summary>
        public int mood = -1;
        readonly AudioSource[] src = new AudioSource[Tracks]; Task<float[][]> work; bool runs;
        static readonly float[] loud = { .5f, .42f, .5f, .3f };
        // eight bars: D minor, B flat, F, C, D minor, B flat, G minor, A
        static readonly int[] root = { 38, 34, 41, 36, 38, 34, 43, 45 }; static readonly int[][] chord = { new[] { 62, 65, 69 }, new[] { 62, 65, 70 }, new[] { 60, 65, 69 }, new[] { 60, 64, 67 }, new[] { 62, 65, 69 }, new[] { 62, 65, 70 }, new[] { 62, 67, 70 }, new[] { 61, 64, 69 } };

        static float Hz(float n) => 440 * Mathf.Pow(2, (n - 69) / 12);
        public static float[][] Compute()
        {
            int n = (int)(Length * Rate); var d = new float[Tracks][]; for (int i = 0; i < Tracks; i++) d[i] = new float[n]; var rng = new System.Random(7); float N() => (float)rng.NextDouble() * 2 - 1;
            // a note may ring on over the end: it goes on at the beginning, so the loop has no seam
            void Note(int track, float at, float len, System.Func<float, float> f) { int a = (int)(at * Rate), m = (int)(len * Rate); var t = d[track]; for (int i = 0; i < m; i++) t[(a + i) % n] += f(i / (float)Rate) * Mathf.Min(1, (m - i) / 300f); }
            float bar = 4 * Beat;
            for (int b = 0; b < 8; b++)
            {
                float at = b * bar;
                // carpet: every tone three times, slightly out of tune, swelling and fading into the next bar
                foreach (int k in new[] { chord[b][0], chord[b][1], chord[b][2], root[b] + 12 }) { float h = Hz(k), len = bar * 1.45f, p = (float)rng.NextDouble() * 6; Note(0, at, len, t => { float e = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / len)); float s = 0; for (int q = -1; q < 2; q++) { float w = 6.2832f * h * (1 + q * .0032f) * t + q * 2 + p; s += Mathf.Sin(w) + Mathf.Sin(w * 2) * .28f + Mathf.Sin(w * 3) * .1f; } return s * e * e * .045f; }); }
                // bass: eighths on the root, every fourth one stronger
                for (int i = 0; i < 8; i++) { float h = Hz(root[b] + (i == 7 ? 7 : 0)), v = i % 4 == 0 ? 1 : .62f; Note(1, at + i * Beat / 2, .42f, t => { float w = 6.2832f * h * t; return (Mathf.Sin(w) + Mathf.Sin(w * 2) * .5f + Mathf.Sin(w * 3) * .3f + Mathf.Sin(w * 4) * .14f) * Mathf.Min(1, t * 90) * Mathf.Exp(-t * 7) * .34f * v; }); }
                // big drums
                foreach (var x in b % 4 == 3 ? new[] { 0f, 1.5f, 2, 2.5f, 3, 3.25f, 3.5f, 3.75f } : new[] { 0f, 1.5f, 2, 3.5f }) { float v = x == 0 ? 1 : x == 2 ? .8f : .55f, low = 0, ph = 0; Note(2, at + x * Beat, .9f, t => { ph += (52 + 75 * Mathf.Exp(-t * 28)) / Rate; low += (N() - low) * .22f; return (Mathf.Sin(ph * 6.2832f) * Mathf.Exp(-t * 6) + low * .8f * Mathf.Exp(-t * 34)) * .62f * v; }); }
                // strings: quick broken chord, two octaves up
                for (int i = 0; i < 16; i++) { float h = Hz(chord[b][new[] { 0, 1, 2, 1 }[i % 4]] + (i % 8 > 3 ? 12 : 0)), v = i % 4 == 0 ? 1 : .6f; Note(3, at + i * Beat / 4, .34f, t => { float w = 6.2832f * h * t, s = 0; for (int q = 1; q < 6; q++) s += Mathf.Sin(w * q * (1 + q * .0004f)) / (q * q * .7f); return s * Mathf.Min(1, t * 120) * Mathf.Exp(-t * 9) * .2f * v; }); }
            }
            foreach (var t in d) { float top = .001f; foreach (float v in t) top = Mathf.Max(top, Mathf.Abs(v)); for (int i = 0; i < n; i++) t[i] *= .9f / top; } return d;
        }
        void Start() { work = Task.Run(Compute); }
        void Update()
        {
            if (!runs)
            {
                if (work == null || !work.IsCompleted) return; if (work.IsFaulted) { Debug.LogWarning("[Duell] Musik: " + work.Exception?.Message); work = null; return; }
                var d = work.Result; work = null; runs = true; double at = AudioSettings.dspTime + .3; for (int i = 0; i < Tracks; i++) { var c = AudioClip.Create("Musik " + i, d[i].Length, 1, Rate, false); c.SetData(d[i], 0); var s = src[i] = gameObject.AddComponent<AudioSource>(); s.clip = c; s.loop = true; s.spatialBlend = 0; s.volume = 0; s.priority = 0; s.PlayScheduled(at); }
            }
            bool on = Settings.Now.song && mood >= 0; float all = Settings.Now.sound * .34f, dt = Clock.Delta;
            for (int i = 0; i < Tracks; i++) src[i].volume = Mathf.MoveTowards(src[i].volume, on && (i == 0 || i <= mood) ? loud[i] * all : 0, dt * (on ? .09f : .2f));
        }
        void OnDestroy() { foreach (var s in src) if (s && s.clip) Destroy(s.clip); }
    }
}
