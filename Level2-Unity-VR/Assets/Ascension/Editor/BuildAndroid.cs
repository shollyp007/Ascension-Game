using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Ascension.EditorTools
{
    // Ascension > Build Android APK : prepares Cardboard's Android requirements and builds an APK
    // to <project>/Builds/Ascension-L2.apk. A summary is written to Builds/build_log.txt.
    public static class BuildAndroid
    {
        const string OutDir = "Builds";
        const string Apk = "Builds/Ascension-L2.apk";

        [MenuItem("Ascension/Build Android APK")]
        public static void Build()
        {
            Directory.CreateDirectory(OutDir);
            var log = new System.Text.StringBuilder();
            log.AppendLine("Build started " + System.DateTime.Now);

            try
            {
                PrepareCardboard(log);

                PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity; // Cardboard needs the classic Activity
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26; // Cardboard library needs API 26+
                PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
                EditorUserBuildSettings.buildAppBundle = false;

                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length == 0) scenes = new[] { "Assets/Ascension/Scenes/L2_TestOfFaith.unity" };
                log.AppendLine("Scenes: " + string.Join(", ", scenes));

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = Apk,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                });

                var sum = report.summary;
                log.AppendLine($"Result: {sum.result}");
                log.AppendLine($"Errors: {sum.totalErrors}  Warnings: {sum.totalWarnings}");
                log.AppendLine($"Size: {sum.totalSize / (1024f * 1024f):0.0} MB  Time: {sum.totalTime}");
                foreach (var step in report.steps)
                    foreach (var m in step.messages)
                        if (m.type == LogType.Error || m.type == LogType.Exception)
                            log.AppendLine("ERROR: " + m.content);
            }
            catch (System.Exception e)
            {
                log.AppendLine("EXCEPTION: " + e);
            }
            File.WriteAllText(Path.Combine(OutDir, "build_log.txt"), log.ToString());
            Debug.Log("[Ascension] Android build finished. See Builds/build_log.txt");
        }

        // Cardboard needs AndroidX and a few Google libraries added to Gradle.
        static void PrepareCardboard(System.Text.StringBuilder log)
        {
            string tplDir = Path.Combine(BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None), "Tools", "GradleTemplates");
            string dst = "Assets/Plugins/Android";
            Directory.CreateDirectory(dst);

            string main = Path.Combine(dst, "mainTemplate.gradle");
            if (!File.Exists(main))
            {
                string src = File.ReadAllText(Path.Combine(tplDir, "mainTemplate.gradle"));
                const string deps =
                    "    implementation 'androidx.appcompat:appcompat:1.6.1'\n" +
                    "    implementation 'com.google.android.gms:play-services-vision:20.1.3'\n" +
                    "    implementation 'com.google.android.material:material:1.6.1'\n" +
                    "    implementation 'com.google.protobuf:protobuf-javalite:3.19.4'\n";
                if (src.Contains("**DEPS**")) src = src.Replace("**DEPS**", deps + "**DEPS**");
                else log.AppendLine("WARNING: **DEPS** marker not found in mainTemplate.gradle");
                File.WriteAllText(main, src);
                log.AppendLine("Created " + main);
            }

            string props = Path.Combine(dst, "gradleTemplate.properties");
            if (!File.Exists(props))
            {
                string src = File.ReadAllText(Path.Combine(tplDir, "gradleTemplate.properties"));
                if (!src.Contains("android.useAndroidX")) src += "\nandroid.useAndroidX=true";
                if (!src.Contains("android.enableJetifier")) src += "\nandroid.enableJetifier=true\n";
                File.WriteAllText(props, src);
                log.AppendLine("Created " + props);
            }
            AssetDatabase.Refresh();
        }
    }
}
