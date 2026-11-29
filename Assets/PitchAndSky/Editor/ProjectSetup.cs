using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PitchAndSky.EditorTools
{
    /// <summary>
    /// One-time project setup so nothing has to be configured by hand:
    /// creates the game scene, adds it to the build, and sets Android options.
    /// Also adds a "Pitch & Sky" menu with a one-click Android build.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string ApkPath = "Builds/CricketPitchAndSky.apk";

        static ProjectSetup()
        {
            EditorApplication.delayCall += EnsureSetUp;
        }

        static void EnsureSetUp()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool created = false;
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory("Assets/Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                created = true;
            }
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0 || scenes[0].path != ScenePath)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            ApplyPlayerSettings();
            if (created)
            {
                EditorSceneManager.OpenScene(ScenePath);
                Debug.Log("Cricket: Pitch & Sky is set up. Press the Play button at the top to try it.");
            }
        }

        static void ApplyPlayerSettings()
        {
            if (PlayerSettings.productName != "Cricket: Pitch & Sky") PlayerSettings.productName = "Cricket: Pitch & Sky";
            if (PlayerSettings.companyName == "DefaultCompany") PlayerSettings.companyName = "PitchAndSky";
            // Placeholder app id. It must be unique on Google Play; change it before publishing.
            var android = NamedBuildTarget.Android;
            if (PlayerSettings.GetApplicationIdentifier(android).StartsWith("com.DefaultCompany") ||
                string.IsNullOrEmpty(PlayerSettings.GetApplicationIdentifier(android)))
                PlayerSettings.SetApplicationIdentifier(android, "com.pitchandsky.cricket");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            EnsureClassicInputEnabled();
        }

        /// <summary>
        /// The prototype reads touches with Unity's classic Input class. If the project was set to
        /// "new Input System only", switch to "Both" so it keeps working.
        /// </summary>
        static void EnsureClassicInputEnabled()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop != null && prop.intValue == 1)
            {
                prop.intValue = 2;
                so.ApplyModifiedProperties();
                Debug.LogWarning("Switched 'Active Input Handling' to 'Both'. Please close and reopen Unity once.");
            }
        }

        [MenuItem("Pitch & Sky/Open game scene")]
        static void OpenScene()
        {
            EnsureSetUp();
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Pitch & Sky/Build Android APK")]
        public static void BuildAndroidApk()
        {
            EnsureSetUp();
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                EditorUtility.DisplayDialog("Android support missing",
                    "Unity's Android module is not installed.\n\nOpen Unity Hub > Installs > your Unity version > (cog) Add modules > tick 'Android Build Support' (with OpenJDK and Android SDK & NDK Tools), then try again.",
                    "OK");
                return;
            }
            // 64-bit build, needed by modern phones and by Google Play.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;
            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.Log("APK built: " + Path.GetFullPath(ApkPath));
                EditorUtility.RevealInFinder(ApkPath);
            }
            else
            {
                EditorUtility.DisplayDialog("Build failed", "The Android build did not finish. Check the Console window for the red error lines.", "OK");
            }
        }
    }
}
