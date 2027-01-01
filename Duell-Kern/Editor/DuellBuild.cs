using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Duell.EditorTools
{
    /// <summary>The part of the build both projects share. What a headset needs on top stands in the project itself.</summary>
    public static class DuellBuild
    {
        /// <summary>Everything that goes onto the headsets, for both projects in one place.</summary>
        public const string Out = "../Duell-Fertig", Scene = "Assets/Szenen/Main.unity";

        public static void Setup(string product, string id, AndroidSdkVersions min, AndroidSdkVersions target)
        {
            if (!File.Exists(Scene)) { Directory.CreateDirectory(Path.GetDirectoryName(Scene)); EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene), Scene); }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            PlayerSettings.companyName = "Duell"; PlayerSettings.productName = product;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id);
            PlayerSettings.Android.minSdkVersion = min; PlayerSettings.Android.targetSdkVersion = target;
            PlayerSettings.Android.forceInternetPermission = false;
            AssetDatabase.SaveAssets();
        }
        /// <summary>The picture of the app in the headset's library, for every size Android knows.</summary>
        public static void Icons()
        {
            Texture2D T(string f) => AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.duell.kern/Editor/Symbol/" + f + ".png") ?? throw new Exception("Symbol fehlt: " + f); Texture2D full = T("Symbol"), back = T("SymbolHinten"), front = T("SymbolVorn");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any); int n = 0;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android)) { var l = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind); foreach (var i in l) { if (i.maxLayerCount > 1) i.SetTextures(back, front); else i.SetTexture(full); n++; } PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, l); }
            AssetDatabase.SaveAssets(); Debug.Log("[Duell] App-Symbol in " + n + " Groessen gesetzt");
        }
        public static void Apk()
        {
            SelfTest.Run(); Icons(); Directory.CreateDirectory(Out);
            PlayerSettings.Android.bundleVersionCode++; PlayerSettings.bundleVersion = "1.0." + PlayerSettings.Android.bundleVersionCode; EditorUserBuildSettings.buildAppBundle = false; AssetDatabase.SaveAssets();
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = Out + "/" + PlayerSettings.productName + ".apk", target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android });
            Debug.Log("[Duell] Build: " + r.summary.result + ", Fehler " + r.summary.totalErrors); if (r.summary.result != BuildResult.Succeeded) throw new Exception("APK nicht gebaut");
            foreach (var d in Directory.GetDirectories(Out, "*_DoNotShip")) Directory.Delete(d, true);      // only debug data of the build
        }

        /// <summary>Only for probes on the headset (Probe.cs): same number as the last real one, lies outside Duell-Fertig.</summary>
        public static void Test()
        {
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = "_buildlogs/probe.apk", target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android }); if (r.summary.result != BuildResult.Succeeded) throw new Exception("APK nicht gebaut");
            foreach (var d in Directory.GetDirectories("_buildlogs", "*_DoNotShip")) Directory.Delete(d, true);
        }

        // ------------------------------------------------------------------ manifest
        public static string Perm(string n, string extra = "") => $"  <uses-permission android:name=\"{n}\" {extra}/>\n";
        public static string Feature(string n, bool must) => $"  <uses-feature android:name=\"{n}\" android:required=\"{(must ? "true" : "false")}\" />\n";
        /// <summary>Bluetooth and Download folder in, microphone out. INTERNET only for the card pictures after the very first start (ArtLoad); everything about WLAN stays out, duels go over Bluetooth alone.</summary>
        public static void Manifest(string path, string more)
        {
            Insert(Path.Combine(path, "src/main/AndroidManifest.xml"), Perm("android.permission.BLUETOOTH_SCAN", "android:usesPermissionFlags=\"neverForLocation\" ") + Perm("android.permission.BLUETOOTH_CONNECT") + Perm("android.permission.BLUETOOTH_ADVERTISE") +
                Perm("android.permission.MANAGE_EXTERNAL_STORAGE") + Feature("android.hardware.bluetooth_le", true) + Perm("android.permission.INTERNET") + more);
            string gone = ""; foreach (var n in new[] { "ACCESS_NETWORK_STATE", "ACCESS_WIFI_STATE", "CHANGE_WIFI_STATE", "RECORD_AUDIO" }) gone += Perm("android.permission." + n, "tools:node=\"remove\" ");
            Insert(Path.Combine(path, "../launcher/src/main/AndroidManifest.xml"), gone);
        }
        static void Insert(string file, string lines)
        {
            string x = File.ReadAllText(file);
            foreach (var l in lines.Split('\n')) { if (l.Trim() == "") continue; x = Regex.Replace(x, "\\s*<uses-(permission|feature)[^>]*\"" + Regex.Escape(l.Split('"')[1]) + "\"[^>]*/>", ""); }
            if (!x.Contains("xmlns:tools")) x = x.Insert(x.IndexOf("<manifest", StringComparison.Ordinal) + 9, " xmlns:tools=\"http://schemas.android.com/tools\"");
            File.WriteAllText(file, x.Insert(x.IndexOf("<application", StringComparison.Ordinal), "\n" + lines + "  "));
        }
    }
}
