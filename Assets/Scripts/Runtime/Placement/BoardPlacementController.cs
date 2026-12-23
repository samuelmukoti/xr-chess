using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace XRChess.Placement
{
    public enum PlacementState
    {
        RequestingPermission,
        Scanning,
        Adjusting,
        Anchored,
        FallbackFront
    }

    /// <summary>
    /// Table plane detection, pinch-draggable placement pad, AR anchor parenting, re-place/reset.
    /// </summary>
    public class BoardPlacementController : MonoBehaviour
    {
        [SerializeField] ARPlaneManager planeManager;
        [SerializeField] ARAnchorManager anchorManager;
        [SerializeField] ARRaycastManager raycastManager;
        [SerializeField] Transform boardRoot;
        [SerializeField] float fallbackDistance = 1.1f;
        [SerializeField] float defaultBoardYaw;

        GameObject _pad;
        ARAnchor _anchor;
        PlacementState _state = PlacementState.RequestingPermission;
        float _scale = 1f;
        bool _confirmed;

        public PlacementState State => _state;
        public bool IsBoardPlaced => _confirmed;
        public Transform BoardRoot => boardRoot;

        public event System.Action PlacementConfirmed;
        public event System.Action PlacementReset;

        const string SceneUnderstandingFine = "android.permission.SCENE_UNDERSTANDING_FINE";
        const string SceneUnderstandingCoarse = "android.permission.SCENE_UNDERSTANDING_COARSE";
        const string HandTracking = "android.permission.HAND_TRACKING";

        public void Configure(ARPlaneManager planes, ARAnchorManager anchors, ARRaycastManager rays, Transform board)
        {
            planeManager = planes;
            anchorManager = anchors;
            raycastManager = rays;
            boardRoot = board;
        }

        void Start()
        {
            EnsurePad();
            RequestPermissions();
        }

        void Update()
        {
            if (_state == PlacementState.Scanning)
                UpdatePadFromPlanes();
        }

        public void RequestPermissions()
        {
            _state = PlacementState.RequestingPermission;
#if UNITY_ANDROID && !UNITY_EDITOR
            var needed = new List<string>();
            if (!Permission.HasUserAuthorizedPermission(SceneUnderstandingCoarse))
                needed.Add(SceneUnderstandingCoarse);
            if (!Permission.HasUserAuthorizedPermission(SceneUnderstandingFine))
                needed.Add(SceneUnderstandingFine);
            if (!Permission.HasUserAuthorizedPermission(HandTracking))
                needed.Add(HandTracking);

            if (needed.Count > 0)
            {
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => OnPermissionsReady();
                callbacks.PermissionDenied += _ => OnPermissionsReady();
                Permission.RequestUserPermissions(needed.ToArray(), callbacks);
                return;
            }
#endif
            OnPermissionsReady();
        }

        void OnPermissionsReady()
        {
            if (planeManager != null)
            {
                planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;
                planeManager.enabled = true;
            }
            _state = PlacementState.Scanning;
            _confirmed = false;
            if (_pad != null) _pad.SetActive(true);
            if (boardRoot != null) boardRoot.gameObject.SetActive(false);

            // If no planes appear soon, fall back.
            CancelInvoke(nameof(TryFallbackPlacement));
            Invoke(nameof(TryFallbackPlacement), 8f);
        }

        void TryFallbackPlacement()
        {
            if (_confirmed || _state == PlacementState.Anchored) return;
            PlaceInFrontOfUser();
        }

        void EnsurePad()
        {
            if (_pad != null) return;
            _pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _pad.name = "PlacementPad";
            _pad.transform.localScale = new Vector3(0.7f, 0.01f, 0.7f);
            var rend = _pad.GetComponent<MeshRenderer>();
            rend.sharedMaterial = Visuals.ChessMaterials.PlacementPadMat;
            _pad.SetActive(false);
        }

        void UpdatePadFromPlanes()
        {
            if (planeManager == null || _pad == null) return;

            ARPlane best = null;
            float bestArea = 0f;
            foreach (var plane in planeManager.trackables)
            {
                if (plane.alignment != PlaneAlignment.HorizontalUp) continue;
                float area = plane.size.x * plane.size.y;
                // Prefer Table-classified planes when the runtime reports classifications.
                try
                {
                    if (plane.classifications.HasFlag(PlaneClassifications.Table))
                        area *= 4f;
                }
                catch (System.Exception)
                {
                    // Older stubs / editor mocks may not populate classifications.
                }
                if (area > bestArea)
                {
                    bestArea = area;
                    best = plane;
                }
            }

            if (best != null)
            {
                _pad.SetActive(true);
                // ARPlane.center is in plane-local XY; lift onto the plane transform.
                Vector3 local = new Vector3(best.center.x, 0f, best.center.y);
                _pad.transform.position = best.transform.TransformPoint(local);
                Vector3 facing = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
                _pad.transform.rotation = Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(facing, Vector3.up),
                    Vector3.up);
                _state = PlacementState.Adjusting;
                CancelInvoke(nameof(TryFallbackPlacement));
            }
        }

        public void NudgePad(Vector3 worldDelta)
        {
            if (_pad == null || !_pad.activeSelf) return;
            _pad.transform.position += worldDelta;
            _state = PlacementState.Adjusting;
        }

        public void RotatePad(float yawDegrees)
        {
            if (_pad == null || !_pad.activeSelf) return;
            _pad.transform.Rotate(0f, yawDegrees, 0f, Space.World);
        }

        public void ScalePad(float delta)
        {
            _scale = Mathf.Clamp(_scale + delta, 0.6f, 1.6f);
            if (_pad != null)
                _pad.transform.localScale = new Vector3(0.7f * _scale, 0.01f, 0.7f * _scale);
        }

        public void ConfirmPlacement()
        {
            if (_pad == null || !_pad.activeSelf)
            {
                PlaceInFrontOfUser();
                return;
            }

            Vector3 pos = _pad.transform.position;
            Quaternion rot = _pad.transform.rotation;
            AnchorBoard(pos, rot);
        }

        public void PlaceInFrontOfUser()
        {
            Transform cam = Camera.main != null ? Camera.main.transform : null;
            Vector3 origin = cam != null ? cam.position : Vector3.zero;
            Vector3 forward = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            Vector3 pos = origin + forward * fallbackDistance;
            pos.y = origin.y - 0.35f;
            Quaternion rot = Quaternion.LookRotation(forward, Vector3.up);
            AnchorBoard(pos, rot);
            _state = PlacementState.FallbackFront;
        }

        void AnchorBoard(Vector3 position, Quaternion rotation)
        {
            ClearAnchor();
            if (boardRoot == null) return;

            var anchorGo = new GameObject("ChessBoardAnchor");
            anchorGo.transform.SetPositionAndRotation(position, rotation);

            if (anchorManager != null)
            {
                // AR Foundation 6.x: attach via ARAnchor component; provider may upgrade it.
                _anchor = anchorGo.AddComponent<ARAnchor>();
            }

            boardRoot.SetParent(anchorGo.transform, false);
            boardRoot.localPosition = Vector3.zero;
            boardRoot.localRotation = Quaternion.identity;
            boardRoot.localScale = Vector3.one * _scale;
            boardRoot.gameObject.SetActive(true);

            if (_pad != null) _pad.SetActive(false);
            if (planeManager != null) planeManager.enabled = false;

            _confirmed = true;
            _state = PlacementState.Anchored;
            PlacementConfirmed?.Invoke();
        }

        public void RePlace()
        {
            ClearAnchor();
            _confirmed = false;
            if (boardRoot != null)
            {
                boardRoot.SetParent(null, true);
                boardRoot.gameObject.SetActive(false);
            }
            if (_pad != null) _pad.SetActive(true);
            if (planeManager != null) planeManager.enabled = true;
            _state = PlacementState.Scanning;
            Invoke(nameof(TryFallbackPlacement), 8f);
            PlacementReset?.Invoke();
        }

        public void ResetPlacement()
        {
            _scale = 1f;
            RePlace();
        }

        void ClearAnchor()
        {
            if (_anchor != null)
            {
                Destroy(_anchor.gameObject);
                _anchor = null;
            }
        }
    }
}
