using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>Development APK for the phone check (Builds/Android, git-ignored); also runs headless: -executeMethod Trainoro.EditorTools.PhoneBuild.DevApk.</summary>
    public static class PhoneBuild
    {
        [MenuItem("Trainoro/Build Phone Dev APK")]
        public static void DevApk() => Build("Builds/Android/TrainoroTTC_dev.apk", BuildOptions.Development);

        /// <summary>The same game without development extras (profiler, DevStats): what players would get, for memory checks.</summary>
        [MenuItem("Trainoro/Build Phone Plain APK")]
        public static void PlainApk() => Build("Builds/Android/TrainoroTTC_plain.apk", BuildOptions.None);

        /// <summary>
        /// The store format (AAB). Without the owner's own signing key Unity signs it with a debug key: good for checks,
        /// but no store takes it.
        /// </summary>
        [MenuItem("Trainoro/Build Store AAB (check)")]
        public static void StoreAab()
        {
            bool before = EditorUserBuildSettings.buildAppBundle;
            EditorUserBuildSettings.buildAppBundle = true;
            try { Build("Builds/Android/TrainoroTTC.aab", BuildOptions.None); }
            finally { EditorUserBuildSettings.buildAppBundle = before; }
        }

        static void Build(string path, BuildOptions options)
        {
            var opts = new BuildPlayerOptions
            {
                scenes = System.Array.ConvertAll(System.Array.FindAll(EditorBuildSettings.scenes, x => x.enabled), x => x.path), // the club buildings too
                locationPathName = path,
                target = BuildTarget.Android,
                options = options,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[Trainoro] Build " + report.summary.result + " in " + report.summary.totalTime.TotalSeconds.ToString("F0") + " s, errors " + report.summary.totalErrors);
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
