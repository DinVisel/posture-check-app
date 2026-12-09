using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Exports the iOS Xcode project to Builds/iOS. Open Builds/iOS/Unity-iPhone.xcodeproj, pick a signing team, and run.
/// Menu: Tools > Posture Check > Build iOS Xcode Project. Batch: -executeMethod BuildIOS.Build
/// </summary>
public static class BuildIOS
{
    const string OutputPath = "Builds/iOS";

    [MenuItem("Tools/Posture Check/Build iOS Xcode Project")]
    public static void Build()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);

        ArSetup.Apply();
        SceneWiring.Wire(); // make sure Main.unity has every component before building

        Directory.CreateDirectory(OutputPath);
        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = OutputPath,
            target = BuildTarget.iOS,
            targetGroup = BuildTargetGroup.iOS,
            options = BuildOptions.Development, // keeps Debug.Log output readable in the Xcode console
        };
        var report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;
        Debug.Log($"BUILD-RESULT {summary.result} in {summary.totalTime:mm\\:ss} -> {OutputPath}/Unity-iPhone.xcodeproj");
        if (Application.isBatchMode) EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
