using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using XRChess.Core;

namespace XRChess.Editor
{
    /// <summary>
    /// Single source of truth: repo-root version.txt (semver + versionCode).
    /// Named version.txt (not VERSION) so case-insensitive APFS drives do not
    /// shadow the C++ &lt;version&gt; header during IL2CPP (-I".").
    /// </summary>
    public static class Versioning
    {
        public const string VersionFilePath = "version.txt";

        public static AppVersion Read()
        {
            string path = Path.GetFullPath(VersionFilePath);
            if (!File.Exists(path))
            {
                Debug.LogWarning("[XRChess] version.txt missing; defaulting to 0.0.0+0.");
                return new AppVersion(0, 0, 0, 0);
            }

            string text = File.ReadAllText(path);
            if (!AppVersion.TryParseVersionFile(text, out AppVersion version))
                throw new InvalidOperationException($"Could not parse version.txt at {path}");
            return version;
        }

        public static void ApplyToPlayerSettings()
        {
            AppVersion v = Read();
            PlayerSettings.bundleVersion = v.SemVer;
            PlayerSettings.Android.bundleVersionCode = Math.Max(1, v.VersionCode);
            Debug.Log($"[XRChess] Applied version {v.SemVer} (versionCode={PlayerSettings.Android.bundleVersionCode}).");
        }

        public static string ApkFileName(AppVersion v) => $"xr-chess-{v.Tag}.apk";

        public static string DefaultApkPath(AppVersion v) => Path.Combine("Builds", ApkFileName(v));
    }
}
