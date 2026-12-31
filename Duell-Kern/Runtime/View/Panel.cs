using System;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>A floating plate with keys that are pressed with the fingertip. One body, everything written lies on it. Origin in the middle of the front, which looks to -z.</summary>
    public class Panel
    {
        public readonly Transform root; public readonly Vector2 size; public object tag; public Action gone;
        /// <summary>Only a place in the air without a plate: the large card stands here.</summary>
        public Panel(Vector2 size) { this.size = size; root = new GameObject("Karte gross").transform; }
        /// <summary>A small dark slip without a golden edge: noticed, but not in the way.</summary>
        public static Panel Slip(Vector2 size) { var p = new Panel(size); p.root.name = "Notiz"; Look.Slab(p.root, size, .01f, .0015f, 0, .004f, Look.Deep, Look.Mat(Look.Slate)); return p; }
        public Panel(string title, Vector2 size)
        {
            this.size = size; root = new GameObject("Tafel").transform;
            Look.Slab(root, size, .012f, .0035f, 0, .006f, Look.Deep, Look.Mat(Look.Gold));
            if (title != null) Text(-size.x / 2 + .02f, size.y / 2 - .03f, size.x - .04f, .036f, .022f, title, Look.Gold, TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;
        }
        /// <summary>x is the left edge, y the middle of the line.</summary>
        public TextMeshPro Text(float x, float y, float w, float h, float height, string s, Color c, TextAlignmentOptions al = TextAlignmentOptions.TopLeft) => Look.Text(root, new Vector3(x + w / 2, y, -Look.Print), new Vector2(w, h), height, s, c, al);
        /// <summary>x and y are the middle of the key.</summary>
        public PokeButton Key(float x, float y, float w, float h, string s, Color c, Action a, float height = .015f) => new PokeButton(root, new Vector3(x, y, 0), new Vector2(w, h), s, c, a, height);

        /// <summary>In front of the player, at arm's length; yaw to the right in degrees.</summary>
        public void Place(Transform eye, float yaw = 0, float dist = .46f, float down = .12f)
        {
            var f = Vector3.ProjectOnPlane(eye.forward, Vector3.up); f = Quaternion.Euler(0, yaw, 0) * (f.sqrMagnitude < .001f ? Vector3.forward : f.normalized);
            var p = eye.position + f * dist + Vector3.down * down; root.SetPositionAndRotation(p, Quaternion.LookRotation(p - eye.position));
        }
        /// <summary>The fingertip is at the plate, a little before or behind it.</summary>
        public bool Near(Vector3 tip) { if (!root || !root.gameObject.activeInHierarchy) return false; var l = root.InverseTransformPoint(tip); return Mathf.Abs(l.x) < size.x / 2 + .03f && Mathf.Abs(l.y) < size.y / 2 + .03f && l.z > -.14f && l.z < .1f; }
        /// <summary>How far away the ray meets the plate, or a huge number.</summary>
        public float Hit(Ray r)
        {
            if (!root || !root.gameObject.activeInHierarchy) return 99; var o = root.InverseTransformPoint(r.origin); var d = root.InverseTransformVector(r.direction); if (Mathf.Abs(d.z) < 1e-4f) return 99; float t = -o.z / d.z; var p = o + d * t; return t > 0 && Mathf.Abs(p.x) < size.x / 2 + .01f && Mathf.Abs(p.y) < size.y / 2 + .01f ? t : 99;
        }
        public void At(Vector3 p, Quaternion q) => root.SetPositionAndRotation(p, q);
        public void Dispose() { gone?.Invoke(); gone = null; if (!root) return; root.gameObject.SetActive(false); UnityEngine.Object.Destroy(root.gameObject); }
    }
}
