using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// The Patterns menu: one-click builds of every scene ticked in the Build Profiles list.
///   Build for Windows: Builds/Windows/Patterns.exe (PC VR through SteamVR / Quest Link)
///   Build for Quest:   Builds/ShiftStudiosPatterns.apk (install with Build And Run, Meta Quest Developer Hub or adb)
/// A short report is written to Builds/last-build.txt after each build.
/// </summary>
public static class PatternsBuild
{
    public const string WindowsPath = "Builds/Windows/Patterns.exe";
    public const string ApkPath = "Builds/ShiftStudiosPatterns.apk";
    public const string ReportPath = "Builds/last-build.txt";

    [MenuItem("Patterns/Build for Windows")]
    public static void BuildForWindows()
    {
        // Runs after the menu call returns, so the editor isn't blocked by whoever called the menu.
        EditorApplication.delayCall += () => Build(WindowsPath, BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone);
    }

    [MenuItem("Patterns/Build for Quest")]
    public static void BuildForQuest()
    {
        EditorApplication.delayCall += () => Build(ApkPath, BuildTarget.Android, BuildTargetGroup.Android);
    }

    static void Build(string path, BuildTarget target, BuildTargetGroup group)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        if (File.Exists(ReportPath)) File.Delete(ReportPath);
        string text;
        try
        {
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path,
                target = target,
                targetGroup = group,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            text = $"{target}: {path}\nresult {s.result}\nsize MB {s.totalSize / 1048576f:F1}\ntime {s.totalTime}\nerrors {s.totalErrors} warnings {s.totalWarnings}\n";
            foreach (var step in report.steps)
                foreach (var m in step.messages.Where(m => m.type == LogType.Error || m.type == LogType.Exception))
                    text += $"ERROR [{step.name}] {m.content}\n";
        }
        catch (System.Exception e)
        {
            text = "exception " + e;
        }
        File.WriteAllText(ReportPath, text);
        Debug.Log("[PatternsBuild] " + text);
    }
}
