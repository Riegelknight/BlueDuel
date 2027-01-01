using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Duell
{
    /// <summary>A 3D model as Unity shows it, built out of its file (ModelFile): 1 high, feet at 0, the width in the name of the first child.</summary>
    public class RawModel
    {
        public const string Ext = ".bdm"; public GameObject root; public Recording[] moves; readonly List<UnityEngine.Object> own = new List<UnityEngine.Object>(); static Transform shelf;
        static Vector3[] V3(float[] f) { var v = new Vector3[f.Length / 3]; for (int i = 0; i < v.Length; i++) v[i] = new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2]); return v; }
        class Data { public ModelFile f; public Vector3[] pos, nor; public Vector2[] uv; public BoneWeight[] w; public Matrix4x4[] bind; }
        /// <summary>The slow part runs beside the game; what only Unity's main thread may do follows in small steps.</summary>
        public static IEnumerator Load(string file, Action<RawModel> done)
        {
            var t = Task.Run(() => Read(file)); while (!t.IsCompleted) yield return null;
            if (t.IsFaulted) { Debug.LogWarning("[Duell] Modell " + Path.GetFileName(file) + ": " + t.Exception.GetBaseException().Message); done(null); yield break; }
            var d = t.Result; var m = new RawModel { moves = d.f.moves }; var pics = new Texture2D[d.f.pics.Length];
            for (int i = 0; i < pics.Length; i++)
            {
                var p = d.f.pics[i]; Texture2D x = null; try { x = new Texture2D(p.w, p.h, p.grain == 4 ? TextureFormat.ASTC_4x4 : TextureFormat.ASTC_6x6, p.mips, false) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 1 }; x.LoadRawTextureData(p.raw); x.Apply(false, true); } catch (Exception e) { Debug.LogWarning("[Duell] Modellbild " + Path.GetFileName(file) + ": " + e.Message); }
                if (x) m.own.Add(pics[i] = x); yield return null;
            }
            m.Build(Path.GetFileNameWithoutExtension(file), d, pics); done(m);
        }
        static Data Read(string file)
        {
            var f = ModelFile.Load(File.ReadAllBytes(file)); var d = new Data { f = f, pos = V3(f.pos), nor = V3(f.nor), uv = new Vector2[f.Count], w = new BoneWeight[f.Count], bind = new Matrix4x4[f.bones.Length] }; for (int i = 0; i < d.bind.Length; i++) for (int k = 0; k < 16; k++) d.bind[i][k] = f.bind[i * 16 + k];
            for (int i = 0; i < f.Count; i++) { int q = i * 4; d.uv[i] = new Vector2(f.uv[i * 2], f.uv[i * 2 + 1]); d.w[i] = new BoneWeight { boneIndex0 = f.j[q], boneIndex1 = f.j[q + 1], boneIndex2 = f.j[q + 2], boneIndex3 = f.j[q + 3], weight0 = f.w[q], weight1 = f.w[q + 1], weight2 = f.w[q + 2], weight3 = f.w[q + 3] }; } return d;
        }
        void Build(string name, Data d, Texture2D[] pics)
        {
            if (!shelf) { shelf = new GameObject("Modelle").transform; shelf.gameObject.SetActive(false); if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(shelf.gameObject); }      // what stands on it is asleep, its copies elsewhere are awake
            var f = d.f; Vector3 V(float[] x) => new Vector3(x[0], x[1], x[2]); root = new GameObject(name); root.transform.SetParent(shelf, false); var fit = new GameObject(FormattableString.Invariant($"w={f.wide:0.00}")).transform; fit.SetParent(root.transform, false); fit.localScale = Vector3.one * f.scale; fit.localPosition = V(f.at);
            var node = new Transform[f.nodes.Length]; for (int i = 0; i < node.Length; i++) { var n = f.nodes[i]; var t = node[i] = new GameObject(n.name).transform; t.SetParent(n.up < 0 ? fit : node[n.up], false); t.localPosition = V(n.at); t.localRotation = new Quaternion(n.turn[0], n.turn[1], n.turn[2], n.turn[3]); t.localScale = V(n.size); }
            var mesh = new Mesh { name = "haut" }; own.Add(mesh); if (d.pos.Length > 65535) mesh.indexFormat = IndexFormat.UInt32; mesh.vertices = d.pos; mesh.normals = d.nor; mesh.uv = d.uv; mesh.boneWeights = d.w; mesh.bindposes = d.bind; mesh.subMeshCount = f.parts.Length; for (int i = 0; i < f.parts.Length; i++) mesh.SetTriangles(f.parts[i].tri, i, false); mesh.RecalculateBounds();
            var s = new GameObject("haut").AddComponent<SkinnedMeshRenderer>(); s.transform.SetParent(node[0], false); s.sharedMesh = mesh; s.bones = Array.ConvertAll(f.bones, b => node[b]); s.rootBone = node[0]; s.localBounds = mesh.bounds; s.sharedMaterials = new Material[f.parts.Length]; s.shadowCastingMode = ShadowCastingMode.Off; s.receiveShadows = false;
            var skin = root.AddComponent<ModelSkin>(); skin.nodes = node; skin.parts = new[] { new ModelSkin.Part { renderer = s, pictures = Array.ConvertAll(f.parts, p => p.pic >= 0 ? pics[p.pic] : null), colors = Array.ConvertAll(f.parts, p => new Color(p.color[0], p.color[1], p.color[2], p.color[3])) } };
        }
        public void Unload() { if (root) UnityEngine.Object.Destroy(root); foreach (var o in own) if (o) UnityEngine.Object.Destroy(o); own.Clear(); }
    }
}
