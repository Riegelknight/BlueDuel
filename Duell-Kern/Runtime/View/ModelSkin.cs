using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>The pictures of a packed model. They travel beside the model and not in its materials: a shader inside a pack does not survive everywhere.</summary>
    public class ModelSkin : MonoBehaviour
    {
        [Serializable] public class Part { public Renderer renderer; public Texture2D[] pictures; public Color[] colors; }
        public Part[] parts = new Part[0]; /// <summary>The bones in the order of the file, for its movements.</summary>
        public Transform[] nodes = new Transform[0];

        /// <summary>Gives every surface the shader of the game with its own picture. Returns the new materials.</summary>
        public static List<Material> Dress(GameObject model)
        {
            var sh = Shader.Find("Duell/Solid"); var all = new List<Material>(); var skin = model.GetComponentInChildren<ModelSkin>(true);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var p = skin ? Array.Find(skin.parts, x => x.renderer == r) : null; var ms = new Material[Mathf.Max(1, p != null ? p.pictures.Length : r.sharedMaterials.Length)];
                for (int i = 0; i < ms.Length; i++) { var m = ms[i] = new Material(sh); m.SetFloat("_Cull", 0); if (p != null && p.pictures[i]) m.SetTexture("_BaseMap", p.pictures[i]); if (p != null) m.SetColor("_BaseColor", p.colors[i]); all.Add(m); }
                r.sharedMaterials = ms;
            }
            return all;
        }
    }
}
