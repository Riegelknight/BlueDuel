using UnityEditor;
using UnityEditor.Android;

namespace Duell.EditorTools
{
    /// <summary>Pico-Duell for the PICO 4 (Android 10).</summary>
    public class PicoBuild : IPostGenerateGradleAndroidProject
    {
        [MenuItem("Duell/Projekt einrichten")]
        public static void Setup() => DuellBuild.Setup("Pico-Duell", "com.picoduell.app", AndroidSdkVersions.AndroidApiLevel29, AndroidSdkVersions.AndroidApiLevelAuto);
        /// <summary>Everything the tests need: project settings, model pack, self test.</summary>
        public static void Prepare() { Setup(); ModelPack.Build(); SelfTest.Run(); }
        [MenuItem("Duell/APK bauen")]
        public static void Apk() { Setup(); DuellBuild.Apk(); }

        public int callbackOrder => 100000;
        /// <summary>Android 10 still has the old Bluetooth rights, asks for the location when searching, and reads the Download folder the old way (the PICO SDK switches that on itself).</summary>
        public void OnPostGenerateGradleAndroidProject(string path) => DuellBuild.Manifest(path,
            DuellBuild.Perm("android.permission.BLUETOOTH") + DuellBuild.Perm("android.permission.BLUETOOTH_ADMIN") + DuellBuild.Perm("android.permission.ACCESS_FINE_LOCATION") +
            DuellBuild.Perm("android.permission.READ_EXTERNAL_STORAGE") + DuellBuild.Perm("android.permission.WRITE_EXTERNAL_STORAGE"));
    }
}
