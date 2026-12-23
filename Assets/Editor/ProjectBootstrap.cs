using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using XRChess.App;
using XRChess.Audio;
using XRChess.Board;
using XRChess.Input;
using XRChess.Placement;
using XRChess.UI;

namespace XRChess.Editor
{
    /// <summary>
    /// Idempotent project bootstrap for batchmode:
    /// Unity -batchmode -executeMethod XRChess.Editor.ProjectBootstrap.Run
    /// </summary>
    public static class ProjectBootstrap
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string UrpAssetPath = "Assets/Settings/URP-XRChess.asset";
        const string UrpRendererPath = "Assets/Settings/URP-XRChess-Renderer.asset";

        public static void Run()
        {
            try
            {
                Debug.Log("[XRChess] Bootstrap starting…");
                EnsureFolders();
                ConfigurePlayerSettings();
                ConfigureUrp();
                ConfigureXr();
                CreateMainScene();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[XRChess] Bootstrap complete.");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[XRChess] Bootstrap failed: {ex}");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Same as Run but does not exit the editor (menu use).</summary>
        [MenuItem("XR Chess/Bootstrap Project")]
        public static void RunFromMenu()
        {
            EnsureFolders();
            ConfigurePlayerSettings();
            ConfigureUrp();
            ConfigureXr();
            CreateMainScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[XRChess] Bootstrap complete (menu).");
        }

        static void EnsureFolders()
        {
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Settings");
            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/StreamingAssets/Stockfish");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "samuelmukoti";
            PlayerSettings.productName = "XR Chess";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.samuelmukoti.xrchess");

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetArchitecture(NamedBuildTarget.Android, 1); // ARM64
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel28;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;
            PlayerSettings.Android.forceSDCardPermission = false;
            PlayerSettings.Android.resizableWindow = true;

            // Vulkan only
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.stereoRenderingPath = StereoRenderingPath.Instancing;

            // Input System (XRI / hands / puck)
            try
            {
                PlayerSettings.activeInputHandler = PlayerSettings.ActiveInputHandler.InputSystemPackage;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[XRChess] Could not set activeInputHandler: {ex.Message}");
            }

            // Android XR / OpenXR typically require GameActivity
            try
            {
                PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[XRChess] Could not set GameActivity entry: {ex.Message}");
            }

            EditorUserBuildSettings.SwitchActiveBuildTarget(NamedBuildTarget.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = false;
        }

        static void ConfigureUrp()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UrpRendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, UrpRendererPath);
            }

            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(urp, UrpAssetPath);
            }

            // Performance: MSAA 4x, no HDR, post-processing off where possible
            urp.msaaSampleCount = 4;
            urp.supportsHDR = false;
            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;

            // Disable expensive quality features
            QualitySettings.shadows = ShadowQuality.HardOnly;
            QualitySettings.shadowResolution = ShadowResolution.Medium;
            QualitySettings.antiAliasing = 4;
            QualitySettings.realtimeReflectionProbes = false;
        }

        static void ConfigureXr()
        {
            // Enable OpenXR loader for Android via XR General Settings.
            // XR Plug-in Management settings are often created the first time the Project Settings
            // window opens. We try to assign OpenXR reflectively; if settings are missing, Sam can
            // open XR Plug-in Management once after bootstrap and re-run this method.
            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            if (general == null)
            {
                Debug.LogWarning("[XRChess] XRGeneralSettings for Android unavailable. After first open of Project Settings > XR Plug-in Management, re-run XR Chess/Bootstrap Project.");
            }
            else
            {
                var manager = general.Manager;
                if (manager != null)
                {
                    var trySet = typeof(XRManagerSettings).GetMethod("TrySetLoaders",
                        BindingFlags.Instance | BindingFlags.Public);
                    if (trySet != null)
                    {
                        var openXrLoader = ScriptableObject.CreateInstance<OpenXRLoader>();
                        trySet.Invoke(manager, new object[]
                        {
                            new System.Collections.Generic.List<XRLoader> { openXrLoader }
                        });
                        Debug.Log("[XRChess] Assigned OpenXRLoader for Android.");
                    }
                }
            }

            // Enable Android XR feature group features reflectively so we do not hard-depend on
            // exact feature type names across 1.5.x patch versions.
            EnableOpenXrFeaturesByName(
                "AndroidXRSupportFeature",
                "ARSessionFeature",
                "ARPlaneFeature",
                "ARAnchorFeature",
                "ARRaycastFeature",
                "ARCameraFeature",
                "HandTracking",
                "AndroidXRHandMeshData");

            // Interaction profiles useful for Aura puck + hands
            EnableOpenXrFeaturesByName(
                "HandInteractionProfile",
                "PalmPoseInteraction",
                "EyeGazeInteraction"); // present but unused; Aura has no eye tracking
        }

        static void EnableOpenXrFeaturesByName(params string[] typeNameContains)
        {
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (settings == null)
            {
                Debug.LogWarning("[XRChess] OpenXRSettings for Android not found yet.");
                return;
            }

            var features = settings.GetFeatures<OpenXRFeature>();
            foreach (var feature in features)
            {
                if (feature == null) continue;
                string tn = feature.GetType().Name;
                if (typeNameContains.Any(n => tn.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    feature.enabled = true;
                    Debug.Log($"[XRChess] Enabled OpenXR feature: {tn}");
                }
            }
            EditorUtility.SetDirty(settings);
        }

        static void CreateMainScene()
        {
            Scene scene;
            if (File.Exists(ScenePath))
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                // Idempotent: clear and rebuild root content markers
                var old = GameObject.Find("XRChessRoot");
                if (old != null) UnityEngine.Object.DestroyImmediate(old);
            }
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            var root = new GameObject("XRChessRoot");

            // XR Origin-like camera
            var xrOrigin = new GameObject("XR Origin");
            xrOrigin.transform.SetParent(root.transform, false);
            var cameraOffset = new GameObject("Camera Offset");
            cameraOffset.transform.SetParent(xrOrigin.transform, false);
            var camGo = new GameObject("Main Camera");
            camGo.transform.SetParent(cameraOffset.transform, false);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            cam.allowHDR = false;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<ARCameraManager>();
            camGo.AddComponent<ARCameraBackground>();

            // AR session + managers
            var arSession = new GameObject("AR Session");
            arSession.transform.SetParent(root.transform, false);
            arSession.AddComponent<ARSession>();
            arSession.AddComponent<ARInputManager>();

            var arSessionOrigin = xrOrigin;
            var planeManager = arSessionOrigin.AddComponent<ARPlaneManager>();
            var anchorManager = arSessionOrigin.AddComponent<ARAnchorManager>();
            var raycastManager = arSessionOrigin.AddComponent<ARRaycastManager>();

            // Lighting: single directional, no post
            var lightGo = new GameObject("Directional Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            light.color = new Color(1f, 0.98f, 0.94f);

            // Board
            var boardGo = new GameObject("ChessBoard");
            boardGo.transform.SetParent(root.transform, false);
            boardGo.SetActive(false);
            var boardView = boardGo.AddComponent<ChessBoardView>();

            // Placement
            var placeGo = new GameObject("Placement");
            placeGo.transform.SetParent(root.transform, false);
            var placement = placeGo.AddComponent<BoardPlacementController>();
            placement.Configure(planeManager, anchorManager, raycastManager, boardGo.transform);

            // Input
            var inputGo = new GameObject("Input");
            inputGo.transform.SetParent(root.transform, false);
            var input = inputGo.AddComponent<ChessInputController>();

            // HUD
            var hudGo = new GameObject("HUD");
            hudGo.transform.SetParent(root.transform, false);
            hudGo.transform.localPosition = new Vector3(0.35f, 1.2f, 0.6f);
            var hud = hudGo.AddComponent<GameHudPanel>();

            // Audio
            var audioGo = new GameObject("Audio");
            audioGo.transform.SetParent(root.transform, false);
            var audio = audioGo.AddComponent<ChessAudioHooks>();

            // Session
            var sessionGo = new GameObject("GameSession");
            sessionGo.transform.SetParent(root.transform, false);
            var session = sessionGo.AddComponent<GameSessionController>();
            session.Configure(boardView, input, placement, hud, audio);

            root.AddComponent<XrChessApp>();

            // XR Interaction Manager (required by XRI grab)
            var xri = new GameObject("XR Interaction Manager");
            xri.transform.SetParent(root.transform, false);
            xri.AddComponent<UnityEngine.XR.Interaction.Toolkit.XRInteractionManager>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            Debug.Log($"[XRChess] Scene saved: {ScenePath}");
        }
    }
}
