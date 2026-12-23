using System;
using System.Text;

namespace XRChess.Core
{
    /// <summary>
    /// Minimal GitHub Releases JSON helpers (no third-party JSON dependency).
    /// </summary>
    public static class GitHubReleaseParser
    {
        public static bool TryParseLatestRelease(string json, out AppVersion version, out string tag,
            out string apkDownloadUrl)
        {
            version = default;
            tag = null;
            apkDownloadUrl = null;
            if (string.IsNullOrEmpty(json)) return false;

            tag = ExtractJsonString(json, "tag_name");
            if (string.IsNullOrEmpty(tag)) return false;
            if (!AppVersion.TryParse(tag, out version)) return false;

            string body = ExtractJsonString(json, "body");
            if (!string.IsNullOrEmpty(body))
            {
                int idx = body.IndexOf("versionCode:", StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    string rest = body.Substring(idx + "versionCode:".Length).TrimStart();
                    var sb = new StringBuilder();
                    foreach (char c in rest)
                    {
                        if (!char.IsDigit(c)) break;
                        sb.Append(c);
                    }
                    if (int.TryParse(sb.ToString(), out int code) && code > 0)
                        version = new AppVersion(version.Major, version.Minor, version.Patch, code);
                }
            }

            apkDownloadUrl = FindApkAssetUrl(json);
            return !string.IsNullOrEmpty(apkDownloadUrl);
        }

        public static string FindApkAssetUrl(string json)
        {
            int assets = json.IndexOf("\"assets\"", StringComparison.Ordinal);
            if (assets < 0) return null;
            string slice = json.Substring(assets);
            int pos = 0;
            while (true)
            {
                int urlKey = slice.IndexOf("\"browser_download_url\"", pos, StringComparison.Ordinal);
                if (urlKey < 0) break;
                string url = ExtractJsonString(slice.Substring(urlKey), "browser_download_url");
                if (!string.IsNullOrEmpty(url) &&
                    url.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                    return url;
                pos = urlKey + 1;
            }
            return null;
        }

        public static string ExtractJsonString(string json, string key)
        {
            string pattern = $"\"{key}\"";
            int keyIdx = json.IndexOf(pattern, StringComparison.Ordinal);
            if (keyIdx < 0) return null;
            int colon = json.IndexOf(':', keyIdx + pattern.Length);
            if (colon < 0) return null;
            int firstQuote = json.IndexOf('"', colon + 1);
            if (firstQuote < 0) return null;
            var sb = new StringBuilder();
            for (int i = firstQuote + 1; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '\\' && i + 1 < json.Length)
                {
                    char next = json[i + 1];
                    if (next == 'n') sb.Append('\n');
                    else if (next == 'r') sb.Append('\r');
                    else if (next == 't') sb.Append('\t');
                    else sb.Append(next);
                    i++;
                    continue;
                }
                if (c == '"') break;
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
