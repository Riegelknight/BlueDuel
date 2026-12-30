using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>
    /// Turns the models in Assets/Importe into Duell-Models-Quest.zip or -Pico.zip: one file per card, ready for the headset.
    /// Folder names start with the card number: "46986414_Dark Magician". Armgeraet holds the own arm device.
    /// </summary>
    public static class ModelPack
    {
        public const string Source = "Assets/Importe", Out = DuellBuild.Out; public static string ZipFile => Out + "/" + ZipImport.Models.title + ".zip";
        const string Work = "Assets/Importe/_Paket", Bundles = "Library/DuellModelle";
        static readonly string[] Ext = { ".fbx", ".igm", ".obj", ".glb", ".gltf" };

        [MenuItem("Duell/Modellpaket bauen")]
        public static void Build()
        {
            AssetDatabase.Refresh(); if (AssetDatabase.IsValidFolder(Work)) AssetDatabase.DeleteAsset(Work); AssetDatabase.CreateFolder(Source, "_Paket");
            var builds = new List<AssetBundleBuild>(); var log = new List<string>(); var bad = new List<string>();
            try
            {
                var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-karten"); var some = at >= 0 ? args[at + 1].Split('|').Select(int.Parse).ToHashSet() : null;      // "-karten 1|2": only these are packed again, the rest of the ZIP stays
                int extra = Array.IndexOf(args, "-zusatz"); string own = extra >= 0 && some != null ? Out + "/" + ZipImport.Models.title + "-" + args[extra + 1] + ".zip" : null;      // "-karten 1|2 -zusatz Neu": only these, into a ZIP of their own that is put onto the headset on top of what is there
                foreach (var (id, dir) in Folders())
                {
                    if (some != null && !some.Contains(id)) continue;
                    var file = Pick(dir); if (file == null) { if (id != 0) bad.Add(dir + ": kein Modell"); continue; }
                    try { builds.Add(Prefab(id, dir, file, log)); } catch (Exception e) { bad.Add(dir + ": " + e.Message); Debug.LogException(e); }
                }
                if (builds.Count == 0) throw new Exception("Keine Modelle in " + Source);
                AssetDatabase.SaveAssets(); string to = some == null ? Bundles : Bundles + "Teil"; Directory.CreateDirectory(to); foreach (var f in Directory.GetFiles(to)) File.Delete(f);
                var done = BuildPipeline.BuildAssetBundles(to, builds.ToArray(), BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.Android);
                if (!done) throw new Exception("Die Modelle liessen sich nicht packen");
                File.WriteAllLines(to + "/lokal.txt", Folders().Where(f => own == null || some.Contains(f.Item1)).Select(f => f.Item2 + "/lokal.txt").Where(File.Exists).Select(f => File.ReadAllLines(f)[0]));      // made on the own computer: card number, height, width
                if (own != null)
                {
                    Directory.CreateDirectory(Out); if (File.Exists(own)) File.Delete(own);
                    using (var z = System.IO.Compression.ZipFile.Open(own, ZipArchiveMode.Create)) { foreach (var b in builds) z.CreateEntryFromFile(to + "/" + b.assetBundleName, "Modelle/" + b.assetBundleName, System.IO.Compression.CompressionLevel.NoCompression); z.CreateEntryFromFile(to + "/lokal.txt", "Modelle/lokal.txt"); }
                    Directory.Delete(to, true); Debug.Log($"[Duell] Zusatzpaket {own}: {builds.Count} Modelle, Probleme: {bad.Count}\n" + string.Join("\n", bad)); return;
                }
                if (some != null)
                {
                    using (var z = System.IO.Compression.ZipFile.Open(ZipFile, ZipArchiveMode.Update)) foreach (var b in builds) { File.Copy(to + "/" + b.assetBundleName, Bundles + "/" + b.assetBundleName, true); z.GetEntry("Modelle/" + b.assetBundleName)?.Delete(); z.CreateEntryFromFile(to + "/" + b.assetBundleName, "Modelle/" + b.assetBundleName, System.IO.Compression.CompressionLevel.NoCompression); }
                    using (var z = System.IO.Compression.ZipFile.Open(ZipFile, ZipArchiveMode.Update)) { z.GetEntry("Modelle/lokal.txt")?.Delete(); z.CreateEntryFromFile(to + "/lokal.txt", "Modelle/lokal.txt"); File.Copy(to + "/lokal.txt", Bundles + "/lokal.txt", true); }
                    Directory.Delete(to, true); Debug.Log($"[Duell] Ersetzt: {builds.Count} Modelle, Probleme: {bad.Count}\n" + string.Join("\n", bad)); return;
                }
                Directory.CreateDirectory(Out); if (File.Exists(ZipFile)) File.Delete(ZipFile);
                using (var z = System.IO.Compression.ZipFile.Open(ZipFile, ZipArchiveMode.Create)) foreach (var b in builds) z.CreateEntryFromFile(Bundles + "/" + b.assetBundleName, "Modelle/" + b.assetBundleName, System.IO.Compression.CompressionLevel.NoCompression);
                using (var z = System.IO.Compression.ZipFile.Open(ZipFile, ZipArchiveMode.Update)) z.CreateEntryFromFile(Bundles + "/lokal.txt", "Modelle/lokal.txt");
            }
            finally { AssetDatabase.DeleteAsset(Work); }
            Directory.CreateDirectory("_buildlogs"); File.WriteAllLines("_buildlogs/modellpaket.txt", log.Concat(bad.Select(b => "FEHLT " + b)));
            Debug.Log($"[Duell] Modellpaket: {builds.Count} Modelle, {new FileInfo(ZipFile).Length >> 20} MB, Probleme: {bad.Count}\n" + string.Join("\n", bad));
        }

        static IEnumerable<(int, string)> Folders()
        {
            bool own = Environment.GetCommandLineArgs().Contains("-eigene"); string mons = Source + (own ? "/Eigene" : "/Monster");      // "-eigene": the figures the user has designed (KI-Modelle, Image to Rigged-Model); they never mix with the others
            if (!own && Directory.Exists(Source + "/Armgeraet")) yield return (0, Source + "/Armgeraet");
            if (Directory.Exists(mons)) foreach (var d in Directory.GetDirectories(mons).Select(d => d.Replace('\\', '/')).OrderBy(d => d)) { var m = Regex.Match(Path.GetFileName(d), @"^\d+"); if (m.Success) yield return (int.Parse(m.Value), d); else Debug.LogWarning("[Duell] Ordner ohne Kartennummer: " + d); }
        }
        /// <summary>Some monsters come in two versions; the Japanese one (01J) is the original look.</summary>
        static string Pick(string dir) => Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(f => Ext.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(f => f.Replace('\\', '/')).OrderBy(f => Path.GetFileNameWithoutExtension(f).EndsWith("J") ? 0 : 1).ThenBy(f => f, StringComparer.Ordinal).FirstOrDefault();

        static AssetBundleBuild Prefab(int id, string dir, string file, List<string> log)
        {
            string to = Work + "/" + id, name = Path.GetFileName(file), slim = ""; AssetDatabase.CreateFolder(Work, id.ToString());
            if (file.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) && FbxSlim.Write(file, to + "/modell.fbx", out slim)) { file = to + "/modell.fbx"; AssetDatabase.ImportAsset(file, ImportAssetOptions.ForceSynchronousImport); }
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(file); if (!src) throw new Exception("nicht lesbar: " + name);
            var root = new GameObject(id.ToString()); var fit = new GameObject("fit").transform; fit.SetParent(root.transform, false); var go = (GameObject)UnityEngine.Object.Instantiate(src, fit, false); go.name = src.name; var assets = new List<string>();
            try
            {
                if (id == 6368038) Helmet(go); if (id == 14141448 || id == 48579379) Crawl(go); var textures = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(f => new[] { ".png", ".jpg", ".jpeg", ".tga" }.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(f => f.Replace('\\', '/')).ToList(); var mats = new Dictionary<string, (Texture2D pic, Color color)>(); var parts = new List<ModelSkin.Part>();
                (Texture2D pic, Color color) Skin(Material m)
                {
                    string n = m ? m.name : "leer"; if (mats.TryGetValue(n, out var x)) return x; string want = "tex_" + Regex.Replace(n, "^mat_", "") + "_def";
                    var f = textures.Find(t => Path.GetFileNameWithoutExtension(t).Equals(want, StringComparison.OrdinalIgnoreCase)); f ??= textures.Find(t => Path.GetFileNameWithoutExtension(t).StartsWith(Regex.Replace(want, @"_\d+_def$", "_"), StringComparison.OrdinalIgnoreCase) && t.IndexOf("_def.", StringComparison.OrdinalIgnoreCase) > 0); var tex = f != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(f) : m ? m.mainTexture as Texture2D : null;
                    if (f == null && tex) { string p = AssetDatabase.GetAssetPath(tex); if (p.StartsWith("Assets/") && !p.StartsWith(dir.Replace('\\', '/') + "/") && !p.StartsWith(to + "/")) tex = null; }      // Unity found a picture of the same name in another monster's folder
                    if (!tex) { var only = textures.Where(t => !Regex.IsMatch(Path.GetFileName(t), "_msk|_n(ormal)?\\.|EFF_|metal|rough|occl|emis", RegexOptions.IgnoreCase)).ToList(); if (only.Count == 1) tex = AssetDatabase.LoadAssetAtPath<Texture2D>(only[0]); else if (only.Count > 1) log.Add($"{id}: kein Bild fuer Material {n}"); }
                    return mats[n] = (tex, !tex && m && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : !tex && m && m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white);
                }
                foreach (var a in go.GetComponentsInChildren<Component>(true)) if (a is Camera || a is Light || a is Collider) UnityEngine.Object.DestroyImmediate(a);
                bool arms = go.GetComponentsInChildren<Transform>(true).Any(t => Regex.IsMatch(t.name, "^[LR]_UpLeg", RegexOptions.IgnoreCase)); int bonesBefore = 0, bonesAfter = 0, count = 0, verts = 0;
                var calm = AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>().FirstOrDefault(c => Regex.IsMatch(c.name, "(^|[|_])idle$", RegexOptions.IgnoreCase)); if (calm && AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>().Any(c => Regex.IsMatch(c.name, "(^|[|_])summon$", RegexOptions.IgnoreCase))) calm.SampleAnimation(go, 0);      // measure it the way it stands
                Bounds? all = null, body = null; void Grow(ref Bounds? b, Vector3 p) { if (b.HasValue) { var c = b.Value; c.Encapsulate(p); b = c; } else b = new Bounds(p, Vector3.zero); }
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var skins = r.sharedMaterials.Select(Skin).ToArray(); parts.Add(new ModelSkin.Part { renderer = r, pictures = skins.Select(x => x.pic).ToArray(), colors = skins.Select(x => x.color).ToArray() }); r.sharedMaterials = new Material[skins.Length]; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; Vector3[] v; Func<int, bool> isArm = _ => false; Matrix4x4 w = r.transform.localToWorldMatrix;
                    if (r is SkinnedMeshRenderer s)
                    {
                        if (!s.sharedMesh) continue; bonesBefore += s.bones.Length; if (s.bones.Length > 0) Slim(s, $"{to}/s{count++}.asset"); bonesAfter += s.bones.Length; var baked = new Mesh(); s.BakeMesh(baked, true); v = baked.vertices; w = Matrix4x4.TRS(r.transform.position, r.transform.rotation, r.transform.lossyScale); UnityEngine.Object.DestroyImmediate(baked);
                        if (arms && s.bones.Length > 0) { var arm = s.bones.Select(b => { for (var t = b; t && t != go.transform; t = t.parent) if (Regex.IsMatch(t.name, @"^[LR]_(\d\d_)?Arm\d*$", RegexOptions.IgnoreCase)) return true; return false; }).ToArray(); var bw = s.sharedMesh.boneWeights; isArm = i => arm[bw[i].boneIndex0]; }
                    }
                    else { var f = r.GetComponent<MeshFilter>(); if (!f || !f.sharedMesh) continue; v = f.sharedMesh.vertices; }
                    verts += v.Length; for (int i = 0; i < v.Length; i++) { var p = w.MultiplyPoint3x4(v[i]); Grow(ref all, p); if (!isArm(i)) Grow(ref body, p); }
                }
                if (!all.HasValue) throw new Exception("ohne sichtbare Flaeche"); var box = all.Value; var b0 = body ?? box; if (box.size.y < 1e-6f) throw new Exception("ohne Hoehe");
                string note = ""; var clips = AssetDatabase.LoadAllAssetsAtPath(file).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview") && !c.legacy).ToList(); var idle = Named(id, "idle", clips) ?? Idle(clips, log, id);
                foreach (var a in go.GetComponentsInChildren<Animator>(true)) if (!idle) UnityEngine.Object.DestroyImmediate(a);
                void Keep(AnimationClip from, string n, bool loop) { var c = UnityEngine.Object.Instantiate(from); c.name = n; var set = AnimationUtility.GetAnimationClipSettings(c); set.loopTime = loop; AnimationUtility.SetAnimationClipSettings(c, set); AssetDatabase.CreateAsset(c, $"{to}/{n}.anim"); assets.Add($"{to}/{n}.anim"); note += (note == "" ? ", Animation " : "+") + from.name; }
                if (idle) { Keep(idle, "idle", true); foreach (var n in new[] { "attack", "defense=guard", "summon=cheer=power", "hit", "death=die", "effect=power", "look" }.Select(l => l.Split('='))) { var x = n.Select((w, i) => (i == 0 ? Named(id, w, clips) : null) ?? clips.Find(c => c != idle && Regex.IsMatch(c.name, "(^|[|_])" + w + "$", RegexOptions.IgnoreCase))).FirstOrDefault(c => c);      /* the second names are those of the USB stick */ if (x) Keep(x, n[0], n[0] == "defense"); } }
                if (id == 0) { float k = 1 / Mathf.Max(box.size.x, box.size.y, box.size.z); fit.localScale = Vector3.one * k; fit.localPosition = -box.center * k; fit.name = "Armgeraet"; }
                else
                {
                    float k = 1 / box.size.y, width = Mathf.Max(b0.size.x, b0.size.z * .6f) * k + (arms && b0.size.x < box.size.x * .8f ? .15f : 0); fit.localScale = Vector3.one * k; fit.localPosition = new Vector3(-b0.center.x, -box.min.y, -b0.center.z) * k;
                    fit.name = FormattableString.Invariant($"w={width:0.00}"); note = $", Breite {width:0.00}" + note;
                }
                root.AddComponent<ModelSkin>().parts = parts.ToArray(); PrefabUtility.SaveAsPrefabAsset(root, $"{to}/{id}.prefab"); assets.Insert(0, $"{to}/{id}.prefab"); if (arms && bonesAfter < 12) log.Add($"{id}: AUFFAELLIG, nur {bonesAfter} Knochen"); log.Add($"{id} {name}: {verts} Punkte, {slim} Knochen {bonesBefore} -> {bonesAfter}, Bilder {mats.Values.Count(m => m.pic)}/{mats.Count}{note}");
                return new AssetBundleBuild { assetBundleName = id + ".bundle", assetNames = assets.ToArray() };
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        /// <summary>The moths come with all legs stretched straight out to the sides. Bent like those of an insect, one pair forwards, one to the side, one backwards, they carry the body.</summary>
        static void Crawl(GameObject go)
        {
            var all = go.GetComponentsInChildren<Transform>(true); Transform Named_(string n) => all.FirstOrDefault(t => t.name == n); var head = Named_("Head01"); var tail = Named_("Tail02"); if (!head || !tail) return; var fore = head.position - tail.position; fore.y = 0; fore.Normalize();
            foreach (var up in all.Where(t => Regex.IsMatch(t.name, @"^[LR]_0\d_UpLeg01$")).ToList())
            {
                string p = up.name.Substring(0, 5); var low = Named_(p + "Leg01"); var foot = Named_(p + "Foot01"); if (!low || !foot) continue; var side = foot.position - up.position; side.y = 0; side -= Vector3.Project(side, fore); side.Normalize(); bool scythe = Named_(p + "Leg02");
                float f = scythe ? .9f : up.name[3] == '1' ? .55f : -.75f; if (!all.Any(t => t.name == "L_03_Leg02") && up.name[3] != '1') f = up.name[3] == '2' ? 0 : -.8f;
                up.rotation = Quaternion.FromToRotation(low.position - up.position, side * .8f + Vector3.up * .35f + fore * f) * up.rotation; low.rotation = Quaternion.FromToRotation(foot.position - low.position, side * .5f + Vector3.down * (scythe ? .35f : .8f) + fore * f * .8f) * low.rotation;
            }
        }
        /// <summary>Gaia's helmet lies far beside him in the file (the game puts it on later): it goes to the middle, onto his head.</summary>
        static void Helmet(GameObject go)
        {
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = s.sharedMesh; if (!mesh) continue; var baked = new Mesh(); s.BakeMesh(baked, true); var at = baked.vertices; var w = Matrix4x4.TRS(s.transform.position, s.transform.rotation, s.transform.lossyScale); UnityEngine.Object.DestroyImmediate(baked); var bw = mesh.boneWeights; var bind = mesh.bindposes; if (bw.Length != at.Length) continue;
                var part = Enumerable.Range(0, at.Length).Where(i => s.bones[bw[i].boneIndex0] && s.bones[bw[i].boneIndex0].name.StartsWith("C02_Head")).ToList(); if (part.Count == 0) continue; var x = part.ToDictionary(i => i, i => w.MultiplyPoint3x4(at[i]).x); float far = x.Values.OrderByDescending(Mathf.Abs).First(); part = part.Where(i => Mathf.Abs(x[i]) > Mathf.Abs(far) * .6f).ToList(); float mid = (part.Min(i => x[i]) + part.Max(i => x[i])) / 2;
                mesh = UnityEngine.Object.Instantiate(mesh); var v = mesh.vertices; foreach (int i in part) { var m = s.bones[bw[i].boneIndex0].localToWorldMatrix * bind[bw[i].boneIndex0]; v[i] = m.inverse.MultiplyPoint3x4(m.MultiplyPoint3x4(v[i]) + Vector3.left * mid); } mesh.vertices = v; s.sharedMesh = mesh;
            }
        }
        /// <summary>The files list the same bone many times over. Every bone once is enough and much faster.</summary>
        static void Slim(SkinnedMeshRenderer s, string path)
        {
            var mesh = UnityEngine.Object.Instantiate(s.sharedMesh); var bones = s.bones; var bind = mesh.bindposes; var w = mesh.boneWeights; if (w.Length == 0 || bind.Length != bones.Length) { AssetDatabase.CreateAsset(mesh, path); s.sharedMesh = mesh; return; }
            var used = new HashSet<int>(); foreach (var x in w) { used.Add(x.boneIndex0); if (x.weight1 > 0) used.Add(x.boneIndex1); if (x.weight2 > 0) used.Add(x.boneIndex2); if (x.weight3 > 0) used.Add(x.boneIndex3); }
            var map = new int[bones.Length]; var nb = new List<Transform>(); var np = new List<Matrix4x4>(); var seen = new Dictionary<Transform, List<int>>();
            for (int i = 0; i < bones.Length; i++)
            {
                if (!used.Contains(i)) continue; var b = bones[i] ? bones[i] : s.transform; if (!seen.TryGetValue(b, out var l)) seen[b] = l = new List<int>(); int hit = l.FindIndex(k => Same(np[k], bind[i]));
                if (hit >= 0) { map[i] = l[hit]; continue; } map[i] = nb.Count; l.Add(nb.Count); nb.Add(b); np.Add(bind[i]);
            }
            for (int i = 0; i < w.Length; i++) { var x = w[i]; x.boneIndex0 = map[x.boneIndex0]; x.boneIndex1 = x.weight1 > 0 ? map[x.boneIndex1] : 0; x.boneIndex2 = x.weight2 > 0 ? map[x.boneIndex2] : 0; x.boneIndex3 = x.weight3 > 0 ? map[x.boneIndex3] : 0; w[i] = x; }
            mesh.boneWeights = w; mesh.bindposes = np.ToArray(); mesh.name = Path.GetFileNameWithoutExtension(path); AssetDatabase.CreateAsset(mesh, path); s.sharedMesh = mesh; s.bones = nb.ToArray();
        }
        static bool Same(Matrix4x4 a, Matrix4x4 b) { float big = 0; for (int i = 0; i < 16; i++) big = Mathf.Max(big, Mathf.Abs(a[i])); for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > big * 1e-4f + 1e-6f) return false; return true; }

        /// <summary>Movements whose names say nothing, looked at by hand: how it stands, and how it crouches behind its wings.</summary>
        static readonly Dictionary<(int, string), string> own = new Dictionary<(int, string), string> { [(23995346, "idle")] = "04386_01J_c", [(23995346, "defense")] = "04386_01J_j" };
        static AnimationClip Named(int id, string what, List<AnimationClip> clips) => own.TryGetValue((id, what), out var n) ? clips.Find(c => c.name == n || c.name.EndsWith("|" + n)) : null;
        /// <summary>A clip called idle, or the calmest one that ends the way it begins.</summary>
        static AnimationClip Idle(List<AnimationClip> clips, List<string> log, int id)
        {
            var named = clips.Find(c => c.name.ToLowerInvariant().Contains("idle")); if (named || clips.Count == 0) return named; AnimationClip best = null; float least = float.MaxValue;
            foreach (var c in clips)
            {
                float gap = 0, move = 0; int n = 0; foreach (var b in AnimationUtility.GetCurveBindings(c)) { if (!b.propertyName.StartsWith("m_LocalRotation")) continue; var k = AnimationUtility.GetEditorCurve(c, b); float a = k.Evaluate(0), lo = a, hi = a; for (int i = 1; i <= 12; i++) { float v = k.Evaluate(c.length * i / 12); lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); } gap += Mathf.Abs(k.Evaluate(c.length) - a); move += hi - lo; n++; }
                if (n == 0) continue; gap /= n; move /= n; log.Add($"   {id} Clip {c.name}: {c.length:0.0} s, Bewegung {move:0.0000}, Sprung {gap:0.0000}"); if (c.length < 1f || move < .0005f) continue; float s = gap * 6 + move; if (s < least) { least = s; best = c; }
            }
            return best;
        }
    }

    /// <summary>Import settings that suit the headset, only for files under Assets/Importe.</summary>
    class ImportSettings : AssetPostprocessor
    {
        public override uint GetVersion() => 3;
        bool Mine => assetPath.StartsWith(ModelPack.Source + "/");
        void OnPreprocessModel()
        {
            if (!Mine) return; var m = (ModelImporter)assetImporter; m.importCameras = m.importLights = m.importBlendShapes = false; m.isReadable = true; m.animationType = ModelImporterAnimationType.Generic; m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; m.importTangents = ModelImporterTangents.None;
        }
        void OnPreprocessTexture()
        {
            if (!Mine) return; var t = (TextureImporter)assetImporter; t.maxTextureSize = 1024; t.mipmapEnabled = true; t.alphaSource = TextureImporterAlphaSource.None;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 });
        }
    }
}
