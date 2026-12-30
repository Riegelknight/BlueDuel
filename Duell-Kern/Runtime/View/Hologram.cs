using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// A monster without a model: the figure alone stands on the field as a hologram with depth, without the frame and background of the card picture.
    /// The picture pack holds two files for each: holo_ID.jpg are the colours, form_ID.png says in red what belongs to the figure and in green how far it stands out.
    /// </summary>
    public static class Hologram
    {
        static Mesh grid;

        /// <summary>Both pictures; null when the pack does not know this card. The caller destroys both.</summary>
        public static IEnumerator Load(int id, Action<Texture, Texture> done)
        {
            Texture2D art = null, form = null; if (Library.HoloIds.Contains(id)) { yield return Library.Art("holo_" + id, t => art = t); if (art) yield return Library.Art("form_" + id, t => form = t); }
            if (!art || !form) { if (art) UnityEngine.Object.Destroy(art); if (form) UnityEngine.Object.Destroy(form); done(null, null); yield break; }
            done(Soft(art), Soft(form));
        }
        /// <summary>With smaller steps, otherwise it flickers from far away.</summary>
        static Texture Soft(Texture2D t)
        {
            var soft = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = "Hologramm" };
            Graphics.Blit(t, soft); soft.GenerateMips(); UnityEngine.Object.Destroy(t); return soft;
        }
        /// <summary>1 x 1 plane, foot in the middle at 0, picture towards -z like everything that is read.</summary>
        public static Mesh Grid
        {
            get
            {
                if (grid) return grid; const int c = 56; var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                for (int y = 0; y <= c; y++) for (int x = 0; x <= c; x++) { var p = new Vector2((float)x / c, (float)y / c); uv.Add(p); v.Add(new Vector3(p.x - .5f, p.y, 0)); if (x < c && y < c) { int i = y * (c + 1) + x; t.AddRange(new[] { i, i + c + 1, i + 1, i + 1, i + c + 1, i + c + 2 }); } }
                grid = new Mesh { name = "Hologramm" }; grid.SetVertices(v); grid.SetUVs(0, uv); grid.SetTriangles(t, 0); grid.bounds = new Bounds(new Vector3(0, .5f, 0), new Vector3(1.2f, 1.2f, .8f)); return grid;
            }
        }
    }
}
