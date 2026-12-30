using System.Linq;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>Compiles the own shaders for the headset without playing or building anything. Errors in a shader are otherwise only seen when it is used.</summary>
    public static class ShaderCheck
    {
        public static void Run()
        {
            int bad = 0, all = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Shader", new[] { "Packages/com.duell.kern/Resources/Shader" }))
            {
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(g)); var sub = ShaderUtil.GetShaderData(sh).GetSubshader(0);
                for (int p = 0; p < sub.PassCount; p++) foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment }) foreach (var keys in new[] { new string[0], new[] { "STEREO_MULTIVIEW_ON" } })
                {
                    var pass = sub.GetPass(p); if (!pass.HasShaderStage(stage)) continue; all++; var r = pass.CompileVariant(stage, keys, ShaderCompilerPlatform.Vulkan, BuildTarget.Android); if (r.Success) continue;
                    bad++; Debug.Log($"[Duell] Shader error: {sh.name} Pass {p} {stage} {string.Join(" ", keys)}: " + string.Join(" | ", r.Messages.Select(m => m.line + ": " + m.message)));
                }
            }
            Debug.Log($"[Duell] Shader: {all} geprueft, {bad} Fehler"); if (Application.isBatchMode) EditorApplication.Exit(bad == 0 && all > 0 ? 0 : 1);
        }
    }
}
