using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Patterns > Build for Quest: makes Builds/ShiftStudiosPatterns.apk (release, every scene ticked in the
/// Build Profiles list) and writes a short report next to it (Builds/last-build.txt).
/// Install it with Build And Run in Build Profiles, Meta Quest Developer Hub or adb.
/// </summary>
public static class QuestBuild
{
    public const string ApkPath = "Builds/ShiftStudiosPatterns.apk";
    public const string ReportPath = "Builds/last-build.txt";

    [MenuItem("Patterns/Build for Quest")]
    public static void BuildForQuest()
    {
        // Runs after the menu call returns, so the editor isn't blocked by whoever called the menu.
        EditorApplication.delayCall += Build;
    }

    static void Build()
    {
        Directory.CreateDirectory("Builds");
        if (File.Exists(ReportPath)) File.Delete(ReportPath);
        string text;
        try
        {
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            text = $"result {s.result}\nsize MB {s.totalSize / 1048576f:F1}\ntime {s.totalTime}\nerrors {s.totalErrors} warnings {s.totalWarnings}\n";
            foreach (var step in report.steps)
                foreach (var m in step.messages.Where(m => m.type == LogType.Error || m.type == LogType.Exception))
                    text += $"ERROR [{step.name}] {m.content}\n";
        }
        catch (System.Exception e)
        {
            text = "exception " + e;
        }
        File.WriteAllText(ReportPath, text);
        Debug.Log("[QuestBuild] " + text);
    }
}
