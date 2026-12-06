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
            const string patch = "      config.devicePixelRatio = /iPhone|iPad|iPod|Android/i.test(navigator.userAgent) ? 1 : Math.min(window.devicePixelRatio || 1, 1.5);\n";
            if (html.Contains(marker) && !html.Contains(patch)) html = html.Replace(marker, patch + marker);
            html = html.Replace("fullscreenContainer.style.width = \"960px\";", "fullscreenContainer.style.width = \"100%\";");
            html = html.Replace("fullscreenContainer.style.height = \"600px\";", "fullscreenContainer.style.height = \"100%\";");
            html = html.Replace("canvas.style.width = \"960px\";", "canvas.style.width = \"100%\";");
            html = html.Replace("canvas.style.height = \"600px\";", "canvas.style.height = \"100%\";");
            const string style = "<style id=\"gift-rush\">html,body{margin:0;padding:0;width:100%;height:100%;overflow:hidden;background:#0b0d16;touch-action:none;overscroll-behavior:none}canvas{touch-action:none}#unity-container,#unity-container.unity-desktop{position:fixed;left:0;top:0;width:100vw;height:100vh;transform:none}#unity-canvas{width:100vw!important;height:100vh!important;background:#0b0d16;display:block}#unity-footer{display:none}#unity-logo{display:none}#unity-loading-bar::before{content:\"GIFT RUSH\";display:block;font:900 54px Arial Black,Arial,sans-serif;color:#f7c948;text-align:center;letter-spacing:6px;margin-bottom:28px;text-shadow:4px 4px 0 #8e1b2a}#unity-loading-bar{left:50%;top:50%;transform:translate(-50%,-50%)}</style>";
            if (!html.Contains("id=\"gift-rush\"")) html = html.Replace("</head>", style + "</head>");
            html = System.Text.RegularExpressions.Regex.Replace(html, "<title>.*?</title>", "<title>Gift Rush</title>");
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
