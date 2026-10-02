using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace BattingTrainer.EditorTools
{
    /// <summary>Player/OpenXR settings for Meta Quest and a one-click APK build.</summary>
    public static class QuestBuild
    {
        public static string ApkPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/BattingTrainer.apk"));

        [MenuItem("Batting Trainer/Configure Quest Build")]
        public static void Configure()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "ScarletParadoxG";
            PlayerSettings.productName = "Batting Trainer";
            PlayerSettings.SetApplicationIdentifier(android, "com.scarletparadoxg.battingtrainer");
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

            var xr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (xr != null)
            {
                xr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
                foreach (var f in xr.GetFeatures())
                {
                    if (f is OculusTouchControllerProfile || f is MetaQuestTouchPlusControllerProfile || f is MetaQuestTouchProControllerProfile)
                        f.enabled = true;
                    if (f.GetType().Name == "MetaQuestFeature") f.enabled = true;
                }
                EditorUtility.SetDirty(xr);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Quest build settings applied (Android, IL2CPP ARM64, Vulkan, API 32+, OpenXR Touch profiles).");
        }

        [MenuItem("Batting Trainer/Build Quest APK")]
        public static void Build()
        {
            Configure();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/BattingTrainer.unity" },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"Quest build {report.summary.result}: {ApkPath} ({report.summary.totalSize / (1024f * 1024f):0.0} MB, {report.summary.totalErrors} errors)");
        }
    }
}
