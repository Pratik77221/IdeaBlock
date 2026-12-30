using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace IdeaBlock.EditorTools
{
    /// <summary>Builds the APK from the menu, or from a command line with -executeMethod IdeaBlock.EditorTools.BuildApk.Build.</summary>
    public static class BuildApk
    {
        const string Output = "Builds/ideablock.apk";

        [MenuItem("IdeaBlock/Build APK for PICO")]
        public static void Build()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/IdeaBlock/Scenes/Main.unity" },
                locationPathName = Output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
            });
            bool worked = report.summary.result == BuildResult.Succeeded;
            Debug.Log(worked ? "Built " + Path.GetFullPath(Output) : "The build failed. See the errors above.");
            if (Application.isBatchMode) EditorApplication.Exit(worked ? 0 : 1);
        }
    }
}
