using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProspectorJourney.EditorTools
{
    public static class StandaloneBuilder
    {
        [MenuItem("ProspectorJourney/Build/Build Windows Standalone")]
        public static void BuildWindowsPlayer()
        {
            string outputFolder = @"C:\Users\almer\Downloads\Build";
            string outputExe = Path.Combine(outputFolder, "ProspectorJourney.exe");

            if (!Directory.Exists(outputFolder))
            {
                Directory.CreateDirectory(outputFolder);
            }

            // Ensure Standalone uses Mono2x if IL2CPP is not installed for Windows
            try
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                Debug.Log("[StandaloneBuilder] Set Standalone scripting backend to Mono2x.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[StandaloneBuilder] Could not set scripting backend via NamedBuildTarget: {ex.Message}");
            }

            string[] scenes = new string[]
            {
                "Assets/Prospector-journey/Mainmenu/Mainmenu scene.unity",
                "Assets/Prospector-journey/Tutorial/Tutorial scene.unity",
                "Assets/Prospector-journey/Room/Room scene.unity"
            };

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputExe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            Debug.Log($"[StandaloneBuilder] Starting Windows Standalone build to '{outputExe}'...");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[StandaloneBuilder] BUILD SUCCEEDED! Total time: {summary.totalTime.TotalSeconds:F1}s, Size: {summary.totalSize / (1024 * 1024)} MB");
            }
            else
            {
                Debug.LogError($"[StandaloneBuilder] BUILD FAILED! Result: {summary.result}, Errors: {summary.totalErrors}");
            }
        }
    }
}
