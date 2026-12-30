using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Duell
{
    /// <summary>
    /// The people and animals of the spell and trap cards: own designs, made on the own computer (KI-Modelle/figuren) with a skeleton and movements.
    /// They lie in Resources/Figuren/name and take the place of the simple shape of the same name: a Part shows them by itself, every show stays as it is.
    /// </summary>
    public class Puppet : MonoBehaviour
    {
        class Kind { public GameObject model; public Texture2D skin; public AnimationClip[] clips; }
        static readonly Dictionary<string, Kind> kinds = new Dictionary<string, Kind>();
        /// <summary>Cards with figures of their own, so that they can be loaded before the card is played.</summary>
        static readonly Dictionary<string, string> cards = new Dictionary<string, string>
        {
            ["Ultimate Offering"] = "gruenling rotgeist", ["Reasoning"] = "denker", ["Upstart Goblin"] = "kobold", ["Goblin Thief"] = "dieb", ["Good Goblin Housekeeping"] = "putzer", ["Delinquent Duo"] = "frechrot frechblau", ["Fiend Comedian"] = "komiker",
            ["Solemn Judgment"] = "richter", ["Fusion Sage"] = "weiser", ["Messenger of Peace"] = "bote", ["Backup Soldier"] = "soldat", ["Exiled Force"] = "verbannter", ["Stray Lambs"] = "lammrosa lammblau", ["Black Garden"] = "gartenfigur"
        };
        public static IEnumerable<string> Names => cards.Values.SelectMany(v => v.Split(' ')).Distinct();
        /// <summary>What stands there when a figure is missing.</summary>
        static readonly Dictionary<string, string> plain = new Dictionary<string, string> { ["dieb"] = "kobold", ["putzer"] = "kobold", ["frechrot"] = "kobold", ["frechblau"] = "kobold", ["komiker"] = "kobold", ["weiser"] = "richter", ["verbannter"] = "soldat", ["lammrosa"] = "schaf", ["lammblau"] = "schaf" };
        public static string Plain(string name) => plain.TryGetValue(name, out var p) ? p : name;
        static HashSet<string> names; public static bool Has(string name) { names ??= new HashSet<string>(Names); return names.Contains(name) && Get(name) != null; }
        static Kind Get(string name)
        {
            if (kinds.TryGetValue(name, out var k) && (k == null || k.model)) return k; string dir = "Figuren/" + name + "/"; var g = Resources.Load<GameObject>(dir + "modell");
            return kinds[name] = g ? new Kind { model = g, skin = Resources.Load<Texture2D>(dir + "tex_0_def"), clips = Resources.LoadAll<AnimationClip>(dir + "modell").Where(c => !c.name.StartsWith("__")).ToArray() } : null;
        }
        /// <summary>A card with a figure comes into sight: its files are read in the background, so nothing stutters when it is played.</summary>
        public static void Warm(string card)
        {
            if (card == null || !cards.TryGetValue(card, out var l)) return; foreach (var n in l.Split(' ')) if (!kinds.ContainsKey(n) && warming.Add(n)) Resources.LoadAsync<GameObject>("Figuren/" + n + "/modell").completed += _ => Resources.LoadAsync<Texture2D>("Figuren/" + n + "/tex_0_def").completed += __ => Get(n);
        }
        static readonly HashSet<string> warming = new HashSet<string>();

        class Clip { public string name; public AnimationClip clip; public AnimationClipPlayable play; public float weight, time; }
        readonly List<Clip> clips = new List<Clip>(); PlayableGraph graph; AnimationMixerPlayable mix; Clip now; bool loop; float speed = 1; Transform upper, lower; Quaternion restUp, restLow; Vector3 down; public Material skin; Renderer[] shown;
        /// <summary>The place of the separate arm of the simple shape: where it points, the real arm points too.</summary>
        public Transform arm; float held;

        /// <summary>Puts the figure under a prop: 1 high, feet at 0, looking to -z like all props.</summary>
        public static Puppet Make(string name, Transform under)
        {
            var k = Get(name); var fit = new GameObject("Figur").transform; fit.SetParent(under, false); var p = fit.gameObject.AddComponent<Puppet>(); var hold = new GameObject("Mass").transform; hold.SetParent(fit, false); var g = Instantiate(k.model, hold, false); g.name = "modell";
            p.skin = new Material(Shader.Find("Duell/Solid")); p.skin.SetFloat("_Cull", 0); if (k.skin) p.skin.SetTexture("_BaseMap", k.skin); p.shown = g.GetComponentsInChildren<Renderer>(true); foreach (var r in p.shown) { r.sharedMaterials = r.sharedMaterials.Select(_ => p.skin).ToArray(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (r is SkinnedMeshRenderer s) { s.updateWhenOffscreen = true; s.quality = SkinQuality.Bone4; } }
            var all = g.GetComponentsInChildren<Transform>(true); Transform B(string n) => all.FirstOrDefault(t => t.name == n); p.upper = B("upperarm.R"); p.lower = B("forearm.R");
            // measured without the turns and sizes of whatever it hangs under
            Vector3 In(Vector3 w) => hold.InverseTransformPoint(w); Vector3 lo = Vector3.one * 1e9f, hi = -lo; foreach (var r in p.shown) { var m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh; if (!m) continue; var b = m.bounds; var at = r is SkinnedMeshRenderer q && q.rootBone && q.bones.Length > 0 ? r.transform.localToWorldMatrix : r.transform.localToWorldMatrix; for (int i = 0; i < 8; i++) { var c = In(at.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)))); lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c); } }
            float f = 1 / Mathf.Max(1e-5f, hi.y - lo.y); hold.localScale = Vector3.one * f; hold.localPosition = Quaternion.Euler(0, 180, 0) * (new Vector3(-(lo.x + hi.x) / 2, -lo.y, -(lo.z + hi.z) / 2) * f); hold.localRotation = Quaternion.Euler(0, 180, 0);
            if (p.upper && p.lower) { p.restUp = Quaternion.Inverse(hold.rotation) * p.upper.rotation; p.restLow = Quaternion.Inverse(hold.rotation) * p.lower.rotation; p.down = hold.InverseTransformDirection(p.lower.position - p.upper.position).normalized; }
            var a = g.GetComponentInChildren<Animator>(); if (!a) a = g.AddComponent<Animator>(); a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate; p.graph = PlayableGraph.Create("Figur"); p.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); p.mix = AnimationMixerPlayable.Create(p.graph, k.clips.Length);
            for (int i = 0; i < k.clips.Length; i++) { var c = k.clips[i]; var x = new Clip { name = c.name.Substring(c.name.LastIndexOf('|') + 1), clip = c, play = AnimationClipPlayable.Create(p.graph, c) }; p.graph.Connect(x.play, 0, p.mix, i); p.clips.Add(x); }
            AnimationPlayableOutput.Create(p.graph, "Figur", a).SetSourcePlayable(p.mix); p.graph.Play(); p.Play("idle", true); if (p.now != null) { p.now.weight = 1; p.now.time = Random.value * p.now.clip.length; } p.Step(0); return p;
        }
        /// <summary>idle, walk, summon (cheers), effect (gathers strength), attack, look, hit ...; what does not go round leads back to idle.</summary>
        public void Play(string name, bool round = false, float quick = 1) { var c = clips.Find(x => x.name == name); if (c == null || c == now && round && loop) { speed = quick; return; } now = c; loop = round; speed = quick; c.time = 0; }
        void Step(float dt)
        {
            if (now == null) return; now.time += dt * speed; if (now.time >= now.clip.length * .97f) { if (loop) now.time %= now.clip.length; else { Play("idle", true); if (now == null) return; } }
            float sum = 0; foreach (var c in clips) { if (c != now && c.weight > 0) c.time += dt; c.weight = Mathf.MoveTowards(c.weight, c == now ? 1 : 0, dt * 6); sum += c.weight; } for (int i = 0; i < clips.Count; i++) { mix.SetInputWeight(i, sum > 0 ? clips[i].weight / sum : clips[i] == now ? 1 : 0); clips[i].play.SetTime(Mathf.Min(clips[i].time, clips[i].clip.length)); } graph.Evaluate(0);
        }
        void LateUpdate()
        {
            Step(Time.deltaTime); if (!arm || !upper || !lower) return; var d = arm.localRotation * Vector3.down; held = Mathf.MoveTowards(held, d.y > -.93f ? 1 : 0, Time.deltaTime * 6); if (held <= 0) return;
            var hold = transform.GetChild(0); d = new Vector3(-d.x + .12f, d.y, -d.z).normalized; var q = Quaternion.FromToRotation(down, d); upper.rotation = Quaternion.Slerp(upper.rotation, hold.rotation * q * restUp, held); lower.rotation = Quaternion.Slerp(lower.rotation, hold.rotation * q * restLow, held);
        }
        public bool Seen { set { foreach (var r in shown) if (r) r.enabled = value; } }
        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); if (skin) Destroy(skin); }
    }
}
