using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class QuestApkFromEditor
{
    [MenuItem("VR Симулятор/Собрать APK для Quest 2")]
    public static void Build()
    {
        var outputDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "outputs"));
        Directory.CreateDirectory(outputDirectory);
        var apk = Path.Combine(outputDirectory, "GardeningSimulator-Quest2.apk");
        var previousBundleSetting = EditorUserBuildSettings.buildAppBundle;
        try
        {
            EditorUserBuildSettings.buildAppBundle = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/GardeningSimulator.unity" },
                locationPathName = apk,
                target = BuildTarget.Android
            });
            if (report.summary.result == BuildResult.Succeeded)
                Debug.Log($"Quest 2 APK: {apk}");
            else
                Debug.LogError($"Quest 2 APK build: {report.summary.result}");
        }
        finally
        {
            EditorUserBuildSettings.buildAppBundle = previousBundleSetting;
        }
    }
}
