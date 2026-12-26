using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// DR-095: players get an offline game. Unity's web modules ask for the INTERNET permission although our code never goes
    /// online, so every build without development tools drops it; Android then blocks any connection. Dev builds keep it
    /// (profiler, debugger).
    /// </summary>
    public sealed class OfflineManifest : IPreprocessBuildWithReport, IPostGenerateGradleAndroidProject
    {
        const string Asked = "<uses-permission android:name=\"android.permission.INTERNET\" />";
        const string Removed = "<uses-permission android:name=\"android.permission.INTERNET\" tools:node=\"remove\" />";
        static bool _development;

        public int callbackOrder => 1000;

        public void OnPreprocessBuild(BuildReport report) => _development = (report.summary.options & BuildOptions.Development) != 0;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (_development) return;
            var file = Path.Combine(path, "src/main/AndroidManifest.xml");
            var text = WithoutInternet(File.ReadAllText(file));
            if (!text.Contains(Removed)) throw new BuildFailedException("INTERNET permission not removed: the manifest looks different now (OfflineManifest)");
            File.WriteAllText(file, text);
        }

        public static string WithoutInternet(string manifest) => manifest.Replace(Asked, Removed);
    }
}
