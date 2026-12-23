using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using XRChess.Core;
using XRChess.UI;

namespace XRChess.Updates
{
    /// <summary>
    /// Checks GitHub Releases at most once per day when it is safe (not mid-game).
    /// Offline failures are silent.
    /// </summary>
    public class AppUpdateChecker : MonoBehaviour
    {
        const string ReleasesUrl = "https://api.github.com/repos/samuelmukoti/xr-chess/releases/latest";
        const string PrefLastCheck = "xrchess.update.lastCheckUtc";
        const string PrefSnoozeTag = "xrchess.update.snoozeTag";

        [SerializeField] GameHudPanel hud;
        [SerializeField] float startDelaySeconds = 4f;

        Func<bool> _isSafeToPrompt;
        bool _checking;
        string _pendingApkUrl;
        string _pendingTag;

        public void Configure(GameHudPanel panel, Func<bool> isSafeToPrompt)
        {
            hud = panel;
            _isSafeToPrompt = isSafeToPrompt;
        }

        void Start()
        {
            if (hud == null) hud = FindFirstObjectByType<GameHudPanel>();
            StartCoroutine(DelayedCheck());
        }

        IEnumerator DelayedCheck()
        {
            yield return new WaitForSeconds(startDelaySeconds);
            yield return CheckForUpdateCoroutine();
        }

        public void CheckNow()
        {
            if (!_checking) StartCoroutine(CheckForUpdateCoroutine());
        }

        IEnumerator CheckForUpdateCoroutine()
        {
            if (_checking) yield break;
            _checking = true;

            try
            {
                if (!ShouldCheckToday()) yield break;
                if (_isSafeToPrompt != null && !_isSafeToPrompt()) yield break;

                using (var req = UnityWebRequest.Get(ReleasesUrl))
                {
                    req.SetRequestHeader("User-Agent", "xr-chess-updater");
                    req.SetRequestHeader("Accept", "application/vnd.github+json");
                    yield return req.SendWebRequest();

                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        // Fail quietly when offline / rate-limited.
                        yield break;
                    }

                    MarkCheckedToday();
                    if (!GitHubReleaseParser.TryParseLatestRelease(req.downloadHandler.text, out var remote,
                            out string tag, out string apkUrl))
                        yield break;

                    AppVersion local = GetInstalledVersion();
                    if (!AppVersion.IsRemoteNewer(remote, local)) yield break;

                    string snoozed = PlayerPrefs.GetString(PrefSnoozeTag, "");
                    if (snoozed == tag) yield break;

                    if (_isSafeToPrompt != null && !_isSafeToPrompt()) yield break;

                    _pendingApkUrl = apkUrl;
                    _pendingTag = tag;
                    hud?.ShowUpdatePrompt(tag, OnInstallUpdate, OnSnoozeUpdate);
                }
            }
            finally
            {
                _checking = false;
            }
        }

        void OnInstallUpdate()
        {
            if (string.IsNullOrEmpty(_pendingApkUrl)) return;
            StartCoroutine(DownloadAndInstall(_pendingApkUrl, _pendingTag));
        }

        void OnSnoozeUpdate()
        {
            if (!string.IsNullOrEmpty(_pendingTag))
                PlayerPrefs.SetString(PrefSnoozeTag, _pendingTag);
            PlayerPrefs.Save();
            hud?.HideUpdatePrompt();
        }

        IEnumerator DownloadAndInstall(string url, string tag)
        {
            hud?.SetUpdateProgress("Downloading update…");
            string path = Path.Combine(Application.temporaryCachePath, $"xr-chess-{tag}.apk");
            using (var req = UnityWebRequest.Get(url))
            {
                req.SetRequestHeader("User-Agent", "xr-chess-updater");
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    hud?.SetUpdateProgress("Download failed");
                    yield break;
                }

                try
                {
                    File.WriteAllBytes(path, req.downloadHandler.data);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[XRChess] Could not write APK: {ex.Message}");
                    hud?.SetUpdateProgress("Save failed");
                    yield break;
                }
            }

            hud?.SetUpdateProgress("Installing…");
            if (!AndroidApkInstaller.TryInstall(path, out string error))
            {
                if (!string.IsNullOrEmpty(error))
                    hud?.SetUpdateProgress(error);
            }
        }

        static bool ShouldCheckToday()
        {
            string raw = PlayerPrefs.GetString(PrefLastCheck, "");
            if (DateTime.TryParse(raw, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime last))
            {
                if ((DateTime.UtcNow - last).TotalHours < 20) return false;
            }
            return true;
        }

        static void MarkCheckedToday()
        {
            PlayerPrefs.SetString(PrefLastCheck, DateTime.UtcNow.ToString("o"));
            PlayerPrefs.Save();
        }

        public static AppVersion GetInstalledVersion()
        {
            string semver = Application.version;
            int code = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var pm = activity.Call<AndroidJavaObject>("getPackageManager"))
                {
                    string packageName = activity.Call<string>("getPackageName");
                    using (var info = pm.Call<AndroidJavaObject>("getPackageInfo", packageName, 0))
                    {
                        code = info.Get<int>("versionCode");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[XRChess] versionCode read failed: {ex.Message}");
            }
#endif
            if (!AppVersion.TryParse(semver, out var v))
                v = new AppVersion(0, 0, 0, code);
            else if (code > 0)
                v = new AppVersion(v.Major, v.Minor, v.Patch, code);
            return v;
        }

    }
}
