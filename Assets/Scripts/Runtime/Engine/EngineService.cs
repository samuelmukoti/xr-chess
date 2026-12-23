using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using XRChess.Core;

namespace XRChess.Engine
{
    /// <summary>
    /// Resolves Stockfish if present, otherwise uses the built-in fallback engine.
    /// </summary>
    public sealed class EngineService : IDisposable
    {
        IChessEngine _primary;
        readonly FallbackEngine _fallback = new FallbackEngine();

        public string ActiveEngineName => (_primary != null && _primary.IsAvailable) ? _primary.Name : _fallback.Name;
        public bool UsingStockfish => _primary != null && _primary.IsAvailable;

        public void Initialize()
        {
            string path = ResolveStockfishPath();
            if (!string.IsNullOrEmpty(path))
            {
                _primary = new StockfishUciEngine(path);
                if (_primary.IsAvailable)
                {
                    Debug.Log($"[XRChess] Using Stockfish at {path}");
                    return;
                }
            }
            Debug.Log("[XRChess] Stockfish unavailable; using FallbackAlphaBeta.");
        }

        public Task<EngineMoveResult> GetBestMoveAsync(string fen, EngineDifficulty difficulty, int moveTimeMs,
            CancellationToken ct = default)
        {
            var request = new EngineMoveRequest
            {
                Fen = fen,
                Difficulty = difficulty,
                MoveTimeMs = moveTimeMs
            };

            IChessEngine engine = (_primary != null && _primary.IsAvailable) ? _primary : _fallback;
            return engine.GetBestMoveAsync(request, ct);
        }

        public static string ResolveStockfishPath()
        {
            // Prefer files-dir copy (chmod'd executable on device).
            string persistent = Path.Combine(Application.persistentDataPath, "Stockfish", GetBinaryName());
            if (File.Exists(persistent)) return persistent;

            string streaming = Path.Combine(Application.streamingAssetsPath, "Stockfish", GetBinaryName());
            if (File.Exists(streaming)) return streaming;

            // Dev host fallbacks
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ThirdParty", "Stockfish", GetBinaryName()));
            if (File.Exists(repo)) return repo;

            return null;
        }

        public static string GetBinaryName()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return "stockfish-android-arm64";
#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            return "stockfish";
#elif UNITY_EDITOR_LINUX || UNITY_STANDALONE_LINUX
            return "stockfish";
#else
            return "stockfish.exe";
#endif
        }

        /// <summary>
        /// On Android, copy StreamingAssets binary into persistentDataPath and chmod +x.
        /// </summary>
        public static void EnsureAndroidBinaryExecutable()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                string name = GetBinaryName();
                string destDir = Path.Combine(Application.persistentDataPath, "Stockfish");
                Directory.CreateDirectory(destDir);
                string dest = Path.Combine(destDir, name);
                if (!File.Exists(dest))
                {
                    string src = Path.Combine(Application.streamingAssetsPath, "Stockfish", name);
                    // On Android StreamingAssets may be inside the APK; UnityWebRequest is safer,
                    // but for a file packaged via Gradle jniLibs/StreamingAssets extract we try File.Copy first.
                    if (File.Exists(src))
                    {
                        File.Copy(src, dest, true);
                    }
                }
                if (File.Exists(dest))
                {
                    try
                    {
                        var chmod = new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = "/system/bin/chmod",
                            Arguments = $"755 \"{dest}\"",
                            UseShellExecute = false
                        };
                        System.Diagnostics.Process.Start(chmod)?.WaitForExit(2000);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[XRChess] chmod failed: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[XRChess] Stockfish prepare failed: {ex.Message}");
            }
#endif
        }

        public void Dispose()
        {
            _primary?.Dispose();
            _fallback.Dispose();
        }
    }
}
