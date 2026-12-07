using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LastShift.Editor
{
    public static class PlaytestBuilds
    {
        private const string Scene = "Assets/LastShift/LastShift.unity";

        [MenuItem("Last Shift/Build/Desktop Web")]
        public static void BuildDesktopWeb()
        {
            Build(BuildTarget.WebGL, "Builds/Web");
        }

        [MenuItem("Last Shift/Build/Android APK")]
        public static void BuildAndroid()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.lastshift.playtest");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, "Builds/Android/The Last Shift.apk");
        }

        public static void VerifyProject()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene) == null ||
                Resources.Load<Shader>("HotelColor") == null ||
                Resources.Load<AudioClip>("ShrinkThroughWall") == null)
                throw new BuildFailedException("The game scene, hotel shader, or shrink sound could not be imported.");
            Debug.Log("The Last Shift project assets and scripts imported successfully.");
        }

        private static void Build(BuildTarget target, string output)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target))
                throw new BuildFailedException("Install " + target + " Build Support for this editor in Unity Hub.");
            PlayerSettings.productName = "The Last Shift";
            PlayerSettings.bundleVersion = "0.1.0";
            Directory.CreateDirectory(Path.GetDirectoryName(output) ?? "Builds");
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                target = target,
                locationPathName = output,
                options = BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"The {target} build ended with {report.summary.result}.");
        }
    }
}
