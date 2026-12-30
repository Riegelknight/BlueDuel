using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace Duell.EditorTools
{
    /// <summary>
    /// Reads modell.igm: a monster out of the user's own game disc, already turned into Unity's directions.
    /// Skeleton, one skinned mesh with a surface per picture, and the movement "idle"; behind it further ones may follow, each with its name ("defense", "attack": Obelisk, Werkstatt~/obelisk).
    /// </summary>
    [ScriptedImporter(1, "igm")]
    public class IgmImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext x)
        {
            using (var r = new BinaryReader(File.OpenRead(x.assetPath)))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "IGM1") throw new Exception("keine igm-Datei: " + x.assetPath);
                string Word() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16())); Vector3 V3() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); Quaternion Q() => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var root = new GameObject(Path.GetFileNameWithoutExtension(x.assetPath)); root.AddComponent<Animator>(); int n = r.ReadInt32(); var node = new Transform[n]; var path = new string[n];
                for (int i = 0; i < n; i++) { string name = Word(); int up = r.ReadInt32(); var t = node[i] = new GameObject(name).transform; t.SetParent(up < 0 ? root.transform : node[up], false); t.localPosition = V3(); t.localRotation = Q(); t.localScale = V3(); path[i] = up < 0 ? name : path[up] + "/" + name; }
                n = r.ReadInt32(); var bones = new Transform[n]; var bind = new Matrix4x4[n]; for (int i = 0; i < n; i++) { bones[i] = node[r.ReadInt32()]; for (int k = 0; k < 16; k++) bind[i][k] = r.ReadSingle(); }
                n = r.ReadInt32(); var pos = new Vector3[n]; var nor = new Vector3[n]; var uv = new Vector2[n]; var w = new BoneWeight[n];
                for (int i = 0; i < n; i++) pos[i] = V3(); for (int i = 0; i < n; i++) nor[i] = V3(); for (int i = 0; i < n; i++) uv[i] = new Vector2(r.ReadSingle(), 1 - r.ReadSingle());
                for (int i = 0; i < n; i++) { w[i].boneIndex0 = r.ReadInt32(); w[i].boneIndex1 = r.ReadInt32(); w[i].boneIndex2 = r.ReadInt32(); w[i].boneIndex3 = r.ReadInt32(); }
                for (int i = 0; i < n; i++) { w[i].weight0 = r.ReadSingle(); w[i].weight1 = r.ReadSingle(); w[i].weight2 = r.ReadSingle(); w[i].weight3 = r.ReadSingle(); }
                var mesh = new Mesh { name = "haut" }; if (n > 65535) mesh.indexFormat = IndexFormat.UInt32; mesh.vertices = pos; mesh.normals = nor; mesh.uv = uv; mesh.boneWeights = w; mesh.bindposes = bind; mesh.subMeshCount = r.ReadInt32(); var mats = new Material[mesh.subMeshCount]; var sh = Shader.Find("Universal Render Pipeline/Lit");
                for (int s = 0; s < mats.Length; s++) { mats[s] = new Material(sh) { name = Word() }; var f = new int[r.ReadInt32()]; for (int i = 0; i < f.Length; i++) f[i] = r.ReadInt32(); mesh.SetTriangles(f, s, false); x.AddObjectToAsset(mats[s].name, mats[s]); }
                mesh.RecalculateBounds(); var skin = new GameObject("haut").AddComponent<SkinnedMeshRenderer>(); skin.transform.SetParent(root.transform, false); skin.sharedMesh = mesh; skin.bones = bones; skin.rootBone = node[0]; skin.sharedMaterials = mats; skin.localBounds = mesh.bounds; x.AddObjectToAsset("haut", mesh);
                for (string what = "idle"; ; what = Word())
                {
                    float end = r.ReadSingle(); n = r.ReadInt32(); if (n == 0 || end <= 0) break;
                    var c = new AnimationClip { name = what, frameRate = 30 };
                    for (int i = 0; i < n; i++)
                    {
                        string p = path[r.ReadInt32()]; var at = new float[r.ReadInt32()]; for (int k = 0; k < at.Length; k++) at[k] = r.ReadSingle();
                        for (int kind = 0; kind < 3; kind++)
                        {
                            int m = r.ReadInt32(); if (m == 0) continue; int size = kind == 1 ? 4 : 3; var v = new float[m, size]; for (int k = 0; k < m; k++) for (int j = 0; j < size; j++) v[k, j] = r.ReadSingle();
                            if (size == 4) for (int k = 1; k < m; k++) { float d = 0; for (int j = 0; j < 4; j++) d += v[k, j] * v[k - 1, j]; if (d < 0) for (int j = 0; j < 4; j++) v[k, j] = -v[k, j]; }      // the short way round
                            for (int j = 0; j < size; j++)
                            {
                                var curve = new AnimationCurve(); var keys = new Keyframe[m]; for (int k = 0; k < m; k++) { float a = k == 0 ? 0 : (v[k, j] - v[k - 1, j]) / Mathf.Max(1e-4f, at[k] - at[k - 1]), b = k == m - 1 ? a : (v[k + 1, j] - v[k, j]) / Mathf.Max(1e-4f, at[k + 1] - at[k]); if (k == 0) a = b; keys[k] = new Keyframe(at[k], v[k, j], (a + b) / 2, (a + b) / 2); }
                                curve.keys = keys; AnimationUtility.SetEditorCurve(c, EditorCurveBinding.FloatCurve(p, typeof(Transform), (kind == 0 ? "m_LocalPosition." : kind == 1 ? "m_LocalRotation." : "m_LocalScale.") + "xyzw"[j]), curve);
                            }
                        }
                    }
                    c.EnsureQuaternionContinuity(); var set = AnimationUtility.GetAnimationClipSettings(c); set.loopTime = what != "attack"; AnimationUtility.SetAnimationClipSettings(c, set); x.AddObjectToAsset(what, c); if (r.BaseStream.Position >= r.BaseStream.Length) break;
                }
                x.AddObjectToAsset("modell", root); x.SetMainObject(root);
            }
        }
    }
}
