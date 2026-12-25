using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Windows standalone build that starts windowed at 1920x1080.
/// Menu: Build/Windows Windowed (1920x1080)
/// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod BuildWindowed.BuildCli [-buildPath Builds/Windows]
/// </summary>
public static class BuildWindowed
{
    const int Width = 1920;
    const int Height = 1080;
    const string DefaultOutputDir = "Builds/Windows";

    [MenuItem("Build/Windows Windowed (1920x1080)")]
    public static void BuildFromMenu()
    {
        var path = Build(DefaultOutputDir);
        if (path != null)
            EditorUtility.RevealInFinder(path);
    }

    // Command line entry point; exits with non-zero code on failure.
    public static void BuildCli()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-buildPath");
        string dir = (i >= 0 && i + 1 < args.Length) ? args[i + 1] : DefaultOutputDir;
        EditorApplication.Exit(Build(dir) != null ? 0 : 1);
    }

    static void ApplyWindowedSettings()
    {
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = Width;
        PlayerSettings.defaultScreenHeight = Height;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.allowFullscreenSwitch = true;
    }

    static string Build(string outputDir)
    {
        ApplyWindowedSettings();

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.LogError("No enabled scenes in Build Settings.");
            return null;
        }

        string exeName = PlayerSettings.productName + ".exe";
        string exePath = Path.Combine(outputDir, exeName);
        Directory.CreateDirectory(outputDir);

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"Build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
            return null;
        }

        Debug.Log($"Build succeeded: {Path.GetFullPath(exePath)} ({report.summary.totalSize / (1024 * 1024)} MB)");
        return exePath;
    }
}
