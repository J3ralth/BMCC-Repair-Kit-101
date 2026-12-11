using UnityEditor;
using UnityEngine;

// Builds the web version into Builds/Web (folder next to Assets).
public static class WebBuild
{
    [MenuItem("Tools/Repair Kit 101/Build Web Version")]
    static void Build()
    {
        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Lobby_2FL.unity" },
            locationPathName = "Builds/Web",
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[WebBuild] {report.summary.result} size={report.summary.totalSize / (1024 * 1024)}MB time={report.summary.totalTime}");
    }
}
