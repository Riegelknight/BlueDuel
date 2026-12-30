using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>A question about the own hand cards is asked at the hand itself: above the fan stands what is wanted, the cards that fit have a frame of light (HandView.only). No second copy of the cards.</summary>
    public class HandFrame
    {
        const float PlateH = .052f, KeyW = .085f; readonly Transform root; readonly Transform top; readonly float plate; float grown;
        public readonly int nr; public readonly string words;
        public HandFrame(int nr, string title, string line, List<(string text, Color color, Action act)> keys)
        {
            this.nr = nr; words = title; root = new GameObject("Handrahmen").transform;
            top = new GameObject("Schild").transform; top.SetParent(root, false); plate = .3f; float all = plate + keys.Count * (KeyW + .012f), x = -all / 2 + plate / 2; var s = Look.Slab(top, new Vector2(plate, PlateH), .012f, .003f, 0, .005f, Look.Deep, Look.Mat(Look.Mint)).transform; s.localPosition = new Vector3(x, 0, 0);
            Look.Text(top, new Vector3(x, line == "" ? 0 : .008f, -Look.Print), new Vector2(plate - .02f, .026f), .0185f, title, Look.Paper).fontStyle = FontStyles.Bold; if (line != "") Look.Text(top, new Vector3(x, -.014f, -Look.Print), new Vector2(plate - .02f, .015f), .0108f, line, Look.Dim);
            x += plate / 2 + .012f + KeyW / 2; foreach (var k in keys) { new PokeButton(top, new Vector3(x, 0, .001f), new Vector2(KeyW, PlateH - .008f), k.text, k.color, k.act, .0145f); x += KeyW + .012f; }
        }
        public void Tick(HandView hand, bool shown)
        {
            if (!root) return; if (root.gameObject.activeSelf != shown) root.gameObject.SetActive(shown); if (!shown) return; grown = Mathf.MoveTowards(grown, 1, Clock.Delta * 4); float e = Fx.Ease(grown);
            root.SetPositionAndRotation(hand.Middle, hand.Face); top.localPosition = new Vector3(0, .108f + PlateH / 2, .008f); top.localScale = Vector3.one * Mathf.Max(.01f, e);
        }
        public void Dispose() { if (!root) return; root.gameObject.SetActive(false); UnityEngine.Object.Destroy(root.gameObject); }
    }
}
