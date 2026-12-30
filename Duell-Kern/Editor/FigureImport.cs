using System.IO;
using UnityEditor;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>
    /// How the figures of the spell and trap cards (Resources/Figuren) come into the project: bones and movements, no materials, one small picture. Run once in the Pico project when there are new ones:
    /// the settings stand in the .meta files both projects share, and the newer Unity reads those of the older one. (No AssetPostprocessor: one for pictures makes Unity read every picture of both projects again.)
    /// </summary>
    public static class FigureImport
    {
        const string Dir = "Packages/com.duell.kern/Resources/Figuren";
        public static void Run()
        {
            AssetDatabase.Refresh(); int n = 0;
            foreach (var d in AssetDatabase.GetSubFolders(Dir))
            {
                if (AssetImporter.GetAtPath(d + "/modell.fbx") is ModelImporter i)
                {
                    i.materialImportMode = ModelImporterMaterialImportMode.None; i.animationType = ModelImporterAnimationType.Generic; i.importAnimation = true; i.animationCompression = ModelImporterAnimationCompression.Optimal; i.importBlendShapes = false; i.importCameras = i.importLights = false; i.isReadable = false; i.optimizeGameObjects = false; i.meshCompression = ModelImporterMeshCompression.Low; i.SaveAndReimport(); n++;
                }
                if (AssetImporter.GetAtPath(d + "/tex_0_def.png") is TextureImporter t)
                {
                    t.maxTextureSize = 1024; t.mipmapEnabled = true; t.alphaSource = TextureImporterAlphaSource.None; t.isReadable = false; t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 }); t.SaveAndReimport();
                }
                var g = AssetDatabase.LoadAssetAtPath<GameObject>(d + "/modell.fbx"); var r = g ? g.GetComponentInChildren<SkinnedMeshRenderer>() : null; Debug.Log($"[Figur] {Path.GetFileName(d)}: {(r ? r.sharedMesh.vertexCount + " Punkte, " + r.bones.Length + " Knochen, hoch " + r.sharedMesh.bounds.size : "NICHT LESBAR")}, Bild {(AssetDatabase.LoadAssetAtPath<Texture2D>(d + "/tex_0_def.png") is Texture2D x ? x.width + " " + x.format : "FEHLT")}");
            }
            Debug.Log("[Figur] fertig: " + n);
        }
    }
}
