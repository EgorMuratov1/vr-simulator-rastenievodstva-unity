using System;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class QuestApkBuild
{
    public static void Build()
    {
        EditorUserBuildSettings.buildAppBundle = false;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/GardeningSimulator.unity" },
            locationPathName = Environment.GetEnvironmentVariable("GARDEN_APK"),
            target = BuildTarget.Android
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception($"Android build failed: {report.summary.result}");
    }
}
