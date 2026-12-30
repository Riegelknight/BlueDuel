using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Duell
{
    /// <summary>
    /// A 3D monster on the field. Most models only bring a skeleton, so the states are posed here on the bones:
    /// standing, defence, attack, being hit, death. A model with an animation clip called idle uses that instead for standing.
    /// </summary>
    public class Monster : MonoBehaviour
    {
        class Bone { public Transform t; public Quaternion rest; }
        class Limb { public Bone upper, lower; public Transform end; public float side, a, b, bend; public Vector3 foot; public Quaternion flat; }
        class Soft { public Bone b; public float phase, amount, speed; public Vector3 axis; }

        readonly List<Bone> bones = new List<Bone>(); readonly List<Limb> arms = new List<Limb>(), legs = new List<Limb>(); readonly List<Soft> soft = new List<Soft>(), wings = new List<Soft>();
        Bone hips, head, jaw; readonly List<Bone> spine = new List<Bone>(); Vector3 hipsRest; float legLength;
        Material[] mats; GameObject shade; Material shadeMat; PlayableGraph graph; Transform model;
        /// <summary>Height in metres.</summary>
        Vector3 stand; Vector2 shape;      // Library.Stand, Library.Shape
        public float Height { get; private set; }
        public bool Biped { get; private set; }
        public bool HasWings => wings.Count > 0;
        // recorded movements of the model: idle, and if the file has them defense, summon, attack
        class Clip { public string name; public AnimationClip clip; public AnimationClipPlayable play; public float weight, lift; /// <summary>It really crouches or breaks down: the body goes far down, the feet stay where they are. The models made here (they bring an "effect") always do.</summary>
            public bool squat; }
        readonly List<Clip> clips = new List<Clip>(); AnimationMixerPlayable mix; Clip once; float onceEnd; Transform mouth;
        // recorded blows leap metres away from the place; that way is taken out again, the game itself moves the monster to its target
        Transform[] core; Vector3 coreRest;
        Vector3 Core()
        {
            // the middle one of all joints: a spear that is thrown far away must not count. Runs for every monster in every frame, so nothing new is created here
            int n = 0; for (int i = 0; i < core.Length; i++) if (core[i]) { var p = model.InverseTransformPoint(core[i].position); for (int k = 0; k < 3; k++) sorted[k][n] = p[k]; n++; }
            var mid = Vector3.zero; if (n > 0) for (int k = 0; k < 3; k++) { System.Array.Sort(sorted[k], 0, n); mid[k] = sorted[k][n / 2]; } return mid;
        }
        static readonly float[][] sorted = { new float[64], new float[64], new float[64] };
        /// <summary>A leap of several metres becomes a small one: this much of it is taken away.</summary>
        static float Leap(float up) => up - Mathf.Clamp(up, -.12f, .3f);
        bool Has(string n) => clips.Any(c => c.name == n);
        void Once(string n, float from, float to, float speed) { var c = clips.Find(x => x.name == n); if (c == null) return; once = c; c.play.SetTime(c.clip.length * from); c.play.SetSpeed(speed); onceEnd = c.clip.length * to; }
        float defend, raise, strike, hurt, fall, wantDefend, seed; Vector3 slide;

        /// <summary>How high something of this many metres stands on the field, the places are .48 apart. The anchor is Junk Synchron: .8 m stand .21 high, a fighter of 2 m twice as high, .42. Below him the curve flattens so that a ball of fur can still be seen, above the fighters it flattens a little too: a great dragon (10 m) stands 1 high and towers over everything, no matter whether it reaches into its neighbours.</summary>
        public static float Tall(float meters) => meters < .8f ? .211f * Mathf.Pow(Mathf.Max(.2f, meters) / .8f, .44f) : meters < 2 ? .42f * Mathf.Pow(meters / 2, .751f) : .42f * Mathf.Pow(Mathf.Min(35, meters) / 2, .54f);
        /// <summary>How wide it may be. Only a brake for those that are very flat and wide: wings may reach over the neighbours.</summary>
        public static float Room(float tall) => Mathf.Min(1.75f, .2f + 1.35f * tall);
        /// <summary>The golem that locks the player in is no figure on the field: it stands behind him, far larger.</summary>
        static float Full(float meters) => Mathf.Clamp(.6f * Mathf.Sqrt(Mathf.Max(.1f, meters) / 1.75f), .25f, 1.5f);
        /// <param name="meters">how big it is in its own world, see Library.Meters</param>
        /// <param name="unit">size of the field: half the way between the players</param>
        public static Monster Create(GameObject prefab, AnimationClip[] clips, Transform parent, float meters, float unit, int id, bool giant = false)
        {
            var g = new GameObject("Monster"); g.transform.SetParent(parent, false);
            var m = g.AddComponent<Monster>(); m.stand = Library.Stand(id); m.shape = Library.Shape(id); m.Setup(prefab, clips, meters, unit, giant); return m;
        }
        /// <summary>No model, but the picture of the card as a standing hologram. The monster owns both textures from now on.</summary>
        public static Monster Project(Texture art, Texture mask, Transform parent, int id, float unit, Color light)
        {
            var g = new GameObject("Hologramm"); g.transform.SetParent(parent, false); var m = g.AddComponent<Monster>(); m.Flat = true; m.seed = Random.value * 10; m.pictures = new Object[] { art, mask };
            m.Height = Mathf.Clamp(Tall(Library.Meters(id)) * Mathf.Pow(Library.Fit(id), .6f), .12f, 1.25f) * unit; var b = new GameObject("Bild", typeof(MeshFilter), typeof(MeshRenderer)); m.model = b.transform; m.model.SetParent(g.transform, false); m.model.localScale = Vector3.one * m.Height;
            b.GetComponent<MeshFilter>().sharedMesh = Hologram.Grid; var r = b.GetComponent<Renderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var x = new Material(Shader.Find("Duell/Holo")); x.SetTexture("_BaseMap", art); x.SetTexture("_Mask", mask); x.SetFloat("_Seed", m.seed); x.SetFloat("_Grain", 9f / m.Height); r.sharedMaterial = x; m.mats = new[] { x };
            m.beam = new Sheet(Sheet.Pillar, Parts.Tube, g.transform, Vector3.zero, new Vector3(m.Height * .3f, m.Height * .62f, m.Height * .3f), light, light, new Vector4(1.7f, 0, 0, 0), 0); m.Dissolve = 1; return m;
        }
        /// <summary>A hologram: turns towards the one who looks at it.</summary>
        public bool Flat { get; private set; } Object[] pictures; Sheet beam; Quaternion turn = Quaternion.identity; bool turned;
        void Setup(GameObject prefab, AnimationClip[] clips, float meters, float unit, bool giant)
        {
            seed = Random.value * 10; model = Instantiate(prefab, transform, false).transform;
            // the pack builder leaves models 1 high with the feet at 0; the width is in the name of the first child: "w=1.35"
            string tag = model.childCount > 0 ? model.GetChild(0).name : ""; float Tag(string k, float none) { var m = Regex.Match(tag, k + @"=([\d.]+)"); return m.Success ? float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : none; }
            float w = Tag("w", 1), tall = giant ? Full(meters) : Tall(meters), span = Mathf.Max(.2f, w > 1.8f && Regex.IsMatch(Names(model), "wing|(Left|Right)Finger", RegexOptions.IgnoreCase) ? w * .62f : w); bool known = shape.x > 0 && !giant;      // wide wings are lifted into a V, see Fold
            float most = giant ? (.45f + .95f * tall) / span : Mathf.Max(Room(tall) / (known ? Mathf.Max(.2f, shape.y) : span), .7f * tall); most *= unit;      // a very flat one is not made much smaller: otherwise nothing is left of it but its wings
            Height = Mathf.Min(known ? tall * unit / shape.x : tall * unit, most);      // measured: exactly as high as it should be, in the pose in which it stands there
            model.localScale = Vector3.one * Height;
            var list = ModelSkin.Dress(model.gameObject); foreach (var n in list) n.SetFloat("_Grain", 9f / Mathf.Max(.2f, Height));
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer s) { s.updateWhenOffscreen = true; s.quality = SkinQuality.Bone4; }      // the headset would use only two bones for every point: shoulders and hips fold in
            }
            var idle = clips?.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("idle")); mats = list.ToArray(); wide = w; recorded = idle; FindBones();
            if (idle)
            {
                var a = model.GetComponentInChildren<Animator>(); if (!a) { var top = model.GetChild(0); if (top.childCount > 0) top = top.GetChild(0); a = top.gameObject.AddComponent<Animator>(); }      // the curves count from the root of the file, not from the frame around it
                a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                mouth = jaw?.t ?? head?.t ?? model.GetComponentsInChildren<Transform>().FirstOrDefault(t => Regex.IsMatch(t.name, "jaw|mouth|chin", RegexOptions.IgnoreCase)) ?? model.GetComponentsInChildren<Transform>().FirstOrDefault(t => Regex.IsMatch(t.name, "head", RegexOptions.IgnoreCase));
                graph = PlayableGraph.Create("Monster"); graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime); var use = clips.Where(c => c).OrderBy(c => c == idle ? 0 : 1).ToList(); mix = AnimationMixerPlayable.Create(graph, use.Count); foreach (var c in use) { var x = new Clip { name = c == idle ? "idle" : c.name.ToLowerInvariant(), clip = c, play = AnimationClipPlayable.Create(graph, c), weight = c == idle ? 1 : 0 }; graph.Connect(x.play, 0, mix, this.clips.Count); mix.SetInputWeight(this.clips.Count, x.weight); this.clips.Add(x); }
                AnimationPlayableOutput.Create(graph, "Monster", a).SetSourcePlayable(mix); var joints = model.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(s => s.bones).Where(b => b).Distinct().ToArray(); float Low() => joints.Length == 0 ? 0 : joints.Select(b => model.InverseTransformPoint(b.position).y).OrderBy(y => y).ElementAt(joints.Length / 16); float High() => joints.Length == 0 ? 1 : joints.Max(b => model.InverseTransformPoint(b.position).y); float before = High(); graph.Play(); graph.Evaluate(0);
                if (use.Count == 1 && !known) { float now = High(); if (now < before * .85f) { Height = Mathf.Min(most, Height * Mathf.Min(1.45f, before / Mathf.Max(.1f, now))); model.localScale = Vector3.one * Height; } }      // crouches in its movement although it was measured standing upright
                // some recorded movements dive into the ground: how far is measured once, then they are lifted by that much
                float floor = Low(); if (this.clips.Count > 1 && joints.Length > 0) { int step = Mathf.Max(1, joints.Length / 24); core = joints.Where((_, i) => i % step == 0).ToArray(); coreRest = Core(); } for (int i = 1; i < this.clips.Count; i++) { var x = this.clips[i]; for (int j = 0; j < this.clips.Count; j++) mix.SetInputWeight(j, j == i ? 1 : 0); float low = 0; bool goes = x.name == "defense" || x.name == "death", ours = goes && core != null && Has("effect"); x.squat = goes && core != null; for (int q = 0; q < 6; q++) { x.play.SetTime(x.clip.length * q / 6f); graph.Evaluate(0); x.squat &= Mathf.Abs(Low() - floor) < .03f && Core().y - coreRest.y < -.12f; low = Mathf.Max(low, floor - Low() + (core == null ? 0 : Leap(Core().y - coreRest.y))); } x.squat |= ours || x.name == "death" && core != null; x.lift = low > .04f && !x.squat ? core == null ? low : Mathf.Min(low, .1f) : 0; x.play.SetTime(0); } if (this.clips.Count > 1) { for (int j = 0; j < this.clips.Count; j++) mix.SetInputWeight(j, this.clips[j].weight); graph.Evaluate(0); }
                bones.Clear(); arms.Clear(); legs.Clear(); soft.Clear(); wings.Clear(); spine.Clear(); hips = head = jaw = null; hang = false; mount = null;
            }
            Dissolve = 1;
        }

        // ------------------------------------------------------------------ skeleton
        static bool Is(string n, string pattern) => Regex.IsMatch(n, "^" + pattern + "$", RegexOptions.IgnoreCase);
        Bone Add(Transform t) { var b = bones.Find(x => x.t == t); if (b == null) bones.Add(b = new Bone { t = t, rest = t.localRotation }); return b; }
        static string Names(Transform m) => string.Join(" ", m.GetComponentsInChildren<Transform>().Select(t => t.name));
        /// <summary>A winged one on two legs whose tail hangs far below its feet: it does not stand in the air like a man, it flies. Legs drawn up, claws ready, the whole body rides on the beat of the wings.</summary>
        public bool LegsFly { get; private set; }
        /// <summary>hang: arms that were stretched out and belong at the sides, legs or not. mount: the rider's hips on a horse.</summary>
        bool hang, recorded; Bone mount; Vector3 mountRest; bool longArms; float mountUp, wide; readonly List<Limb> gallop = new List<Limb>();
        /// <summary>Corrects the resting pose of a bone for good.</summary>
        void Correct(Bone b, Vector3 axis, float deg) { if (recorded) return; Swing(b.t, axis, deg); b.rest = b.t.localRotation; }
        /// <summary>Everything the steps need to know about a leg: lengths, where the foot stands, which way the knee bends (model space, 1 = height).</summary>
        void Measure(Limb l)
        {
            Vector3 P(Transform t) => model.InverseTransformPoint(t.position); Vector3 h = P(l.upper.t), k = P(l.lower.t), f = P(l.end); l.a = (k - h).magnitude; l.b = (f - k).magnitude; l.foot = f; l.flat = Quaternion.Inverse(model.rotation) * l.end.rotation;
            var line = (f - h).normalized; var off = k - h - Vector3.Project(k - h, line); l.bend = off.z < -.05f * (l.a + l.b) ? -1 : 1; Add(l.end);
        }
        /// <summary>Where a bone is in this figure, reckoned upwards from the bone: right also while the figure still has the size zero because it is about to pop up.</summary>
        Vector3 Inside(Transform t) { var p = Vector3.zero; for (; t && t != transform; t = t.parent) p = t.localPosition + t.localRotation * Vector3.Scale(t.localScale, p); return p; }
        void FindBones()
        {
            var all = model.GetComponentsInChildren<Transform>(); const string id = @"(\d\d_)?", no = "_?0?1?";
            Transform One(string p, Transform under = null) => (under ? under.GetComponentsInChildren<Transform>() : all).FirstOrDefault(t => t != under && Is(t.name, p));
            foreach (var s in new[] { "L_", "R_" })
            {
                var arm = One(s + id + "Arm" + no); var fore = arm ? One(s + id + "Fore_?Arm" + no, arm) : null; var hand = fore ? One(s + id + "Hand" + no, fore) ?? One(s + id + "Weapon" + no, fore) : null;      // a blade instead of a hand
                if (hand) arms.Add(new Limb { upper = Add(arm), lower = Add(fore), end = hand });
                var up = One(s + id + "UpLeg" + no); var leg = up ? One(s + id + "Leg" + no, up) : null; var foot = leg ? One(s + id + "Foot" + no, leg) : null;
                if (foot) legs.Add(new Limb { upper = Add(up), lower = Add(leg), end = foot });
            }
            // a rider: his figure stands in the middle of the horse in the file, he has to get up into the saddle
            var seat = One(@"C02_Hips\d*"); var horse = One(@"C01_Hips\d*"); if (seat && horse)
            {
                foreach (var s in new[] { "L02_", "R02_" }) { Limb Get(string a, string b, string c) { var x = One(s + a + no); var y = x ? One(s + b + no, x) : null; var z = y ? One(s + c + no, y) : null; return z ? new Limb { upper = Add(x), lower = Add(y), end = z } : null; } var arm = Get("Arm", "ForeArm", "Hand"); if (arm != null) arms.Add(arm); var leg = Get("UpLeg", "Leg", "Foot"); if (leg != null) gallop.Add(leg); }
                foreach (var (x, y, z, ph) in new[] { ("L01_Arm", "L01_ForeArm", "L01_Hand", 0f), ("R01_Arm", "R01_ForeArm", "R01_Hand", .7f), ("L01_UpLeg", "L01_Leg", "L01_Foot", 3.3f), ("R01_Up[LR]eg", "R01_[LR]eg", "R01_Foot", 4f) }) { var a = One(x + no); var b = a ? One(y + no, a) : null; if (b) gallop.Add(new Limb { upper = Add(a), lower = Add(b), bend = ph, a = -1 }); }
                mount = Add(seat); mountRest = seat.localPosition; float back = model.InverseTransformPoint(horse.position).y; mountUp = back * 1.14f - model.InverseTransformPoint(seat.position).y;
            }
            foreach (var l in arms.Concat(legs).Concat(gallop)) l.side = Inside(l.upper.t).x >= 0 ? 1 : -1;
            var h = One("(C_)?" + id + "Hips" + no); if (h && legs.Count == 2 && !legs[0].upper.t.IsChildOf(h) && h.parent && h.parent != model && h.parent.parent != model && legs.All(l => l.upper.t.IsChildOf(h.parent))) { h = h.parent; high = true; }      // some files hang the legs beside the hips, not under them: then both move together
            if (h) { hips = Add(h); hipsRest = h.localPosition; }
            foreach (var t in all.Where(t => Is(t.name, "(C_)?" + id + @"Spine_?\d*")).Take(3)) spine.Add(Add(t));
            var hd = One("(C_)?" + id + "Head" + no); if (hd) head = Add(hd);
            var jw = One("(C_)?" + id + "(Chin|Jaw|Mouth)" + no); if (jw) jaw = Add(jw);
            // standing on two legs with arms stretched out: the arms have to come down
            gown = model.GetComponentsInChildren<Transform>(true).Any(x => x.name.EndsWith("_Skirt06"));
            Biped = arms.Count == 2 && legs.Count == 2 && arms.All(a => { var d = Dir(a.upper.t, a.lower.t); return Mathf.Abs(d.x) > .45f; }) && legs.All(l => Dir(l.upper.t, l.end).y < -.6f);
            hang = Biped || arms.Count == 2 && arms.All(a => Mathf.Abs(Dir(a.upper.t, a.lower.t).x) > .75f && Mathf.Abs(Dir(a.lower.t, a.end).x) > .6f);
            if (Biped && hips != null && spine.Count > 0)
            {
                // a dragon whose back lies flat like a dog's rears up, its head still looks to the front
                var top = head?.t ?? spine[spine.Count - 1].t; var chest = spine[spine.Count - 1].t; var up = Dir(hips.t, chest); float rise = Mathf.Asin(Mathf.Clamp(up.y, -1, 1)) * Mathf.Rad2Deg; if (rise < 35 && up.z > .3f) { float rear = Mathf.Min(38, 42 - rise); Correct(spine[0], Vector3.right, -rear); if (head != null) Correct(head, Vector3.right, rear * .85f); }
            }
            if (Biped && head != null && jaw != null)
            {
                // some look straight up into the sky: the neck bends forward in an arc, most of it near the head
                var tip = jaw.t.GetComponentsInChildren<Transform>().Where(t => t != jaw.t).OrderByDescending(t => (t.position - jaw.t.position).sqrMagnitude).FirstOrDefault(); float look = tip ? Mathf.Asin(Mathf.Clamp(Dir(jaw.t, tip).y, -1, 1)) * Mathf.Rad2Deg : 0;
                if (look > 30) { var neck = new List<Bone>(); for (var p = head.t.parent; p && p != model && Regex.IsMatch(p.name, "Neck", RegexOptions.IgnoreCase); p = p.parent) neck.Insert(0, Add(p)); neck.Add(head); float bend = look + 4, parts = neck.Count * (neck.Count + 1) / 2f; for (int i = 0; i < neck.Count; i++) Correct(neck[i], Vector3.right, bend * (i + 1) / parts); }
            }
            foreach (var l in legs) if (Biped) Measure(l);
            // tools instead of hands, or arms down to the ground: they are held in front instead
            if (hang && arms.Count == 2 && !recorded) { var a = arms[0]; float reach = Vector3.Distance(a.upper.t.position, a.lower.t.position) + Vector3.Distance(a.lower.t.position, a.end.position) + a.end.GetComponentsInChildren<Transform>().Max(t => Vector3.Distance(t.position, a.end.position)); longArms = reach > (a.upper.t.position.y - transform.position.y) * 1.02f; }
            foreach (var a in arms) if (a.end) grips[a.end] = Quaternion.Inverse(a.end.rotation) * transform.forward;
            LegsFly = Biped && !recorded && legs.Count == 2 && legs.All(l => l.foot.y > .12f) && all.Any(t => Regex.IsMatch(t.name, "Wing", RegexOptions.IgnoreCase));
            if (legs.Count > 0) legLength = Vector3.Distance(legs[0].upper.t.position, legs[0].end.position);
            foreach (var t in all)
            {
                if (t.name.EndsWith("_End", System.StringComparison.OrdinalIgnoreCase) || bones.Any(b => b.t == t)) continue; string n = t.name;
                int chain = 0; for (var p = t.parent; p && p != model && chain < 6; p = p.parent) if (Family(p.name) == Family(n)) chain++; else break;
                float side = Inside(t).x >= 0 ? 1 : -1;
                if (Regex.IsMatch(n, "Wing", RegexOptions.IgnoreCase) || Regex.IsMatch(n, "^(Left|Right)(Arm|ForeArm)$") && t.GetComponentsInChildren<Transform>().Any(k => k.name.Contains("Finger"))) { if (chain < 2) { var wing = Add(t); if (chain == 0) Fold(wing, side); wings.Add(new Soft { b = wing, phase = chain * .7f, amount = (chain == 0 ? 16 : 10) * side, speed = 2.6f, axis = Vector3.forward }); } }
                else if (Regex.IsMatch(n, "Tail", RegexOptions.IgnoreCase)) soft.Add(new Soft { b = Add(t), phase = -chain * .55f, amount = 5, speed = 1.7f, axis = Vector3.up });
                else if (Regex.IsMatch(n, "Hair|Mant|Skirt|Cape|Cloak|Coat|Ribbon|Cloth|Sleeve|Belt|Ear", RegexOptions.IgnoreCase) && !n.Contains("Armor")) soft.Add(new Soft { b = Add(t), phase = -chain * .5f + t.GetSiblingIndex() * .3f, amount = (1.6f + chain * .5f) * (gown && n.Contains("Skirt") ? .35f : 1), speed = 1.9f, axis = Vector3.right });
                else if (Regex.IsMatch(n, "Neck", RegexOptions.IgnoreCase)) soft.Add(new Soft { b = Add(t), phase = -chain * .4f, amount = 2f, speed = 1.1f, axis = Vector3.right });
            }
        }
        /// <summary>Wings lie the way they were modelled: straight back like a folded umbrella, or flat out like a plank. Both open into a V.</summary>
        void Fold(Bone wing, float side)
        {
            Transform far = wing.t; float most = 0; foreach (var c in wing.t.GetComponentsInChildren<Transform>()) { float d = (c.position - wing.t.position).sqrMagnitude; if (d > most) { most = d; far = c; } } if (far == wing.t) return; var way = Dir(wing.t, far); float open = Mathf.Abs(way.x);
            if (way.z < -.5f && open < .6f) Correct(wing, Vector3.up, -side * Mathf.Min(48, (Mathf.Acos(open) * Mathf.Rad2Deg - 30) * .8f)); if (wide > 1.8f && open > .8f && way.y < .35f) Correct(wing, Vector3.forward, side * 42);
        }
        static string Family(string n) => Regex.Replace(n, @"[\d_]+$", "");
        Vector3 Dir(Transform a, Transform b) => transform.InverseTransformDirection(b.position - a.position).normalized;

        // ------------------------------------------------------------------ pose of this frame
        void Aim(Limb l, Vector3 upper, Vector3 lower, float w)
        {
            if (w <= 0) return; upper.x *= l.side; lower.x *= l.side;
            Turn(l.upper.t, l.lower.t, upper, w); Turn(l.lower.t, l.end, lower, w);
        }
        void Turn(Transform bone, Transform next, Vector3 dir, float w) => bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(next.position - bone.position, transform.rotation * dir), w) * bone.rotation;
        void Swing(Transform t, Vector3 axis, float deg) => t.rotation = Quaternion.AngleAxis(deg, transform.rotation * axis) * t.rotation;

        /// <summary>A soft shadow on the ground: without it the monster seems to float in the real room.</summary>
        void Shade()
        {
            if (Flat || !model) return; if (!shade) { shadeMat = Fx.Mat(6, Color.black); shade = Fx.Quad("Schatten", transform, shadeMat); shade.transform.localRotation = Quaternion.Euler(90, 0, 0); }
            var ground = transform.parent ? transform.parent : transform; var p = head != null && hips != null ? hips.t.position : model.position; p.y = ground.position.y + .008f * Height; float high = Mathf.Clamp01((model.position.y - ground.position.y) / Mathf.Max(.1f, Height)); shade.transform.position = p; float s = Height * grown;
            shade.transform.localScale = new Vector3(Mathf.Clamp(wide, .5f, 1.5f) * .8f, .7f, 1) * s * (1 + high * .5f); shadeMat.SetColor("_BaseColor", new Color(0, 0, 0, .62f * (1 - dissolve) * (1 - high * .6f)));
        }
        // turning towards whoever it attacks, all the way round if need be
        float facing, wantFacing;
        void Toward(Vector3 target) { if (Flat || !transform.parent) return; var d = transform.parent.InverseTransformPoint(target) - transform.localPosition; d.y = 0; if (d.sqrMagnitude > .01f) wantFacing = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
        /// <summary>Turns on the spot until it looks at the target, with small steps. A hologram has only one good side and always shows it to the eyes.</summary>
        public IEnumerator Face(System.Func<Vector3> target)
        {
            Toward(target()); for (float t = 0; t < .7f && Mathf.Abs(Mathf.DeltaAngle(facing, wantFacing)) > 5; t += Time.deltaTime) { slide.y = Mathf.Abs(Mathf.Sin(t * 20)) * .03f * Height; yield return null; Toward(target()); } slide.y = 0;
        }
        void Turning(float dt) { if (facing == wantFacing) return; facing = Mathf.MoveTowardsAngle(facing, wantFacing, dt * 430); if (Mathf.Abs(Mathf.DeltaAngle(facing, wantFacing)) < .05f) facing = wantFacing; transform.localRotation = Quaternion.Euler(0, facing, 0); }
        void LateUpdate()
        {
            Turning(Time.deltaTime); Shade(); See(Clock.Delta);
            float dt = Time.deltaTime; haste = Mathf.Lerp(haste, Haste, 1 - Mathf.Exp(-dt * 2)); if (clock < 0) clock = Time.time; else clock += dt * haste; float t = clock + seed; defend = Mathf.MoveTowards(defend, wantDefend, dt * 2.5f); hurt = Mathf.MoveTowards(hurt, 0, dt * 2.2f);
            if (scale0 == Vector3.zero) scale0 = model.localScale; if (grown != Grow) { grown = Mathf.MoveTowards(grown, Grow, dt * .9f); model.localScale = scale0 * grown; }
            if (clips.Count > 1)
            {
                if (once != null && once.play.GetTime() >= onceEnd) once = null; var want = once; if (want == null) { string n = wantDefend > 0 ? "defense" : "idle"; want = clips[0]; foreach (var c in clips) if (c.name == n) { want = c; break; } } float sum = 0;
                foreach (var c in clips) { c.weight = Mathf.MoveTowards(c.weight, c == want ? 1 : 0, dt * 5); sum += c.weight; } for (int i = 0; i < clips.Count; i++) { mix.SetInputWeight(i, clips[i].weight / Mathf.Max(.001f, sum)); if (clips[i] != once && !clips[i].clip.isLooping && clips[i].play.GetTime() > clips[i].clip.length) clips[i].play.SetTime(0); }
            }
            float d = Fx.Ease(defend), breathe = Mathf.Sin(t * 1.6f);
            if (Flat && Fx.Eye)
            {
                // the picture has only one good side: it follows the eyes for the most part, the rest shows its depth when one walks around it
                var see = transform.InverseTransformDirection(transform.position - Fx.Eye.position); see.y = 0; float yaw = Mathf.Atan2(see.x, see.z) * Mathf.Rad2Deg, side = Mathf.Abs(yaw) > 90 ? 180 : 0; yaw = side + Mathf.DeltaAngle(side, yaw) * .8f + d * 36;
                var q = Quaternion.Euler(0, yaw, 0); turn = turned ? Quaternion.Slerp(turn, q, 1 - Mathf.Exp(-dt * 6)) : q; turned = true; mats[0].SetFloat("_Sway", haste + raise * 2 + strike * 2 + hurt * 3); model.localScale = Vector3.one * Height * grown * (1 + raise * .08f);
                model.localScale = Vector3.Scale(model.localScale, new Vector3(1 + d * .04f, 1 - d * .22f, 1)); mats[0].SetFloat("_Guard", d); beam.Age = (1 - dissolve) * Mathf.Clamp01(raise) * .7f;
            }
            else if (!Flat) turn = Quaternion.Euler(0, Aside ? d * 90 : 0, 0); for (int i = 0; i < clips.Count; i++) if (clips[i] != once && (i == 0 || clips[i].name == "defense")) clips[i].play.SetSpeed((i == 0 && Aside ? 1 - d * .5f : 1) * haste);
            // how fast it moves over the ground decides whether it runs
            float pace = Height > 0 && dt > 0 ? (slide.z - was.z) / dt / Height + Gait * (1 - d) * (1 - Mathf.Clamp01(raise + strike)) : 0; was = slide; running = Mathf.MoveTowards(running, Mathf.Clamp01(Mathf.Abs(pace) / 1.1f), dt * 7); float step = Mathf.Clamp(pace * dt / Mathf.Max(.2f, 2.5f * legLength / Mathf.Max(.01f, Height)) * 6.28f, -.6f, .6f); stride += step; float run = LegsFly ? 0 : running, rush = LegsFly ? running : 0, beat = LegsFly ? Mathf.Sin(t * 2.6f + .6f) : 0;
            foreach (var b in bones) if (b.t) b.t.localRotation = b.rest; Alive(t, d, run);
            if (hips != null) hips.t.localPosition = hipsRest; if (Biped && legs.Count == 2 && !gown) Legs(t, d, run); if (mount != null) Ride(t, run);
            for (int i = 0; i < spine.Count; i++) { Swing(spine[i].t, Vector3.right, breathe * (.9f + 1.1f * calm) - stretch * 6 + ready * 4 + d * 5 - raise * 7 + strike * 11 - hurt * 12 + fall * 16 + run * 6); if (Biped) Swing(spine[i].t, Vector3.up, (raise - strike) * 12 + (4 - d * 7) * (1 - run) + Mathf.Sin(stride) * run * 6); if (Biped) Swing(spine[i].t, Vector3.forward, -Mathf.Sin(t * .55f) * (1.1f + 1.4f * calm) * (1 - run)); Swing(spine[i].t, Vector3.up, Wander(3, .23f) * 5 * calm + look * 7); }
            if (head != null) { Swing(head.t, Vector3.right, -breathe * 1.8f + Wander(5, .31f) * 7 * calm - stretch * 13 - d * 8 - raise * 8 + fall * 20); Swing(head.t, Vector3.up, Wander(7, .27f) * 17 * calm + look * 24); Swing(head.t, Vector3.forward, Wander(11, .21f) * 5 * calm); }
            if (jaw != null) Swing(jaw.t, Vector3.right, (raise * .5f + strike + stretch * .8f) * 18 + (1 + breathe) * 1.5f * calm);
            if (hang) foreach (var a in arms)
            {
                float b = breathe * .03f + calm * (.06f * Mathf.Sin(t * .8f + a.side) + .03f) + stretch * .22f, right = a.side > 0 ? 1 : 0, fore = calm * (.14f * Mathf.Sin(t * .67f + a.side * 1.4f) + .08f) + ready * .75f + stretch * .3f;
                if (longArms) Aim(a, new Vector3(.55f + b, -.75f, -.1f + fore * .3f), new Vector3(.12f, -.3f + b + fore * .4f, 1), .95f); else Aim(a, new Vector3(.38f + b, -1, .06f + fore * .35f), new Vector3(.12f, -1 + fore * .6f, .42f + fore * .7f), .92f);
                if (Biped && run > 0) { float w = Mathf.Sin(stride + (a.side > 0 ? 0 : Mathf.PI)); Aim(a, new Vector3(.3f, -.85f, w * .8f), new Vector3(-.12f, -.35f + w * .5f, .95f), run * (1 - raise) * (1 - strike) * .9f); }
                if (LegsFly) Aim(a, new Vector3(.8f, -.62f + beat * .07f + b, .1f + a.side * .1f), new Vector3(.12f + stretch * .5f, -.12f + a.side * .16f + Mathf.Sin(t * .8f + a.side) * .1f + stretch * .5f, 1), .95f);
                Aim(a, new Vector3(.22f, -.55f, .75f), new Vector3(-.85f, .35f + a.side * .08f, .45f), d);
                Aim(a, right > 0 ? new Vector3(.55f, .85f, -.35f) : new Vector3(.3f, -.5f, .7f), right > 0 ? new Vector3(-.1f, 1, .1f) : new Vector3(-.3f, .2f, 1), raise);
                Aim(a, right > 0 ? new Vector3(-.05f, .05f, 1) : new Vector3(.5f, -.6f, -.5f), right > 0 ? new Vector3(-.15f, -.1f, 1) : new Vector3(.2f, -.8f, .1f), strike);
            }
            foreach (var w in wings) Swing(w.b.t, w.axis, (Mathf.Sin(t * w.speed * (1 + raise + strike) - w.phase) - d * .8f + raise * 1.6f + stretch * 1.3f) * w.amount);
            foreach (var s in soft) Swing(s.b.t, s.axis, Mathf.Sin(t * s.speed + s.phase) * s.amount * (1 + raise + strike * 3) + strike * s.amount * 2); if (calm > 0) foreach (var s in soft) if (s.speed < 1.8f) Swing(s.b.t, s.axis == Vector3.up ? Vector3.right : Vector3.up, Mathf.Sin(t * .73f + s.phase * 1.3f) * (s.axis == Vector3.up ? 3.2f : 3.6f) * calm);
            // the whole body
            float dive = 0; if (clips.Count > 1) { float all = 0; foreach (var c in clips) { dive += c.lift * c.weight; all += c.weight; } dive *= Height / Mathf.Max(.001f, all); }
            float hover = HasWings && !Biped ? (.05f + .03f * Mathf.Sin(t * 1.3f)) * Height : LegsFly ? -beat * .022f * Height : Biped ? 0 : (.5f + .5f * breathe) * .014f * Height * calm; float rock = Biped ? LegsFly ? calm * .6f : 0 : calm; foreach (var c in clips) if (c.squat && c.name == "defense") hover = rock = 0;      // it brings movements of its own in which the feet stay on the ground: nothing is added to them
            float low = Biped ? 0 : d * .06f * Height; var way = Vector3.zero; if (core != null) { way = Core() - coreRest; float up = Leap(way.y) * model.localScale.y; foreach (var c in clips) if (c.squat) { up *= 1 - c.weight; low = 0; } way.y = 0; way = Vector3.Scale(way, model.localScale); way *= Mathf.Max(0, 1 - .12f * Height / Mathf.Max(way.magnitude, 1e-4f)); way = turn * way; way.y = up; }
            model.localPosition = slide - way + turn * stand * Height + new Vector3(0, sink * Height + dive + hover - low, -hurt * .12f * Height + (Biped ? 0 : -raise * .1f * Height));
            model.localRotation = Quaternion.Euler(-hurt * 9 - fall * (Biped ? 5 : 26) + (LegsFly ? 7 * (1 - d) + rush * 20 + strike * 10 - raise * 10 : Biped ? 0 : strike * 8 - raise * 7) + rock * (Mathf.Sin(t * .9f) * 1.6f - stretch * 5), rock * (Wander(13, .2f) * 7 + look * 9), Mathf.Sin(Time.time * 45) * hurt * 2.5f + fall * 14 + rock * Mathf.Sin(t * .55f) * 1.8f) * turn;
            pose?.Invoke(this); if (apart != null) for (int i = 0; i < 2; i++) { var a = apart[i]; if (!a) continue; if (a.localRotation == put[i]) a.localRotation = raw[i]; raw[i] = a.localRotation; a.rotation = Quaternion.AngleAxis(i == 0 ? -spread : spread, transform.up) * a.rotation; put[i] = a.localRotation; }
        }
        Transform[] apart; readonly Quaternion[] raw = new Quaternion[2], put = new Quaternion[2]; float spread;
        /// <summary>Holds both arms further apart than its movement does, by so many degrees each. left, right: how the names of the shoulders begin.</summary>
        public void Apart(string left, string right, float degrees) { var all = model.GetComponentsInChildren<Transform>(); apart = new[] { all.FirstOrDefault(t => t.name.StartsWith(left)), all.FirstOrDefault(t => t.name.StartsWith(right)) }; spread = degrees; }

        // ------------------------------------------------------------------ just standing there
        /// <summary>How fast it moves while it just stands there or defends; 1 as ever. In 5D's the faster its player drives, the livelier it gets. It has its own clock for that, so that nothing jumps when the pace changes. Blows, hits and deaths keep their time.</summary>
        public float Haste = 1; /// <summary>It runs on the spot, because its place goes along with a player on the move: heights a second. Models with a recorded movement go on with that.</summary>
        public float Gait; float haste = 1, clock = -1;
        float calm, stretch, look, ready, nextWhim, whimAt = -9; int whim; bool high;
        float Wander(float k, float speed) => (Mathf.PerlinNoise((clock + seed) * speed + k * 3.1f, k * 7.3f + seed) - .5f) * 2;
        /// <summary>Most models have no movement of their own. Weight goes from foot to foot, the look wanders, and every few seconds something happens: it stretches and roars without a sound, looks around, or ducks into a fighting stance.</summary>
        void Alive(float t, float d, float run)
        {
            calm = Mathf.Clamp01(1 - run) * (1 - d * .6f) * (1 - Mathf.Clamp01(raise + strike)) * (1 - fall) * (1 - hurt); if (nextWhim == 0) nextWhim = t + 2 + seed * .5f; if (t > nextWhim) { whim = (whim + 1 + (int)(Mathf.Repeat(t * 7.3f, 2))) % 3; whimAt = t; if (whim == 1 && calm > .9f && Idles("look")) Once("look", 0, .97f, 1); nextWhim = t + 6 + Mathf.PerlinNoise(t, seed) * 7; }
            float k = (t - whimAt) / 2.6f, wave = k < 0 || k > 1 ? 0 : Fx.Ease(Mathf.Clamp01(k * 3.5f)) * Fx.Ease(Mathf.Clamp01((1 - k) * 2.6f)) * calm; stretch = whim == 0 ? wave : 0; ready = whim == 2 ? wave * (1 - d) : 0; look = whim == 1 && !Has("look") ? wave * Mathf.Sin(k * Mathf.PI * 2) : 0;
        }

        // ------------------------------------------------------------------ legs: the feet stand on the ground, the body moves above them
        float running, stride, sink; Vector3 was; bool gown;      // a dress down to the floor: the legs stay still beneath it, otherwise they come through the cloth
        static float Blend(float a, float b, float w) => a + (b - a) * w;
        readonly Vector3[] goal = new Vector3[2]; readonly float[] pitch = new float[2];
        void Legs(float t, float d, float run)
        {
            Vector3 P(Vector3 world) => model.InverseTransformPoint(world); float L = legs[0].a + legs[0].b, still = 1 - run, sway = Mathf.Sin(t * .55f), tall = strike > 0 ? 1 : raise;
            var body = new Vector3(sway * (.028f + .045f * calm) * L * still, (-.012f - .005f * Mathf.Sin(t * 1.6f) - calm * (.022f - .016f * Mathf.Sin(t * 1.6f))) * L, Mathf.Sin(t * .41f) * .02f * L * calm); body.y -= L * Mathf.Max(ready * .10f, d * .15f, raise * .07f, strike * .13f, fall * .5f, hurt * .06f, run * .06f); body.z += L * (strike * .17f - raise * .09f - hurt * .1f + run * .05f); body.y += Mathf.Abs(Mathf.Cos(stride)) * .06f * L * run;
            sink = 0; if (hips != null) hips.t.position += model.TransformVector(body); else sink = body.y;
            if (hips != null) { float yaw = (-9 + d * -10 + raise * -8 + strike * 20 + Wander(17, .19f) * 5 * calm) * still; Swing(hips.t, Vector3.up, yaw); Swing(hips.t, Vector3.forward, sway * (1.6f + (high ? .4f : 1.8f) * calm) * still); }
            // where the feet want to be
            pitch[0] = pitch[1] = 0; float lower = 0;
            for (int i = 0; i < 2; i++)
            {
                var l = legs[i]; float s = l.side, lead = s < 0 ? 1 : -1; var g = l.foot; float spread = Mathf.Max(0, .15f * L - Mathf.Abs(g.x));
                g.x += s * (spread * .8f + d * .1f * L) * (1 - run * .8f); float z = lead > 0 ? .1f : -.07f; z = Blend(z, lead * .22f, d); z = Blend(z, lead * .19f, raise); z = Blend(z, lead > 0 ? .44f : -.32f, strike); g.z += z * L * still;
                if (run > 0) { float ph = stride + (s > 0 ? Mathf.PI : 0); g.z += Mathf.Sin(ph) * .48f * L * run; float up = Mathf.Max(0, Mathf.Cos(ph)); g.y += up * .3f * L * run; pitch[i] = (up * 45 - Mathf.Max(0, Mathf.Sin(ph)) * 18) * run; }
                if (strike > 0 && lead < 0) { pitch[i] += strike * 26; g.y += strike * .06f * L; } if (fall > 0 && lead < 0) pitch[i] += fall * 30;
                if (LegsFly) { float hangs = Mathf.Sin(t * 2.6f - .5f + s * .5f); g = l.foot; g.x += s * .16f * L; g.y += (lead > 0 ? .34f : .13f) * L + hangs * .035f * L - strike * .1f * L; g.z += (lead > 0 ? .12f : -.34f) * L - strike * .25f * L; pitch[i] = (lead > 0 ? 24 : 48) + hangs * 5; }      // one knee drawn up, the other leg trails
                goal[i] = g; var h = P(l.upper.t.position); float flat = new Vector2(g.x - h.x, g.z - h.z).magnitude, reach = (l.a + l.b) * .992f; lower = Mathf.Max(lower, h.y - g.y - Mathf.Sqrt(Mathf.Max(0, reach * reach - flat * flat)));
            }
            if (lower > 0 && hips != null) hips.t.position -= model.TransformVector(new Vector3(0, lower, 0));
            for (int i = 0; i < 2; i++)
            {
                var l = legs[i]; var h = P(l.upper.t.position); var way = goal[i] - h; float len = Mathf.Clamp(way.magnitude, Mathf.Abs(l.a - l.b) + .001f, (l.a + l.b) * .999f); way.Normalize(); var fore = new Vector3(l.side * .16f, 0, l.bend); fore = (fore - Vector3.Project(fore, way)).normalized;
                float cos = Mathf.Clamp((l.a * l.a + len * len - l.b * l.b) / (2 * l.a * len), -1, 1), sin = Mathf.Sqrt(1 - cos * cos); var knee = h + way * cos * l.a + fore * sin * l.a;
                Stretch(l.upper.t, l.lower.t, model.TransformPoint(knee), 1); Stretch(l.lower.t, l.end, model.TransformPoint(h + way * len), 1); l.end.rotation = model.rotation * Quaternion.Euler(pitch[i], l.side * 9 * (1 - run), 0) * l.flat;
            }
        }
        /// <summary>In the saddle: hips up, thighs around the horse; when it storms forward the horse gallops.</summary>
        void Ride(float t, float run)
        {
            float bob = Mathf.Abs(Mathf.Sin(stride * .5f)) * .05f * run; mount.t.localPosition = mountRest; mount.t.position += model.TransformVector(new Vector3(0, mountUp + bob + Mathf.Sin(t * 1.6f) * .004f, -.02f));
            foreach (var l in gallop) if (l.a >= 0) { Turn(l.upper.t, l.lower.t, new Vector3(l.side * .8f, -.5f, .45f), 1); Turn(l.lower.t, l.end, new Vector3(l.side * .06f, -1, -.12f), 1); } else { float s = Mathf.Sin(stride * .8f + l.bend) * run + (raise * .35f - strike * .2f) * (l.bend < 1 ? 1 : 0); Swing(l.upper.t, Vector3.right, -s * 34); Swing(l.lower.t, Vector3.right, Mathf.Max(0, Mathf.Cos(stride * .8f + l.bend)) * 46 * run); }
        }

        // ------------------------------------------------------------------ poses from outside (effects with small figures)
        /// <summary>Called after the pose of every frame: here an effect may move arms and legs itself.</summary>
        public System.Action<Monster> pose;
        /// <summary>Has arms and legs that can be moved.</summary>
        public bool Limber => arms.Count == 2;
        Limb Arm(int side) => arms.Find(a => a.side == side) ?? arms[0];
        /// <summary>Stretches an arm towards a place in the world; side 1 = right (x), -1 = left.</summary>
        public void Reach(int side, Vector3 to, float w = 1) { if (!Limber) return; var a = Arm(side); Stretch(a.upper.t, a.lower.t, to, w); Stretch(a.lower.t, a.end, to, w); }
        static void Stretch(Transform bone, Transform next, Vector3 to, float w) => bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(next.position - bone.position, to - bone.position), w) * bone.rotation;
        public Vector3 HandAt(int side) => Limber ? Arm(side).end.position : Chest;
        /// <summary>Bends an arm: directions of the upper and the lower part, x points outwards, z to the front.</summary>
        public void Bend(int side, Vector3 upper, Vector3 lower, float w = 1) { if (Limber) Aim(Arm(side), upper, lower, w); }
        /// <summary>Turns the hand so that a sword held in it points somewhere (models hold their weapon to the front).</summary>
        public void Point(int side, Vector3 dir, float w = 1) { if (!Limber) return; var h = Arm(side).end; if (!grips.TryGetValue(h, out var g)) return; h.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(h.rotation * g, dir), w) * h.rotation; }
        readonly Dictionary<Transform, Vector3> grips = new Dictionary<Transform, Vector3>();
        /// <summary>Sits on its heels: thighs to the front, shins back under the body.</summary>
        public void Kneel()
        {
            if (legs.Count != 2) return; float drop = legLength * .86f; if (hips != null) hips.t.position += Vector3.down * drop; else model.localPosition += Vector3.down * drop;
            foreach (var l in legs) { Turn(l.upper.t, l.lower.t, new Vector3(l.side * .22f, -.08f, 1), 1); Turn(l.lower.t, l.end, new Vector3(-l.side * .12f, -.05f, -1), 1); }
        }

        // ------------------------------------------------------------------ states
        float dissolve;
        public float Dissolve { get => dissolve; set { dissolve = value; foreach (var m in mats) if (m) m.SetFloat("_Dissolve", value); foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r.gameObject != shade) r.enabled = value < .999f; } }
        public void EdgeColor(Color c) { foreach (var m in mats) if (m) m.SetColor("_Edge", c * 1.6f); }
        public void Glow(Color c, float a) { c.a = a; foreach (var m in mats) if (m) m.SetColor("_Glow", c); }
        public void Grey(float v) { if (grey == v) return; grey = v; foreach (var m in mats) if (m) m.SetFloat("_Grey", v); }
        /// <summary>Defence position: a model with a movement of its own for it plays that. All others turn a quarter to the side, duck a little and breathe more slowly: one sees at once that they do not look at the opponent.</summary>
        float grey;
        public void Defend(bool on) => wantDefend = on ? 1 : 0;
        /// <summary>It stands sideways while it defends.</summary>
        public bool Aside => !Has("defense");
        public Vector3 Chest => transform.TransformPoint(slide + new Vector3(0, Height * .6f, Height * .1f));
        public Vector3 Muzzle => mouth ? mouth.position + transform.forward * Height * .06f : jaw != null ? jaw.t.position + transform.forward * Height * .08f : head != null ? head.t.position + transform.forward * Height * .1f : Chest;

        public IEnumerator Appear(Color edge)
        {
            EdgeColor(edge); transform.localScale = Vector3.one * .7f; Once("summon", 0, .97f, 1.7f);
            yield return Fx.Over(1.1f, t => { Dissolve = 1 - t; transform.localScale = Vector3.one * Mathf.Lerp(.7f, 1f, Fx.Ease(t)); raise = Mathf.Sin(t * Mathf.PI) * .8f; Glow(edge, (1 - t) * .4f); });
            raise = 0; Dissolve = 0; Glow(edge, 0);
        }
        /// <summary>Strength shows: a monster that got stronger stands taller, a shrunken one smaller.</summary>
        public float Grow = 1; float grown = 1; Vector3 scale0;
        /// <summary>Half transparent from now on: a giant behind a player, something swallowed. near: closer to the eye than this nothing of it is drawn.</summary>
        public void Ghost(float alpha, float near = .5f) { var s = Shader.Find("Duell/Ghost"); foreach (var m in mats) if (m) { m.shader = s; m.renderQueue = 2950; m.SetFloat("_Alpha", alpha); m.SetFloat("_Near", near); } }
        float sight, wantSight; Shader solid; int queue;
        /// <summary>Half transparent for a while, so that one sees what stands behind it.</summary>
        public bool Through { set { through = value; wantSight = through || veiled ? 1 : 0; } } /// <summary>The same for as long as its player is fast on the move (Ride).</summary>
        public bool Veiled { set { veiled = value; wantSight = through || veiled ? 1 : 0; } } bool through, veiled;
        /// <summary>See-through it is drawn after everything it lets through; but behind the other player before their body, so that it goes there as well.</summary>
        int Layer => Veil.Hides(transform.position) ? 2990 : 3040;
        void See(float dt)
        {
            if (solid != null) { int turn = Layer; if (mats[0] && mats[0].renderQueue != turn) foreach (var m in mats) if (m) m.renderQueue = turn; }
            if (sight == wantSight || mats == null || mats.Length == 0 || !mats[0]) return; if (!solid) { if (mats[0].shader.name == "Duell/Ghost") return; solid = mats[0].shader; queue = mats[0].renderQueue; if (!Flat) Ghost(1, .1f); foreach (var m in mats) if (m) m.renderQueue = Layer; }
            sight = Mathf.MoveTowards(sight, wantSight, dt * 5); foreach (var m in mats) if (m) m.SetFloat(Flat ? "_Through" : "_Alpha", Mathf.Lerp(1, .36f, sight)); if (sight > 0) return; foreach (var m in mats) if (m) { m.shader = solid; m.renderQueue = queue; } solid = null;
        }
        /// <summary>Whatever takes its colour from this corner of the first picture (up to u, from v on) stays unseen: the figure of Lava Golem brings a small cage of its own.</summary>
        public void Cut(float u, float v) { if (mats.Length > 0) mats[0].SetVector("_Cut", new Vector4(u, v, 0, 0)); }
        /// <summary>Leaves out everything that hangs on these bones. A few points of the body that swing along with them are held by the nearest bone that stays.</summary>
        /// <returns>the first of the bones: where the part was fixed</returns>
        public Transform Without(string part)
        {
            Transform hook = null; foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bones = s.bones; var off = bones.Select(b => b && b.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0).ToArray(); int first = System.Array.IndexOf(off, true); if (first < 0) continue; hook = bones[first]; while (hook.parent && hook.parent.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) hook = hook.parent;
                if (!s.sharedMesh || !s.sharedMesh.isReadable) continue; int body = System.Array.IndexOf(bones, hook.parent); var m = Instantiate(s.sharedMesh); var w = m.boneWeights; var gone = new bool[w.Length];
                for (int i = 0; i < w.Length; i++)
                {
                    var x = w[i]; float sum = (off[x.boneIndex0] ? x.weight0 : 0) + (off[x.boneIndex1] ? x.weight1 : 0) + (off[x.boneIndex2] ? x.weight2 : 0) + (off[x.boneIndex3] ? x.weight3 : 0); if (sum <= 0) continue; gone[i] = sum > .5f; if (body < 0) continue;
                    if (off[x.boneIndex0]) x.boneIndex0 = body; if (off[x.boneIndex1]) x.boneIndex1 = body; if (off[x.boneIndex2]) x.boneIndex2 = body; if (off[x.boneIndex3]) x.boneIndex3 = body; w[i] = x;
                }
                for (int k = 0; k < m.subMeshCount; k++) { var f = m.GetTriangles(k); var stay = new List<int>(f.Length); for (int i = 0; i < f.Length; i += 3) if (!(gone[f[i]] && gone[f[i + 1]] && gone[f[i + 2]])) { stay.Add(f[i]); stay.Add(f[i + 1]); stay.Add(f[i + 2]); } m.SetTriangles(stay, k, false); }
                m.boneWeights = w; s.sharedMesh = m; own.Add(m);
            }
            return hook;
        }
        readonly List<Mesh> own = new List<Mesh>();
        public void Floor(float y) { foreach (var m in mats) if (m) m.SetFloat("_Floor", y); }
        /// <summary>Comes up out of the ground instead of out of the air.</summary>
        public IEnumerator Rise(Color edge, float time = 1.8f)
        {
            EdgeColor(edge); transform.localScale = Vector3.one; Dissolve = 0; Floor(transform.position.y); var p = transform.localPosition;
            yield return Fx.Over(time, t => { float e = Fx.Ease(t); transform.localPosition = p + new Vector3(Mathf.Sin(t * 60) * .006f * Height * (1 - t), -(1 - e) * Height * 1.12f, 0); raise = Mathf.Sin(t * Mathf.PI) * .9f; Glow(edge, (1 - t) * .35f); });
            transform.localPosition = p; raise = 0; Floor(-1000); Glow(edge, 0);
        }
        public IEnumerator Attack(Vector3 target, Color c, System.Action hit) => Attack(() => target, c, hit);
        /// <summary>Close combat, the same for everybody (the player likes it as it is): runs at the target, strikes there, runs back. hit is called at the moment of impact.</summary>
        public IEnumerator Attack(System.Func<Vector3> target, Color c, System.Action hit)
        {
            Vector3 goal = Vector3.zero, slip; Vector3 Goal(float near) { var p = target(); Toward(p); slip = transform.InverseTransformPoint(p); slip.y = 0; return goal = slip - slip.normalized * Mathf.Min(slip.magnitude * .5f, Height * near); }
            Defend(false); yield return Face(target);
            if (Has("attack"))
            {
                // the recorded blow, while it glides to the target and back: the strike comes a little after the middle
                Once("attack", .3f, .96f, 1.6f); float len = clips.Find(x => x.name == "attack").clip.length / 1.6f;
                yield return Fx.Over(len * .12f, t => Glow(c, t * .2f)); Sfx.Play("attack", transform.position); yield return Fx.Over(len * .13f, t => slide = Goal(.6f) * Fx.Ease(t)); hit();
                yield return Fx.Over(len * .16f, t => Glow(c, .2f * (1 - t))); yield return Fx.Over(.45f, t => slide = goal * (1 - Fx.Ease(t))); slide = Vector3.zero;
            }
            else
            {
                yield return Fx.Over(.32f, t => raise = Fx.Ease(t)); Sfx.Play("attack", transform.position);
                yield return Fx.Over(.28f, t => slide = Goal(.55f) * t * t);
                yield return Fx.Over(.1f, t => { raise = 1 - t; strike = t; }); hit();
                yield return Fx.Over(.22f, t => strike = 1);
                yield return Fx.Over(.4f, t => { strike = 1 - t; slide = goal * (1 - Fx.Ease(t)); }); slide = Vector3.zero;
            }
            raise = strike = 0; Glow(c, 0); wantFacing = 0;
        }
        /// <summary>Before a shot: draws breath and starts to glow. Rest: the recoil afterwards. Calm: whatever happened, stand normally again.</summary>
        public IEnumerator Draw(Color c) { Defend(false); Once("attack", .3f, .96f, 1.6f); float time = Has("attack") ? .62f : .5f; yield return Fx.Over(time, t => { raise = Fx.Ease(t); Glow(c, t * .24f); if (Random.value < .5f) Fx.Burst(Muzzle, c, 1, .15f * Height, .06f * Height, .12f * Height); }); Sfx.Play("attack", transform.position); StartCoroutine(Fx.Over(.14f, t => { raise = 1 - t; strike = t; })); }
        /// <summary>Plays its recorded blow from the start, for an attack that is timed to it. Returns how long it takes, 0 = it has none.</summary>
        public float Blow(float speed) { Defend(false); if (!Has("attack")) return 0; Once("attack", 0, .97f, speed); return clips.Find(x => x.name == "attack").clip.length / speed; }
        /// <summary>How far the blow is, 0 to 1; 1 as well when none is running.</summary>
        public float Into => once != null ? (float)(once.play.GetTime() / once.clip.length) : 1;
        /// <summary>A bone of its model by name.</summary>
        public Transform Joint(string n) => model.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n);
        public IEnumerator Rest(Color c) { yield return Fx.Over(.35f, t => { strike = 1 - t; Glow(c, .24f * (1 - t)); }); }
        public void Calm() { wantFacing = 0; raise = strike = 0; slide = Vector3.zero; Glow(Color.black, 0); }
        public Vector3 Shift => transform.TransformVector(slide);
        /// <summary>A blow lands on it. Who defends stays down and only shakes, everybody else flinches, if the model can.</summary>
        public void Hurt() { if (Idles("hit") || once != null && once.name == "hit") { Once("hit", 0, .96f, 1.3f); hurt = .35f; } else hurt = 1; }
        /// <summary>Its effect is used: it lifts itself up once. A monster in defence stays down, a movement that is running is not disturbed.</summary>
        public void Act() { if (Idles("effect")) Once("effect", 0, .97f, 1.3f); }
        /// <summary>It stands there with nothing to do and brings this movement.</summary>
        bool Idles(string n) => (once == null || once.name == "look") && wantDefend == 0 && Has(n);
        public IEnumerator Die(Color edge)
        {
            EdgeColor(edge); wantDefend = 0;
            if (Has("death"))      // it breaks down by itself and stays down while it dissolves
            {
                var c = clips.Find(x => x.name == "death"); Once("death", 0, 9, c.clip.length / 1.1f); yield return Fx.Over(.6f, t => hurt = (1 - t) * .3f);
                yield return Fx.Over(.95f, t => { Dissolve = t; if (Random.value < .6f) Fx.Burst(Chest, edge, 2, .3f * Height, .05f * Height, .3f * Height, .8f); }); yield break;
            }
            yield return Fx.Over(.35f, t => { hurt = 1 - t * .5f; fall = t * .6f; });
            yield return Fx.Over(.9f, t => { fall = .6f + t * .4f; Dissolve = t; if (Random.value < .6f) Fx.Burst(Chest, edge, 2, .3f * Height, .05f * Height, .3f * Height, .8f); });
        }
        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); if (mats != null) foreach (var m in mats) Destroy(m); if (shadeMat) Destroy(shadeMat); beam?.Kill(); foreach (var o in own) Destroy(o); if (pictures != null) foreach (var p in pictures) Destroy(p); }
    }
}
