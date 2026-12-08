using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Ascension.EditorTools
{
    // Ascension > Build Windows (PC) Version : a desktop version to play on the computer
    // (no VR: look with the mouse/arrow keys). Output: Builds/Windows/AscensionL2.exe.
    // Switches back to Android afterwards so the phone build is unaffected.
    public static class BuildWindows
    {
        [MenuItem("Ascension/Build Windows (PC) Version")]
        public static void Build()
        {
            Directory.CreateDirectory("Builds/Windows");
            var log = new System.Text.StringBuilder("Windows build started " + System.DateTime.Now + "\n");
            try
            {
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = "Builds/Windows/AscensionL2.exe",
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.None
                });
                var sum = report.summary;
                log.AppendLine($"Result: {sum.result}  Errors: {sum.totalErrors}  Time: {sum.totalTime}");
                foreach (var step in report.steps)
                    foreach (var m in step.messages)
                        if (m.type == LogType.Error || m.type == LogType.Exception) log.AppendLine("ERROR: " + m.content);
            }
            catch (System.Exception e) { log.AppendLine("EXCEPTION: " + e); }
            File.WriteAllText("Builds/windows_build_log.txt", log.ToString());
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Debug.Log("[Ascension] Windows build finished. See Builds/windows_build_log.txt");
        }
    }
}
