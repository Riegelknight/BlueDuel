using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>The main choices as cards that rise from the duel disk and stand behind its upper edge.</summary>
    public class DiskFan
    {
        const float W = .076f, H = .1f; readonly Transform root; readonly List<PokeButton> keys = new List<PokeButton>(); readonly TextMeshPro line; float t;
        public DiskFan(ArmDevice arm)
        {
            root = new GameObject("Auswahl").transform; root.SetParent(arm.hold, false); root.localPosition = new Vector3(.01f, .115f, -.024f); root.localRotation = Quaternion.Euler(-24, 0, 0); line = Look.Text(root, new Vector3(0, H + .018f, 0), new Vector2(.42f, .022f), .0125f, "", Look.Paper); Sfx.Play("draw", root.position);
        }
        public void Add(string text, Color c, Action a) { var b = new PokeButton(root, Vector3.zero, new Vector2(W, H), text, c, a, .0135f); b.root.localScale = Vector3.zero; keys.Add(b); }
        public void Tick(string note)
        {
            t += Clock.Delta * 3.2f; for (int i = 0; i < keys.Count; i++) { if (!keys[i].root) return; float k = Fx.Ease(Mathf.Clamp01(t - i * .22f)), x = i - (keys.Count - 1) / 2f; keys[i].root.localPosition = new Vector3(x * (W + .008f), H / 2 - (1 - k) * .09f, Mathf.Abs(x) * -.006f); keys[i].root.localRotation = Quaternion.Euler(0, x * 5, 0); keys[i].root.localScale = Vector3.one * Mathf.Max(.001f, k); }
            line.text = t > 1.5f ? note : "";
        }
        public void Dispose() { if (!root) return; root.gameObject.SetActive(false); UnityEngine.Object.Destroy(root.gameObject); }
    }
}
