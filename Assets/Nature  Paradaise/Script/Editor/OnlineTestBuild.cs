using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Windows development build for testing against the local server. It must be a development build:
/// release builds refuse plain http (http://localhost:5080).
/// Menu: Nature Paradise → Build Online Test (Windows). Batch: -executeMethod OnlineTestBuild.Build
/// </summary>
public static class OnlineTestBuild
{
    const string Output = "Builds/OnlineTest/NatureParadise.exe";

    [MenuItem("Nature Paradise/Build Online Test (Windows)")]
    public static void Build()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(Output));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development,
        });

        var summary = report.summary;
        Debug.Log($"[BUILD] {summary.result}: {Path.GetFullPath(Output)} ({summary.totalErrors} error, {summary.totalTime:mm\\:ss})");
        if (Application.isBatchMode) EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        else if (summary.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(Output);
    }
}
