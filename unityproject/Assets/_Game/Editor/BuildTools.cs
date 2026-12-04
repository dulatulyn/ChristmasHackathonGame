using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Christmas.EditorTools
{
    public static class BuildTools
    {
        static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        public static string WebOutput => Path.Combine(RepoRoot, "Builds", "WebGL");
        public static string ServerOutput => Path.Combine(RepoRoot, "Builds", "Server");

        [MenuItem("Christmas/Build/WebGL Client")]
        public static void BuildWebGL()
        {
            var options = new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = WebOutput,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };
            if (Run(options)) PatchWebPage();
        }

        static void PatchWebPage()
        {
            string path = Path.Combine(WebOutput, "index.html");
            if (!File.Exists(path)) return;
            string html = File.ReadAllText(path);
            const string marker = "      var script = document.createElement(\"script\");";
            const string patch = "      config.devicePixelRatio = 1;\n";
            if (html.Contains(marker) && !html.Contains(patch)) html = html.Replace(marker, patch + marker);
            File.WriteAllText(path, html);
        }

        [MenuItem("Christmas/Build/Linux Dedicated Server")]
        public static void BuildServer()
        {
            var options = new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = Path.Combine(ServerOutput, "ChristmasServer.x86_64"),
                target = BuildTarget.StandaloneLinux64,
                targetGroup = BuildTargetGroup.Standalone,
                subtarget = (int)StandaloneBuildSubtarget.Server,
                options = BuildOptions.None,
            };
            Run(options);
        }

        [MenuItem("Christmas/Build/Both")]
        public static void BuildBoth()
        {
            BuildServer();
            BuildWebGL();
        }

        static string[] Scenes() => EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

        static bool Run(BuildPlayerOptions options)
        {
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            string size = $"{summary.totalSize / (1024f * 1024f):0.0} MB";
            if (summary.result == BuildResult.Succeeded)
                Debug.Log($"Build {options.target} succeeded: {size} in {summary.totalTime.TotalSeconds:0}s -> {options.locationPathName}");
            else
                Debug.LogError($"Build {options.target} failed: {summary.result}, {summary.totalErrors} errors");
            return summary.result == BuildResult.Succeeded;
        }
    }
}
