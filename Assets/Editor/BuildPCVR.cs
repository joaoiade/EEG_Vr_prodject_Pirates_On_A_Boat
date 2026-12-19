using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildPCVR
{
    const string ProductName = "PiratesOnABoat";

    [MenuItem("Tools/Pirates/Build PC VR (Quest Link)")]
    static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Build PC VR", "Stop Play mode first.", "OK");
            return;
        }

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            EditorUtility.DisplayDialog("Build PC VR", "No scenes in File > Build Profiles > Scene List.", "OK");
            return;
        }

        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", ProductName));
        string exe = Path.Combine(folder, ProductName + ".exe");

        bool switching = EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64;
        if (!EditorUtility.DisplayDialog("Build PC VR",
                "Builds a Windows VR app for Meta Quest over Link / Air Link.\n\n" +
                "Scenes, in order:\n  " + string.Join("\n  ", scenes.Select(Path.GetFileNameWithoutExtension)) + "\n\n" +
                $"Output: {exe}\n\n" +
                (switching ? "Unity first switches the platform to Windows, which can take several minutes.\n\n" : "") +
                "Save your open scenes first: the build uses the saved versions.",
                "Build", "Cancel"))
            return;

        if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var standalone = UnityEditor.Build.NamedBuildTarget.Standalone;
        if (PlayerSettings.GetScriptingBackend(standalone) != ScriptingImplementation.Mono2x)
        {
            PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.Mono2x);
            Debug.Log("[Build] Scripting backend set to Mono (IL2CPP needs Visual Studio C++ tools).");
        }
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,
            new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });

        Directory.CreateDirectory(folder);
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[Build] Succeeded in {summary.totalTime.TotalMinutes:0.0} min, " +
                      $"{summary.totalSize / (1024f * 1024f):0} MB: {exe}");
            EditorUtility.RevealInFinder(exe);
        }
        else
        {
            Debug.LogError($"[Build] {summary.result} with {summary.totalErrors} error(s). See the errors above in the Console.");
        }
    }
}
