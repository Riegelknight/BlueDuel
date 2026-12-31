using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>"-nur groesse": every model exactly as it stands on the field, with its pose: how large it is there. Writes its surface to Quest-Duell/_buildlogs/netz/id.bin (height of the monster, number of triangles, their corners),
    /// from which Werkstatt~/groesse/wirkung.py reckons how large it looks and what size it should have.</summary>
    public static partial class PlayTest
    {
        static IEnumerator Sizes(List<int> ids)
        {
            const string dir = "Y:/Unity/Quest-Duell/_buildlogs/netz/"; Directory.CreateDirectory(dir); Time.captureDeltaTime = 1 / 10f; var part = Arg("-teil").Split('/'); if (part.Length == 2) { int r = int.Parse(part[0]), m = int.Parse(part[1]); ids = ids.Where((_, i) => i % m == r).ToList(); } int done = 0; var bake = new Mesh();
            for (int g = 0; g < ids.Count; g += 12)
            {
                var l = new List<(int id, Monster m, Transform t)>(); foreach (int id in ids.Skip(g).Take(12))
                {
                    GameObject p = null; AnimationClip[] clips = null; bool ok = false; game.StartCoroutine(Library.LoadModel(id, (x, y) => { p = x; clips = y; ok = true; })); while (!ok) yield return null; if (!p) continue;
                    var t = new GameObject("Platz").transform; t.position = new Vector3(l.Count * 5, 50, 0); var m = Monster.Create(p, clips, t, Library.Meters(id), 1, id); m.Dissolve = 0; l.Add((id, m, t));
                }
                for (int q = 0; q < 12; q++) yield return null; yield return new WaitForEndOfFrame();
                foreach (var x in l)
                {
                    var tri = new List<Vector3>(); foreach (var r in x.m.transform.GetChild(0).GetComponentsInChildren<Renderer>())
                    {
                        if (!r.enabled) continue; Mesh mesh; Matrix4x4 to; if (r is SkinnedMeshRenderer s) { s.BakeMesh(bake, true); mesh = bake; to = r.transform.localToWorldMatrix; } else { mesh = r.GetComponent<MeshFilter>()?.sharedMesh; to = r.transform.localToWorldMatrix; if (!mesh || !mesh.isReadable) continue; }
                        var v = mesh.vertices; foreach (int k in mesh.triangles) tri.Add(to.MultiplyPoint3x4(v[k]) - x.t.position);
                    }
                    if (tri.Count > 0) { using var w = new BinaryWriter(File.Create(dir + x.id + ".bin")); w.Write(x.m.Height); w.Write(tri.Count / 3); foreach (var p in tri) { w.Write(p.x); w.Write(p.y); w.Write(p.z); } done++; } else Debug.Log("[Groesse] ohne Netz: " + x.id);
                    Object.Destroy(x.t.gameObject); Library.Release(x.id);
                }
            }
            Time.captureDeltaTime = 0; Debug.Log($"[Spieltest] ok: {done} Modelle auf dem Feld vermessen");
        }
    }
}
