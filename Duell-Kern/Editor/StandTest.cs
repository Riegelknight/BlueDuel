using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>"-nur stand": measures the real surface of every model while it moves: how deep it dives, how high it floats, how far beside its place it stands. All in heights of the model.
    /// _buildlogs/stand.txt: id;height;lowest;highest;x;z;name</summary>
    public static partial class PlayTest
    {
        static IEnumerator Stands(List<int> ids)
        {
            Time.captureDeltaTime = 1 / 10f; var part = Arg("-teil").Split('/'); if (part.Length == 2) { int r = int.Parse(part[0]), m = int.Parse(part[1]); ids = ids.Where((_, i) => i % m == r).ToList(); } var lines = new List<string>(); var bake = new Mesh(); var c = CultureInfo.InvariantCulture; int bad = 0;
            for (int g = 0; g < ids.Count; g += 12)
            {
                var l = new List<(int id, Monster m, Transform t)>(); foreach (int id in ids.Skip(g).Take(12))
                {
                    GameObject p = null; AnimationClip[] clips = null; bool ok = false; game.StartCoroutine(Library.LoadModel(id, (x, y) => { p = x; clips = y; ok = true; })); while (!ok) yield return null; if (!p) { errors.Add("Modell fehlt: " + id); continue; }
                    var t = new GameObject("Platz").transform; t.position = new Vector3(l.Count * 5, 50, 0); var m = Monster.Create(p, clips, t, Library.Meters(id), 1, id); m.Dissolve = 0; l.Add((id, m, t));
                }
                var low = l.Select(_ => 0f).ToArray(); var high = l.Select(_ => 0f).ToArray(); var side = l.Select(_ => Vector2.zero).ToArray(); const int n = 6; yield return null;
                for (int q = 0; q < n; q++)
                {
                    var i = Frames(4); while (i.MoveNext()) yield return null; yield return new WaitForEndOfFrame();
                    for (int k = 0; k < l.Count; k++)
                    {
                        var ys = new List<float>(); var xs = new List<float>(); var zs = new List<float>(); void Take(Vector3[] v, Matrix4x4 w) { foreach (var a in v) { var b = w.MultiplyPoint3x4(a) - l[k].t.position; xs.Add(b.x); ys.Add(b.y); zs.Add(b.z); } }
                        foreach (var r in l[k].m.GetComponentsInChildren<SkinnedMeshRenderer>()) { r.BakeMesh(bake, true); Take(bake.vertices, r.transform.localToWorldMatrix); } foreach (var r in l[k].m.GetComponentsInChildren<MeshFilter>()) if (r.name != "Schatten" && r.sharedMesh && r.sharedMesh.isReadable) Take(r.sharedMesh.vertices, r.transform.localToWorldMatrix);
                        if (ys.Count == 0) continue; ys.Sort(); xs.Sort(); zs.Sort(); float h = l[k].m.Height; low[k] += ys[ys.Count / 100] / h / n; high[k] += ys[ys.Count - 1 - ys.Count / 100] / h / n; side[k] += new Vector2(xs[xs.Count / 20] + xs[xs.Count - 1 - xs.Count / 20], zs[zs.Count / 20] + zs[zs.Count - 1 - zs.Count / 20]) / 2 / h / n;
                    }
                }
                for (int k = 0; k < l.Count; k++) { if (low[k] < -.12f) bad++; lines.Add(string.Format(c, "{0};{1:0.000};{2:0.000};{3:0.000};{4:0.000};{5:0.000};{6}", l[k].id, l[k].m.Height, low[k], high[k], side[k].x, side[k].y, Txt.Name(Library.Get(l[k].id)))); Object.Destroy(l[k].t.gameObject); Library.Release(l[k].id); }
            }
            Time.captureDeltaTime = 0; File.WriteAllLines("_buildlogs/stand.txt", lines); Debug.Log($"[Spieltest] ok: {lines.Count} Modelle gemessen, {bad} stehen zu tief");
        }
    }
}
