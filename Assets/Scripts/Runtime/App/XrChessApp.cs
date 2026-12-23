using UnityEngine;
using UnityEngine.XR.ARFoundation;
using XRChess.Audio;
using XRChess.BoardView;
using XRChess.Input;
using XRChess.Placement;
using XRChess.UI;

namespace XRChess.App
{
    /// <summary>
    /// Runtime entry wired by ProjectBootstrap. Keeps scene wiring code-first.
    /// </summary>
    public class XrChessApp : MonoBehaviour
    {
        void Awake()
        {
            Application.targetFrameRate = 90;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 4;
        }

        public static XrChessApp EnsureInScene()
        {
            var existing = FindFirstObjectByType<XrChessApp>();
            if (existing != null) return existing;
            var go = new GameObject("XRChessApp");
            return go.AddComponent<XrChessApp>();
        }
    }
}
