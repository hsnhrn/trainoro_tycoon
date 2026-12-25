using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>Development APK for the phone check (Builds/Android, git-ignored); also runs headless: -executeMethod Trainoro.EditorTools.PhoneBuild.DevApk.</summary>
    public static class PhoneBuild
    {
        [MenuItem("Trainoro/Build Phone Dev APK")]
        public static void DevApk()
        {
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Trainoro/Scenes/TrainingHall.unity" },
                locationPathName = "Builds/Android/TrainoroTTC_dev.apk",
                target = BuildTarget.Android,
                options = BuildOptions.Development,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[Trainoro] Build " + report.summary.result + " in " + report.summary.totalTime.TotalSeconds.ToString("F0") + " s, errors " + report.summary.totalErrors);
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
