using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Duell
{
    /// <summary>
    /// A 3D model that was made ready without Unity, by the program Packer~ (modelle.py): Modelle/&lt;ID&gt;.bdm, the same file for both headsets.
    /// It ends up built like one out of a pack (Editor/ModelPack): 1 high, feet at 0, the width in the name of the first child. It has no recorded movement, the game moves the skeleton itself.
    /// </summary>
    public class RawModel
    {
        public const string Ext = ".bdm"; public GameObject root; readonly List<UnityEngine.Object> own = new List<UnityEngine.Object>(); static Transform shelf;

        struct Bone { public string name; public int up; public Vector3 at, size; public Quaternion turn; }
        class Data
        {
            public float scale, wide; public Vector3 at; public Bone[] nodes; public int[] bones; public Matrix4x4[] bind; public Vector3[] pos, nor; public Vector2[] uv; public BoneWeight[] w;
            public (int pic, Color color, int[] tri)[] parts; public (int w, int h, int mips, byte[] raw)[] pics;
        }
        /// <summary>The slow part runs beside the game; what only Unity's main thread may do follows in small steps.</summary>
        public static IEnumerator Load(string file, Action<RawModel> done)
        {
            var t = Task.Run(() => Read(file)); while (!t.IsCompleted) yield return null;
            if (t.IsFaulted) { Debug.LogWarning("[Duell] Modell " + Path.GetFileName(file) + ": " + t.Exception.GetBaseException().Message); done(null); yield break; }
            var d = t.Result; var m = new RawModel(); var pics = new Texture2D[d.pics.Length];
            for (int i = 0; i < pics.Length; i++)
            {
                var p = d.pics[i]; Texture2D x = null; try { x = new Texture2D(p.w, p.h, TextureFormat.ASTC_6x6, p.mips, false) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 1 }; x.LoadRawTextureData(p.raw); x.Apply(false, true); } catch (Exception e) { Debug.LogWarning("[Duell] Modellbild " + Path.GetFileName(file) + ": " + e.Message); }
                if (x) m.own.Add(pics[i] = x); yield return null;
            }
            m.Build(Path.GetFileNameWithoutExtension(file), d, pics); done(m);
        }
        void Build(string name, Data d, Texture2D[] pics)
        {
            if (!shelf) { shelf = new GameObject("Modelle").transform; shelf.gameObject.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(shelf.gameObject); }      // what stands on it is asleep, its copies elsewhere are awake
            root = new GameObject(name); root.transform.SetParent(shelf, false); var fit = new GameObject(FormattableString.Invariant($"w={d.wide:0.00}")).transform; fit.SetParent(root.transform, false); fit.localScale = Vector3.one * d.scale; fit.localPosition = d.at;
            var node = new Transform[d.nodes.Length]; for (int i = 0; i < node.Length; i++) { var n = d.nodes[i]; var t = node[i] = new GameObject(n.name).transform; t.SetParent(n.up < 0 ? fit : node[n.up], false); t.localPosition = n.at; t.localRotation = n.turn; t.localScale = n.size; }
            var mesh = new Mesh { name = "haut" }; own.Add(mesh); if (d.pos.Length > 65535) mesh.indexFormat = IndexFormat.UInt32; mesh.vertices = d.pos; mesh.normals = d.nor; mesh.uv = d.uv; mesh.boneWeights = d.w; mesh.bindposes = d.bind; mesh.subMeshCount = d.parts.Length; for (int i = 0; i < d.parts.Length; i++) mesh.SetTriangles(d.parts[i].tri, i, false); mesh.RecalculateBounds();
            var s = new GameObject("haut").AddComponent<SkinnedMeshRenderer>(); s.transform.SetParent(node[0], false); s.sharedMesh = mesh; s.bones = Array.ConvertAll(d.bones, b => node[b]); s.rootBone = node[0]; s.localBounds = mesh.bounds; s.sharedMaterials = new Material[d.parts.Length]; s.shadowCastingMode = ShadowCastingMode.Off; s.receiveShadows = false;
            root.AddComponent<ModelSkin>().parts = new[] { new ModelSkin.Part { renderer = s, pictures = Array.ConvertAll(d.parts, p => p.pic >= 0 ? pics[p.pic] : null), colors = Array.ConvertAll(d.parts, p => p.color) } };
        }
        public void Unload() { if (root) UnityEngine.Object.Destroy(root); foreach (var o in own) if (o) UnityEngine.Object.Destroy(o); own.Clear(); }

        static Data Read(string file)
        {
            using var r = new BinaryReader(new MemoryStream(File.ReadAllBytes(file))); if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "BDM1") throw new InvalidDataException("keine Modelldatei");
            float F() => r.ReadSingle(); Vector3 V3() => new Vector3(F(), F(), F()); int Count(int least) { int k = r.ReadInt32(); if (k < 0 || (long)k * least > r.BaseStream.Length - r.BaseStream.Position) throw new InvalidDataException("unvollstaendig"); return k; }
            int Of(int i, int n) => i >= 0 && i < n ? i : throw new InvalidDataException("beschaedigt");
            var d = new Data { scale = F(), at = V3(), wide = F() }; int n = Count(46); if (n == 0) throw new InvalidDataException("leer"); d.nodes = new Bone[n];
            for (int i = 0; i < n; i++) { var b = new Bone { name = Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16())), up = r.ReadInt32(), at = V3(), turn = new Quaternion(F(), F(), F(), F()), size = V3() }; if (b.up >= i || b.up < 0 && i > 0) throw new InvalidDataException("beschaedigt"); d.nodes[i] = b; }
            n = Count(68); d.bones = new int[n]; d.bind = new Matrix4x4[n]; for (int i = 0; i < n; i++) { d.bones[i] = Of(r.ReadInt32(), d.nodes.Length); for (int k = 0; k < 16; k++) d.bind[i][k] = F(); }
            n = Count(64); d.pos = new Vector3[n]; d.nor = new Vector3[n]; d.uv = new Vector2[n]; d.w = new BoneWeight[n]; for (int i = 0; i < n; i++) d.pos[i] = V3(); for (int i = 0; i < n; i++) d.nor[i] = V3(); for (int i = 0; i < n; i++) d.uv[i] = new Vector2(F(), F());
            int B() => Of(r.ReadInt32(), d.bones.Length); for (int i = 0; i < n; i++) { d.w[i].boneIndex0 = B(); d.w[i].boneIndex1 = B(); d.w[i].boneIndex2 = B(); d.w[i].boneIndex3 = B(); }
            for (int i = 0; i < n; i++) { d.w[i].weight0 = F(); d.w[i].weight1 = F(); d.w[i].weight2 = F(); d.w[i].weight3 = F(); }
            d.parts = new (int, Color, int[])[Count(24)]; for (int i = 0; i < d.parts.Length; i++) { int p = r.ReadInt32(); var c = new Color(F(), F(), F(), F()); var t = new int[Count(4)]; for (int k = 0; k < t.Length; k++) t[k] = Of(r.ReadInt32(), n); d.parts[i] = (p, c, t); }
            d.pics = new (int, int, int, byte[])[Count(16)]; for (int i = 0; i < d.pics.Length; i++) { int w = r.ReadInt32(), h = r.ReadInt32(), mips = r.ReadInt32(); d.pics[i] = (w, h, mips, r.ReadBytes(Count(1))); }
            foreach (var p in d.parts) if (p.pic >= d.pics.Length) throw new InvalidDataException("beschaedigt"); return d;
        }
    }
}
