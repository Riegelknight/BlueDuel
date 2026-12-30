using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>"-nur pose": how every model stands there. Pictures from the front, 12 x 8 on a sheet (bilder/pose*.jpg), and _buildlogs/pose.txt: sheet/row/column;id;name;fighter;clips;T;joints.
    /// T: how far both arms are stretched out to the sides, 1 = like a scarecrow. Measured on the surface, so that it also finds skeletons whose names the game does not know.</summary>
    public static partial class PlayTest
    {
        static IEnumerator Poses(List<int> ids)
        {
            const int s = 160, w = 12, h = 8; Time.captureDeltaTime = 1 / 10f; var part = Arg("-teil").Split('/'); if (part.Length == 2) { int r = int.Parse(part[0]), m = int.Parse(part[1]); ids = ids.Where((_, i) => i % m == r).ToList(); }
            var c = new GameObject("Foto").AddComponent<Camera>(); c.enabled = false; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.5f, .56f, .52f); c.fieldOfView = 24; c.nearClipPlane = .05f; var rt = new RenderTexture(s, s, 24) { antiAliasing = 4 }; c.targetTexture = rt; var lines = new List<string>();
            for (int page = 0; page * w * h < ids.Count; page++)
            {
                var sheet = new Texture2D(s * w, s * h, TextureFormat.RGB24, false); var todo = ids.Skip(page * w * h).Take(w * h).ToList();
                for (int g = 0; g < todo.Count; g += w)
                {
                    var l = new List<(int id, Monster m, int clips)>();
                    foreach (int id in todo.Skip(g).Take(w))
                    {
                        GameObject p = null; AnimationClip[] clips = null; bool ok = false; game.StartCoroutine(Library.LoadModel(id, (x, y) => { p = x; clips = y; ok = true; })); while (!ok) yield return null; var t = new GameObject("Platz").transform; t.position = new Vector3(l.Count * 6, 50, 0);
                        if (!p) { errors.Add("Modell fehlt: " + id); Object.Destroy(t.gameObject); continue; } var m = Monster.Create(p, clips, t, Library.Meters(id), 1, id); m.Dissolve = 0; l.Add((id, m, clips?.Length ?? 0));
                    }
                    var i = Frames(6); while (i.MoveNext()) yield return null; yield return new WaitForEndOfFrame();
                    for (int k = 0; k < l.Count; k++)
                    {
                        var m = l[k].m; var at = m.transform.position; var b = Surface(m.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.name != "Schatten").ToList()); float big = Mathf.Max(b.size.y, b.size.x, .15f);
                        c.transform.position = b.center + new Vector3(.12f, .12f, 1).normalized * (big * 2.7f + b.extents.z); c.transform.LookAt(b.center); c.Render(); RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, s, s), k * s, (h - 1 - g / w) * s); RenderTexture.active = null;
                        var joints = m.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(r => r.bones).Where(x => x).Distinct().ToList();
                        lines.Add(string.Format(CultureInfo.InvariantCulture, "{0}/{1}/{2};{3};{4};{5};{6};{7:0.00};{8}", page + 1, g / w + 1, k + 1, l[k].id, Txt.Name(Library.Get(l[k].id)), m.Biped ? "ja" : "nein", l[k].clips, Stretched(m, b), string.Join(" ", joints.Select(x => (x.parent ? x.parent.name : "") + ">" + x.name))));
                    }
                    foreach (var x in l) { Object.Destroy(x.m.transform.parent.gameObject); Library.Release(x.id); }
                }
                sheet.Apply(); Directory.CreateDirectory("_buildlogs/bilder"); File.WriteAllBytes($"_buildlogs/bilder/pose{page + 1}.jpg", sheet.EncodeToJPG(90)); Object.Destroy(sheet);
            }
            Time.captureDeltaTime = 0; Object.Destroy(c.gameObject); File.WriteAllLines("_buildlogs/pose.txt", lines); Debug.Log($"[Spieltest] ok: {lines.Count} Modelle fotografiert");
        }

        /// <summary>The outer thirds of a scarecrow lie at one height, on both sides alike, far above the ground, and nothing hangs below them.</summary>
        static float Stretched(Monster m, Bounds b)
        {
            var pts = new List<Vector3>(); var bake = new Mesh(); foreach (var r in m.GetComponentsInChildren<SkinnedMeshRenderer>()) { r.BakeMesh(bake, true); var w = r.transform.localToWorldMatrix; foreach (var v in bake.vertices) pts.Add(w.MultiplyPoint3x4(v)); } Object.Destroy(bake); if (pts.Count < 20 || b.size.x < b.size.y * .55f) return 0;
            float mid = b.center.x, half = b.extents.x, worst = 1; for (int s = -1; s <= 1; s += 2)
            {
                var ys = pts.Where(p => (p.x - mid) * s > half * .55f).Select(p => (p.y - b.min.y) / b.size.y).OrderBy(y => y).ToList(); if (ys.Count < 5) return 0; float lo = ys[ys.Count / 20], hi = ys[ys.Count - 1 - ys.Count / 20];
                worst = Mathf.Min(worst, Mathf.Clamp01(1.3f - (hi - lo) * 1.6f) * Mathf.Clamp01((lo - .35f) * 5));
            }
            return worst;
        }
    }
}
