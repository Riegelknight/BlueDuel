using System.Linq;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>A small slip over the duel disk, where the cards of the menu rise otherwise: how far the files are, or what is wrong with them. Nothing waits for it and there is nothing to press on it.</summary>
    public class FileNote
    {
        readonly ArmDevice arm; Panel slip; TextMeshPro text; Transform bar; string shown; bool loading; const float Wide = .27f, Bar = .235f;
        public FileNote(ArmDevice arm) { this.arm = arm; }
        /// <summary>What stands there right now, empty when nothing is to be seen.</summary>
        public string Shown => slip != null && slip.root && slip.root.gameObject.activeInHierarchy ? shown : "";
        /// <summary>part: 0 to 1 while something is being loaded, below 0 for a message. high: the cards of the menu are up, so it goes above them.</summary>
        public void Tick(string say, float part, bool hidden, bool high)
        {
            if (string.IsNullOrEmpty(say)) { slip?.Dispose(); slip = null; shown = null; return; }
            bool load = part >= 0; if (slip == null || !slip.root || load != loading || !load && say != shown) Build(say, load);
            if (slip.root.gameObject.activeSelf == hidden) slip.root.gameObject.SetActive(!hidden); if (hidden) return;
            if (say != shown) { shown = say; text.text = say; }
            slip.root.localPosition = new Vector3(.01f, .115f, -.024f) + Quaternion.Euler(-24, 0, 0) * new Vector3(0, high ? .145f + slip.size.y / 2 : slip.size.y / 2, 0);
            if (bar) { float w = Bar * Mathf.Clamp(part, .01f, 1); bar.localScale = new Vector3(w, .005f, .001f); bar.localPosition = new Vector3((w - Bar) / 2, -.019f, -Look.Print); }
        }
        void Build(string say, bool load)
        {
            slip?.Dispose(); loading = load; shown = say; bar = null; const float full = .4f; int lines = load ? 0 : say.Split('\n').Sum(l => Mathf.Max(1, Mathf.CeilToInt(l.Length / 50f)));
            slip = Panel.Slip(load ? new Vector2(Wide, .06f) : new Vector2(say.Length < 24 ? .17f : full, .022f + lines * .0165f)); slip.root.SetParent(arm.hold, false); slip.root.localRotation = Quaternion.Euler(-24, 0, 0);
            if (!load) { text = slip.Text(-slip.size.x / 2 + .01f, 0, slip.size.x - .02f, slip.size.y - .008f, .0125f, say, Look.Paper, TextAlignmentOptions.Center); return; }
            text = slip.Text(-Bar / 2, .015f, Bar, .02f, .0125f, say, Look.Paper, TextAlignmentOptions.Center); slip.Text(-Bar / 2, -.003f, Bar, .016f, .01f, Txt.Of("files.play"), Look.Dim, TextAlignmentOptions.Center);
            Look.Prim(PrimitiveType.Cube, slip.root, new Vector3(0, -.019f, 0), new Vector3(Bar, .005f, .001f), Look.Slate); bar = Look.Prim(PrimitiveType.Cube, slip.root, Vector3.zero, Vector3.one * .001f, Look.Mint).transform;
        }
    }
}
