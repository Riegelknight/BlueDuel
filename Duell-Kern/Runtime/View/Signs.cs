using System.Collections;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>Hangs over the other player's head: a rainbow bar with the life points on it. Above it stands never more than one sign, and it always means: it is up to this player. A turning point from above, it is their turn and nobody else is asked; a red exclamation mark, they hold up the game.</summary>
    public class HeadPlate
    {
        readonly Transform root; readonly TextMeshPro lp, stop; readonly Material bar; readonly Transform tip; readonly Mesh point; float shake, last = -1, gone; Vector3 at; bool placed;
        const float W = .56f, H = W / 4; static readonly int Size = Shader.PropertyToID("_Size"), Base = Shader.PropertyToID("_BaseColor");
        /// <summary>1 = the head of a person.</summary>
        readonly float tall;
        public HeadPlate(float tall = 1)
        {
            this.tall = tall; root = new GameObject("Schild").transform; bar = Fx.Mat(7, Look.Slate, 1); Fx.Quad("Balken", root, bar).transform.localScale = new Vector3(W, H, 1);
            lp = Look.Text(root, new Vector3(0, 0, -.004f), new Vector2(W, H * 1.6f), .15f, "", Color.white); lp.fontStyle = FontStyles.Bold; lp.outlineWidth = .3f; lp.outlineColor = Color.black;
            stop = Look.Text(root, new Vector3(0, .36f, -.004f), new Vector2(.3f, .46f), .4f, "!", Look.Hex("#FF2A20")); stop.fontStyle = FontStyles.Bold; stop.outlineWidth = .25f; stop.outlineColor = Color.black; stop.gameObject.SetActive(false);
            var g = new GameObject("Dran", typeof(MeshFilter), typeof(MeshRenderer)); tip = g.transform; tip.SetParent(root, false); g.GetComponent<MeshFilter>().sharedMesh = point = Spike(.026f, .05f, .05f); g.GetComponent<Renderer>().sharedMaterial = Look.Mat(Look.Hex("#BFE4FF")); g.SetActive(false);
        }
        /// <summary>A small slim crystal: four sides down to a point and four up. Pale blue, because red is for danger and for what is asked right now.</summary>
        static Mesh Spike(float half, float deep, float roof)
        {
            var v = new System.Collections.Generic.List<Vector3>(); for (int i = 0; i < 4; i++) { Vector3 a = Quaternion.Euler(0, i * 90, 0) * new Vector3(half, 0, 0), b = Quaternion.Euler(0, i * 90 + 90, 0) * new Vector3(half, 0, 0); v.AddRange(new[] { b, a, Vector3.down * deep, a, b, Vector3.up * roof }); }
            var m = new Mesh { name = "Dran" }; m.SetVertices(v); var f = new int[v.Count]; for (int i = 0; i < f.Length; i++) f[i] = i; m.SetTriangles(f, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        /// <summary>Where numbers for this player fly up.</summary>
        public Vector3 Point => Top + Vector3.up * .08f * root.localScale.y;
        class Word { public TextMeshPro t; public float age, time, high, y; public Vector3 full; }
        readonly System.Collections.Generic.List<Word> words = new System.Collections.Generic.List<Word>(); float lift;
        /// <summary>A number or a word above the bar: it hangs on it and grows with it, so from no distance the one covers the other. A newer one pushes the older ones up. high: the bar itself is .14.</summary>
        public void Say(string s, Color c, float high = .15f, float time = 2.2f) { var t = Look.Text(root, new Vector3(0, H, -.006f), new Vector2(high * 14, high * 1.6f), high, s, c); t.fontStyle = FontStyles.Bold; t.outlineWidth = .16f; t.outlineColor = Color.black; words.Add(new Word { t = t, time = time, high = high, y = H * .5f + .025f, full = t.transform.localScale }); Words(); }
        void Words()
        {
            float y = H * .5f + .025f; for (int i = words.Count - 1; i >= 0; i--)
            {
                var w = words[i]; w.age += Time.deltaTime; float k = w.age / w.time; if (k >= 1) { Object.Destroy(w.t.gameObject); words.RemoveAt(i); continue; } w.y = Mathf.Max(y, Mathf.Lerp(w.y, y + .05f * k, 1 - Mathf.Exp(-Time.deltaTime * 14)));
                w.t.transform.localPosition = new Vector3(0, w.y + w.high * .55f, -.006f); w.t.transform.localScale = w.full * Mathf.SmoothStep(.3f, 1, k * 6); w.t.alpha = k > .7f ? (1 - k) / .3f : 1; y = w.y + w.high * 1.1f;
            }
            lift = Mathf.MoveTowards(lift, words.Count > 0 ? y - H * .5f : 0, Clock.Delta * 1.5f);      // the sign for the turn makes room
        }
        /// <summary>The upper edge of the bar.</summary>
        public Vector3 Top => root.position + Vector3.up * H * .5f * root.localScale.y;
        /// <summary>Gold while all is well, orange below half, red when it gets serious, pulsing near the end.</summary>
        public static Color Tone(float v) { var c = v > 4000 ? Look.Gold : v > 2000 ? Look.Hex("#FF9A3C") : Look.Hex("#FF5540"); return v <= 1000 ? Color.Lerp(c, Color.white, Mathf.PingPong(Clock.Now * 2.4f, .6f)) : c; }
        /// <summary>holds: the game waits because of this player, a large red exclamation mark stands above the life points.</summary>
        /// <param name="on">it is their turn, and the next move is theirs</param>
        public void Tick(Pose head, Vector3 eye, float v, bool turn, bool holds = false, bool on = false)
        {
            Words(); on &= !holds; if (tip.gameObject.activeSelf != on) tip.gameObject.SetActive(on); if (on) { tip.localPosition = new Vector3(0, .15f + lift + .012f * Mathf.Sin(Clock.Now * 2.4f), 0); tip.localRotation = Quaternion.Euler(0, Clock.Now * 45 % 360, 0); }
            if (stop.gameObject.activeSelf != holds) stop.gameObject.SetActive(holds); if (holds) stop.transform.localPosition = new Vector3(0, .36f + lift, -.004f); if (holds) stop.transform.localScale = Vector3.one * .01f * (1 + .18f * Mathf.Sin(Clock.Now * 6));
            float far = Vector3.Distance(at, eye), big = placed ? Mathf.Clamp(far / 2.1f, .8f, Mathf.Max(2.2f, far * .22f)) : 1; var to = head.position + Vector3.up * (.27f * tall + H * .5f * big); at = placed ? Vector3.Lerp(at, to, 1 - Mathf.Exp(-Clock.Delta * 9)) : to; placed = true; if (last >= 0 && v < last - .5f) shake = 1; last = v; shake = Mathf.MoveTowards(shake, 0, Clock.Delta * 2.5f);
            root.position = at + Random.insideUnitSphere * shake * .02f; root.rotation = Quaternion.LookRotation(root.position - eye); root.localScale = Vector3.one * big * (1 - gone);
            string s = Mathf.RoundToInt(v).ToString(); if (lp.text != s) lp.text = s; lp.color = v <= 1000 ? Tone(v) : Color.white;
            bar.SetFloat(Size, Mathf.Clamp01(v / 8000)); bar.SetColor(Base, Color.Lerp(turn ? Look.Coral * 1.25f : Look.Slate, Color.white, shake * .8f));
        }
        /// <summary>1 = away.</summary>
        public float Gone { set { gone = value; } }
        public void Dispose() { if (bar) Object.Destroy(bar); if (point) Object.Destroy(point); if (root) Object.Destroy(root.gameObject); }
    }

    /// <summary>When the turn changes, a light flies over from the one player to the other, to where they really stand. Nothing stays on the floor: there is no fixed place any more once the duel runs.</summary>
    public class TurnSign
    {
        readonly FieldView field; readonly int me; int at = -1; public TurnSign(FieldView field, int me) { this.field = field; this.me = me; }
        Vector3 Chest(int p) => field.Raised ? field.PlayerPoint(p) : field.Under(p) + Vector3.up * .7f; Color Tone(int p) => p == me ? Stage.Hex("5fe3d6", 1.5f) : Stage.Hex("ff6a4a", 1.5f);
        /// <summary>first: nobody was on yet; the light wanders between both and takes its time to decide.</summary>
        public IEnumerator To(int p, bool first)
        {
            if (first) { int q = p; for (int i = 0; i < 6; i++) q = 1 - q; for (int i = 0; i < 6; i++) { Sfx.Play("tap", Chest(q)); yield return Jump(q, 1 - q, .13f + i * i * .011f, 1); q = 1 - q; } }
            else if (at >= 0 && at != p) yield return Jump(at, p, .38f, 4);
            at = p; Fx.Burst(field.Under(p) + Vector3.up * .05f, Tone(p), 30, .9f, .03f, .4f, 1.5f); Sfx.Play("turn", Chest(p));
        }
        IEnumerator Jump(int a, int b, float time, int n) => Fx.Over(time, t => { var x = Vector3.Lerp(Chest(a), Chest(b), t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * .55f * field.unit; Fx.Burst(x, Color.Lerp(Tone(a), Tone(b), t), n + 1, .1f, .05f, .02f, 0); });
        public void Off() => at = -1;
    }
}
