using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
public static class HeadsetApkBuilder
{
    static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
    static string RequestFile => Path.Combine(ProjectRoot, "build-android.request");
    static string OutputDirectory => Path.GetFullPath(Path.Combine(ProjectRoot, "..", "..", "outputs"));

    static HeadsetApkBuilder()
    {
        if (File.Exists(RequestFile))
            EditorApplication.update += StartWhenReady;
    }

    static void StartWhenReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer)
            return;
        EditorApplication.update -= StartWhenReady;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Unable to activate Android.");
            EditorApplication.delayCall += StartWhenReady;
            return;
        }
        if (!File.Exists(RequestFile)) return;
        File.Delete(RequestFile);
        Build();
    }

    [MenuItem("Build/Build Quest 2 and PICO APK")]
    public static void Build()
    {
        Directory.CreateDirectory(OutputDirectory);
        var status = Path.Combine(OutputDirectory, "comfort-build-status.txt");
        var apk = Path.Combine(OutputDirectory, "GardeningSimulator-Comfort-Quest2-PICO.apk");
        File.WriteAllText(status, "Building Android APK");
        try
        {
            EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;
            var settings = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            var meta = settings == null ? null : settings.GetFeature<UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature>();
            var pico = settings == null ? null : settings.GetFeature<PicoControllerProfile>();
            if (EditorUserBuildSettings.selectedBuildTargetGroup != BuildTargetGroup.Android ||
                meta == null || !meta.enabled || pico == null || !pico.enabled)
                throw new BuildFailedException("Android OpenXR target or its Quest/PICO profiles could not be activated.");
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/GardeningSimulator.unity" },
                locationPathName = apk,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException(report.summary.result + " (" + report.summary.totalErrors + " errors)");
            File.WriteAllText(status, "Succeeded: " + apk);
        }
        catch (Exception ex)
        {
            File.WriteAllText(status, "Failed: " + ex.Message);
            throw;
        }
    }
}