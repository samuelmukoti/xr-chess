using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using XRChess.Core;

namespace XRChess.Editor
{
    /// <summary>
    /// Batchmode build and EditMode test entry points.
    /// </summary>
    public static class BuildScript
    {
        /// <summary>
        /// Unity -batchmode -executeMethod XRChess.Editor.BuildScript.BuildAndroid
        /// Optional env: XRCHESS_KEYSTORE, XRCHESS_KEYSTORE_PASS, XRCHESS_KEY_ALIAS, XRCHESS_KEY_PASS
        /// </summary>
        public static void BuildAndroid()
        {
            try
            {
                if (!Directory.Exists("Builds"))
                    Directory.CreateDirectory("Builds");

                if (!File.Exists("Assets/Scenes/Main.unity"))
                {
                    Debug.Log("[XRChess] Main scene missing — running bootstrap first.");
                    ProjectBootstrap.RunFromMenu();
                }

                Versioning.ApplyToPlayerSettings();
                AppVersion version = Versioning.Read();
                string apkPath = Versioning.DefaultApkPath(version);
                // Also keep a stable path for adb-install.sh convenience.
                string stablePath = "Builds/xr-chess.apk";

                ConfigureAndroidSigning();

                string[] scenes = EditorBuildSettings.scenes
                    .Where(s => s.enabled)
                    .Select(s => s.path)
                    .ToArray();
                if (scenes.Length == 0)
                    scenes = new[] { "Assets/Scenes/Main.unity" };

                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = apkPath,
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

                try
                {
                    File.Copy(apkPath, stablePath, overwrite: true);
                }
                catch (Exception copyEx)
                {
                    Debug.LogWarning($"[XRChess] Could not copy to {stablePath}: {copyEx.Message}");
                }

                Debug.Log($"[XRChess] Android build OK → {apkPath} ({report.summary.totalSize} bytes) version={version}");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[XRChess] BuildAndroid exception: {ex}");
                EditorApplication.Exit(1);
            }
        }

        static void ConfigureAndroidSigning()
        {
            string keystore = Environment.GetEnvironmentVariable("XRCHESS_KEYSTORE");
            string storePass = Environment.GetEnvironmentVariable("XRCHESS_KEYSTORE_PASS");
            string alias = Environment.GetEnvironmentVariable("XRCHESS_KEY_ALIAS");
            string keyPass = Environment.GetEnvironmentVariable("XRCHESS_KEY_PASS");

            bool release = !string.IsNullOrEmpty(keystore) &&
                           !string.IsNullOrEmpty(storePass) &&
                           !string.IsNullOrEmpty(alias) &&
                           !string.IsNullOrEmpty(keyPass) &&
                           File.Exists(keystore);

            if (release)
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = Path.GetFullPath(keystore);
                PlayerSettings.Android.keystorePass = storePass;
                PlayerSettings.Android.keyaliasName = alias;
                PlayerSettings.Android.keyaliasPass = keyPass;
                Debug.Log($"[XRChess] Release signing with keystore {keystore} alias={alias}");
            }
            else
            {
                PlayerSettings.Android.useCustomKeystore = false;
                if (!string.IsNullOrEmpty(keystore) && !File.Exists(keystore))
                    Debug.LogWarning($"[XRChess] XRCHESS_KEYSTORE set but file missing ({keystore}); using debug signing.");
                else
                    Debug.Log("[XRChess] Using debug signing (release keystore env vars not fully set).");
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
