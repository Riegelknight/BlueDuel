using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>"-nur leben": how much every model really moves while it just stands there. Joints of the body only, without wings, cloth and hair; in heights of the model.
    /// _buildlogs/leben.txt: id;recorded;body;head;hands;joints;name</summary>
    public static partial class PlayTest
    {
        static IEnumerator Lives(List<int> ids)
        {
            Time.captureDeltaTime = 1 / 10f; var part = Arg("-teil").Split('/'); if (part.Length == 2) { int r = int.Parse(part[0]), m = int.Parse(part[1]); ids = ids.Where((_, i) => i % m == r).ToList(); } var lines = new List<string>(); var ci = CultureInfo.InvariantCulture; bool names = Arg("-karten") != "";
            for (int g = 0; g < ids.Count; g += 12)
            {
                var l = new List<(int id, Monster m, Transform t, bool clip, Transform[] j, Vector3[] lo, Vector3[] hi)>(); foreach (int id in ids.Skip(g).Take(12))
                {
                    GameObject p = null; AnimationClip[] clips = null; bool ok = false; game.StartCoroutine(Library.LoadModel(id, (x, y) => { p = x; clips = y; ok = true; })); while (!ok) yield return null; if (!p) continue;
                    var t = new GameObject("Platz").transform; t.position = new Vector3(l.Count * 5, 50, 0); var m = Monster.Create(p, clips, t, Library.Meters(id), 1, id); m.Dissolve = 0; var all = m.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(s => s.bones).Where(b => b).Distinct().ToArray();
                    var j = all.Where(b => !Regex.IsMatch(b.name, "wing|finger|hair|mant|skirt|cape|cloak|coat|ribbon|cloth|sleeve|belt|ear|_end|muffler|scarf", RegexOptions.IgnoreCase)).ToArray(); if (names) Debug.Log($"[Leben] {id} Animation {string.Join("+", (clips ?? new AnimationClip[0]).Where(c => c).Select(c => c.name + " " + c.length.ToString("0.0")))}: " + string.Join(" ", all.Select(b => b.name + "<" + b.parent.name)));
                    l.Add((id, m, t, clips != null && clips.Any(c => c && c.name.ToLowerInvariant().Contains("idle")), j, j.Select(_ => Vector3.one * 99).ToArray(), j.Select(_ => Vector3.one * -99).ToArray()));
                }
                for (int q = 0; q < 50; q++) { yield return new WaitForEndOfFrame(); if (q > 2) foreach (var x in l) for (int k = 0; k < x.j.Length; k++) { var v = (x.j[k].position - x.t.position) / x.m.Height; x.lo[k] = Vector3.Min(x.lo[k], v); x.hi[k] = Vector3.Max(x.hi[k], v); } yield return null; }
                foreach (var x in l)
                {
                    float Way(int k) => (x.hi[k] - x.lo[k]).magnitude; float Of(string p) { var w = Enumerable.Range(0, x.j.Length).Where(k => Regex.IsMatch(x.j[k].name, p, RegexOptions.IgnoreCase)).Select(Way).ToList(); return w.Count == 0 ? -1 : w.Max(); } var s = Enumerable.Range(0, x.j.Length).Select(Way).OrderBy(w => w).ToList();
                    lines.Add(string.Format(ci, "{0};{1};{2:0.000};{3:0.000};{4:0.000};{5};{6}", x.id, x.clip ? 1 : 0, s.Count == 0 ? 0 : s[s.Count / 2], Of("head"), Of("hand"), s.Count, Txt.Name(Library.Get(x.id)))); Object.Destroy(x.t.gameObject); Library.Release(x.id);
                }
            }
            Time.captureDeltaTime = 0; File.WriteAllLines("_buildlogs/leben.txt", lines); Debug.Log($"[Spieltest] ok: {lines.Count} Modelle, Bewegung im Stand gemessen");
        }
    }
}
