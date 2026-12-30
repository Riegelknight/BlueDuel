using UnityEditor;
using UnityEditor.Android;

namespace Duell.EditorTools
{
    /// <summary>Quest-Duell for the Meta Quest 3.</summary>
    public class QuestBuild : IPostGenerateGradleAndroidProject
    {
        [MenuItem("Duell/Projekt einrichten")]
        public static void Setup() => DuellBuild.Setup("Quest-Duell", "com.questduell.app", AndroidSdkVersions.AndroidApiLevel34, AndroidSdkVersions.AndroidApiLevel34);
        /// <summary>Everything the tests need: project settings, model pack, self test.</summary>
        public static void Prepare() { Setup(); ModelPack.Build(); SelfTest.Run(); }
        [MenuItem("Duell/APK bauen")]
        public static void Apk() { Setup(); DuellBuild.Apk(); }

        public int callbackOrder => 100000;
        public void OnPostGenerateGradleAndroidProject(string path) => DuellBuild.Manifest(path,
            DuellBuild.Perm("com.oculus.permission.HAND_TRACKING") + DuellBuild.Perm("com.oculus.permission.USE_SCENE") +
            DuellBuild.Feature("oculus.software.handtracking", false) + DuellBuild.Feature("com.oculus.feature.BOUNDARYLESS_APP", true));
    }
}
