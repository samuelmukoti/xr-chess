using System;
using System.IO;
using UnityEngine;

namespace XRChess.Updates
{
    /// <summary>
    /// Installs a downloaded APK via Android PackageInstaller / FileProvider.
    /// Requires REQUEST_INSTALL_PACKAGES and the Plugins/Android FileProvider entries.
    /// </summary>
    public static class AndroidApkInstaller
    {
        const string FileProviderAuthoritySuffix = ".fileprovider";

        public static bool TryInstall(string apkPath, out string error)
        {
            error = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (string.IsNullOrEmpty(apkPath) || !File.Exists(apkPath))
                {
                    error = "APK file missing";
                    return false;
                }

                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var context = activity.Call<AndroidJavaObject>("getApplicationContext"))
                {
                    if (!EnsureInstallPermission(activity, context))
                    {
                        error = "Install unknown apps permission required";
                        return false;
                    }

                    string authority = activity.Call<string>("getPackageName") + FileProviderAuthoritySuffix;
                    using (var file = new AndroidJavaObject("java.io.File", apkPath))
                    using (var fileProvider = new AndroidJavaClass("androidx.core.content.FileProvider"))
                    {
                        AndroidJavaObject uri;
                        try
                        {
                            uri = fileProvider.CallStatic<AndroidJavaObject>(
                                "getUriForFile", context, authority, file);
                        }
                        catch (Exception)
                        {
                            // Fallback for older support library package name
                            using (var supportProvider = new AndroidJavaClass("android.support.v4.content.FileProvider"))
                            {
                                uri = supportProvider.CallStatic<AndroidJavaObject>(
                                    "getUriForFile", context, authority, file);
                            }
                        }

                        using (uri)
                        using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.VIEW"))
                        {
                            intent.Call<AndroidJavaObject>("setDataAndType", uri, "application/vnd.android.package-archive");
                            intent.Call<AndroidJavaObject>("addFlags", 0x10000000); // FLAG_ACTIVITY_NEW_TASK
                            intent.Call<AndroidJavaObject>("addFlags", 0x00000001); // FLAG_GRANT_READ_URI_PERMISSION
                            activity.Call("startActivity", intent);
                        }
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Debug.LogWarning($"[XRChess] APK install failed: {ex}");
                return false;
            }
#else
            error = "APK install only supported on Android device builds";
            Debug.Log($"[XRChess] Would install APK: {apkPath}");
            return false;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static bool EnsureInstallPermission(AndroidJavaObject activity, AndroidJavaObject context)
        {
            using (var buildVersion = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                int sdk = buildVersion.GetStatic<int>("SDK_INT");
                if (sdk < 26) return true;

                using (var pm = context.Call<AndroidJavaObject>("getPackageManager"))
                {
                    bool can = pm.Call<bool>("canRequestPackageInstalls");
                    if (can) return true;

                    string packageName = activity.Call<string>("getPackageName");
                    using (var uri = new AndroidJavaClass("android.net.Uri")
                               .CallStatic<AndroidJavaObject>("parse", "package:" + packageName))
                    using (var intent = new AndroidJavaObject(
                               "android.content.Intent",
                               "android.settings.MANAGE_UNKNOWN_APP_SOURCES",
                               uri))
                    {
                        intent.Call<AndroidJavaObject>("addFlags", 0x10000000);
                        activity.Call("startActivity", intent);
                    }
                    return false;
                }
            }
        }
#endif
    }
}
