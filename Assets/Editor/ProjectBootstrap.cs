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
using XRChess.BoardView;
using XRChess.Input;
using XRChess.Placement;
using XRChess.UI;
using XRChess.Updates;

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

        static readonly BindingFlags StaticAny =
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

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
            EnsureFolder("Assets/Plugins/Android");
            EnsureFolder("Assets/Plugins/Android/xrchess.androidlib");
            EnsureFolder("Assets/Plugins/Android/xrchess.androidlib/res/xml");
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

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.stereoRenderingPath = StereoRenderingPath.Instancing;

            // Unity 6.7 removed PlayerSettings.activeInputHandler; set via SerializedObject.
            SetActiveInputHandler(1); // 1 = Input System Package

            try
            {
                PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[XRChess] Could not set GameActivity entry: {ex.Message}");
            }

            Versioning.ApplyToPlayerSettings();

            EditorUserBuildSettings.SwitchActiveBuildTarget(NamedBuildTarget.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = false;
        }

        static void SetActiveInputHandler(int value)
        {
            const string assetPath = "ProjectSettings/ProjectSettings.asset";
            var assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning("[XRChess] ProjectSettings.asset not found for activeInputHandler.");
                return;
            }

            var so = new SerializedObject(assets[0]);
            SerializedProperty prop = so.FindProperty("activeInputHandler");
            if (prop == null)
            {
                Debug.LogWarning("[XRChess] activeInputHandler property missing on ProjectSettings.asset.");
                return;
            }

            prop.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[XRChess] Set activeInputHandler={value} via SerializedObject.");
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

            urp.msaaSampleCount = 4;
            urp.supportsHDR = false;
            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;

            QualitySettings.shadows = UnityEngine.ShadowQuality.HardOnly;
            QualitySettings.shadowResolution = UnityEngine.ShadowResolution.Medium;
            QualitySettings.antiAliasing = 4;
            QualitySettings.realtimeReflectionProbes = false;
        }

        static void ConfigureXr()
        {
            EnsureXrSettingsAssets();

            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            if (general == null)
            {
                Debug.LogWarning("[XRChess] XRGeneralSettings for Android still unavailable after EnsureXrSettingsAssets.");
            }
            else
            {
                var manager = general.Manager;
                if (manager != null)
                {
                    bool assigned = UnityEditor.XR.Management.Metadata.XRPackageMetadataStore.AssignLoader(
                        manager,
                        "UnityEngine.XR.OpenXR.OpenXRLoader",
                        BuildTargetGroup.Android);
                    Debug.Log(assigned
                        ? "[XRChess] Assigned OpenXRLoader via XRPackageMetadataStore."
                        : "[XRChess] XRPackageMetadataStore.AssignLoader returned false.");
                    EditorUtility.SetDirty(manager);
                    EditorUtility.SetDirty(general);
                }
            }

            try
            {
                var refresh = FindType("UnityEditor.XR.OpenXR.Features.FeatureHelpers")
                    ?.GetMethod("RefreshFeatures", StaticAny, null, new[] { typeof(BuildTargetGroup) }, null);
                refresh?.Invoke(null, new object[] { BuildTargetGroup.Android });
                Debug.Log("[XRChess] FeatureHelpers.RefreshFeatures(Android) invoked.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[XRChess] FeatureHelpers.RefreshFeatures failed: {ex.Message}");
            }

            EnableOpenXrFeaturesByName(
                "AndroidXRSupportFeature",
                "ARSessionFeature",
                "ARPlaneFeature",
                "ARAnchorFeature",
                "ARRaycastFeature",
                "ARCameraFeature",
                "HandTracking",
                "HandInteractionProfile",
                "PalmPoseInteraction");

            // Aura has no eye tracking; requiring the feature filters the APK from the device.
            DisableOpenXrFeaturesByName("EyeGazeInteraction");
            // Android XR Hand Mesh Data is deprecated (OpenXR warning).
            DisableOpenXrFeaturesByName("AndroidXRHandMeshData", "HandMeshData");
        }

        /// <summary>
        /// Batchmode never opens Project Settings, so XR assets must be created explicitly.
        /// </summary>
        static void EnsureXrSettingsAssets()
        {
            try
            {
                var perTargetType = typeof(XRGeneralSettingsPerBuildTarget);
                var getOrCreate = perTargetType.GetMethod(
                    "GetOrCreateSettingsForBuildTarget",
                    StaticAny,
                    null,
                    new[] { typeof(BuildTargetGroup) },
                    null);
                if (getOrCreate != null)
                {
                    getOrCreate.Invoke(null, new object[] { BuildTargetGroup.Android });
                    Debug.Log("[XRChess] XRGeneralSettingsPerBuildTarget.GetOrCreateSettingsForBuildTarget(Android).");
                }
                else
                {
                    Debug.LogWarning("[XRChess] GetOrCreateSettingsForBuildTarget not found.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[XRChess] Ensure XRGeneralSettings failed: {ex.Message}");
            }

            try
            {
                Type packageSettingsType = FindType("UnityEditor.XR.OpenXR.OpenXRPackageSettings");
                if (packageSettingsType == null)
                {
                    Debug.LogWarning("[XRChess] OpenXRPackageSettings type not found (FeatureHelpers assembly).");
                    return;
                }

                var getOrCreateInstance = packageSettingsType.GetMethod("GetOrCreateInstance", StaticAny);
                if (getOrCreateInstance == null)
                {
                    Debug.LogWarning("[XRChess] OpenXRPackageSettings.GetOrCreateInstance not found.");
                    return;
                }

                getOrCreateInstance.Invoke(null, null);
                Debug.Log("[XRChess] OpenXRPackageSettings.GetOrCreateInstance().");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[XRChess] Ensure OpenXRPackageSettings failed: {ex.Message}");
            }
        }

        static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullName, throwOnError: false);
                if (t != null) return t;
            }
            return null;
        }

        static void EnableOpenXrFeaturesByName(params string[] typeNameContains)
        {
            SetOpenXrFeaturesEnabled(true, typeNameContains);
        }

        static void DisableOpenXrFeaturesByName(params string[] typeNameContains)
        {
            SetOpenXrFeaturesEnabled(false, typeNameContains);
        }

        static void SetOpenXrFeaturesEnabled(bool enabled, params string[] typeNameContains)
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
                Type ft = feature.GetType();
                string tn = ft.Name;
                string full = ft.FullName ?? tn;

                // Substring matching previously also enabled Meta/Oculus hand features.
                if (full.IndexOf("Meta", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    full.IndexOf("Oculus", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    tn.StartsWith("Meta", StringComparison.OrdinalIgnoreCase) ||
                    tn.StartsWith("Oculus", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!typeNameContains.Any(n => tn.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0))
                    continue;

                feature.enabled = enabled;
                Debug.Log($"[XRChess] {(enabled ? "Enabled" : "Disabled")} OpenXR feature: {tn}");
            }

            EditorUtility.SetDirty(settings);
        }

        static void CreateMainScene()
        {
            Scene scene;
            if (File.Exists(ScenePath))
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var old = GameObject.Find("XRChessRoot");
                if (old != null) UnityEngine.Object.DestroyImmediate(old);
            }
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            var root = new GameObject("XRChessRoot");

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

            var arSession = new GameObject("AR Session");
            arSession.transform.SetParent(root.transform, false);
            arSession.AddComponent<ARSession>();
            arSession.AddComponent<ARInputManager>();

            var planeManager = xrOrigin.AddComponent<ARPlaneManager>();
            var anchorManager = xrOrigin.AddComponent<ARAnchorManager>();
            var raycastManager = xrOrigin.AddComponent<ARRaycastManager>();

            var lightGo = new GameObject("Directional Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            light.color = new Color(1f, 0.98f, 0.94f);

            var boardGo = new GameObject("ChessBoard");
            boardGo.transform.SetParent(root.transform, false);
            boardGo.SetActive(false);
            var boardView = boardGo.AddComponent<ChessBoardView>();

            var placeGo = new GameObject("Placement");
            placeGo.transform.SetParent(root.transform, false);
            var placement = placeGo.AddComponent<BoardPlacementController>();
            placement.Configure(planeManager, anchorManager, raycastManager, boardGo.transform);

            var inputGo = new GameObject("Input");
            inputGo.transform.SetParent(root.transform, false);
            var input = inputGo.AddComponent<ChessInputController>();

            var hudGo = new GameObject("HUD");
            hudGo.transform.SetParent(root.transform, false);
            hudGo.transform.localPosition = new Vector3(0.35f, 1.2f, 0.6f);
            var hud = hudGo.AddComponent<GameHudPanel>();

            var audioGo = new GameObject("Audio");
            audioGo.transform.SetParent(root.transform, false);
            var audio = audioGo.AddComponent<ChessAudioHooks>();

            var sessionGo = new GameObject("GameSession");
            sessionGo.transform.SetParent(root.transform, false);
            var session = sessionGo.AddComponent<GameSessionController>();
            session.Configure(boardView, input, placement, hud, audio);

            var updateGo = new GameObject("AppUpdater");
            updateGo.transform.SetParent(root.transform, false);
            var updater = updateGo.AddComponent<AppUpdateChecker>();
            updater.Configure(hud, () => session != null && session.IsSafeToPromptUpdate);

            root.AddComponent<XrChessApp>();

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
