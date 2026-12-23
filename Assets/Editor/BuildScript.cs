using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace XRChess.Editor
{
    /// <summary>
    /// Batchmode build and EditMode test entry points.
    /// </summary>
    public static class BuildScript
    {
        const string ApkPath = "Builds/xr-chess.apk";

        /// <summary>
        /// Unity -batchmode -executeMethod XRChess.Editor.BuildScript.BuildAndroid
        /// </summary>
        public static void BuildAndroid()
        {
            try
            {
                if (!Directory.Exists("Builds"))
                    Directory.CreateDirectory("Builds");

                // Ensure scene exists; run light bootstrap scene check
                if (!File.Exists("Assets/Scenes/Main.unity"))
                {
                    Debug.Log("[XRChess] Main scene missing — running bootstrap first.");
                    ProjectBootstrap.RunFromMenu();
                }

                string[] scenes = EditorBuildSettings.scenes
                    .Where(s => s.enabled)
                    .Select(s => s.path)
                    .ToArray();
                if (scenes.Length == 0)
                    scenes = new[] { "Assets/Scenes/Main.unity" };

                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = ApkPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    Debug.LogError($"[XRChess] Android build failed: {report.summary.result}");
                    EditorApplication.Exit(1);
                    return;
                }

                Debug.Log($"[XRChess] Android build OK → {ApkPath} ({report.summary.totalSize} bytes)");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[XRChess] BuildAndroid exception: {ex}");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Unity -batchmode -executeMethod XRChess.Editor.BuildScript.RunEditModeTests
        /// </summary>
        public static void RunEditModeTests()
        {
            try
            {
                var api = ScriptableObject.CreateInstance<TestRunnerApi>();
                var filter = new Filter
                {
                    testMode = TestMode.EditMode
                };

                var finished = false;
                int failCount = 0;
                api.RegisterCallbacks(new TestCallbacks(r =>
                {
                    failCount = r.FailCount;
                    finished = true;
                    Debug.Log($"[XRChess] EditMode tests finished. Failed={r.FailCount} Passed={r.PassCount}");
                }));

                api.Execute(new ExecutionSettings(filter));

                // Spin until callback (batchmode)
                var start = DateTime.UtcNow;
                while (!finished && (DateTime.UtcNow - start).TotalMinutes < 30)
                {
                    System.Threading.Thread.Sleep(200);
                }

                EditorApplication.Exit(failCount == 0 && finished ? 0 : 1);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[XRChess] RunEditModeTests exception: {ex}");
                EditorApplication.Exit(1);
            }
        }

        sealed class TestCallbacks : ICallbacks
        {
            readonly Action<ITestResultAdaptor> _onFinish;
            public TestCallbacks(Action<ITestResultAdaptor> onFinish) => _onFinish = onFinish;
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void RunFinished(ITestResultAdaptor result) => _onFinish(result);
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
        }
    }
}
