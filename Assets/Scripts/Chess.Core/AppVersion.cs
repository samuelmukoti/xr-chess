using System;
using System.Globalization;

namespace XRChess.Core
{
    /// <summary>
    /// Semantic app version plus Android versionCode. Shared by build scripts and the updater.
    /// </summary>
    public readonly struct AppVersion : IEquatable<AppVersion>, IComparable<AppVersion>
    {
        public readonly int Major;
        public readonly int Minor;
        public readonly int Patch;
        public readonly int VersionCode;

        public AppVersion(int major, int minor, int patch, int versionCode = 0)
        {
            Major = major;
            Minor = minor;
            Patch = patch;
            VersionCode = versionCode;
        }

        public string SemVer => $"{Major}.{Minor}.{Patch}";
        public string Tag => $"v{SemVer}";

        public static bool TryParse(string text, out AppVersion version)
        {
            version = default;
            if (string.IsNullOrWhiteSpace(text)) return false;

            string s = text.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(1);

            // Allow "1.2.3" or "1.2.3+45" / "1.2.3-45" trailing versionCode
            int code = 0;
            int plus = s.IndexOf('+');
            int dashCode = -1;
            if (plus < 0)
            {
                // Only treat trailing -N as versionCode when N is all digits (not pre-release labels).
                int lastDash = s.LastIndexOf('-');
                if (lastDash > 0)
                {
                    string maybe = s.Substring(lastDash + 1);
                    if (int.TryParse(maybe, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) &&
                        parsed >= 0 && maybe.Length > 0 && char.IsDigit(maybe[0]))
                    {
                        dashCode = lastDash;
                        code = parsed;
                    }
                }
            }
            else
            {
                string maybe = s.Substring(plus + 1);
                if (!int.TryParse(maybe, NumberStyles.Integer, CultureInfo.InvariantCulture, out code))
                    code = 0;
            }

            if (plus >= 0) s = s.Substring(0, plus);
            else if (dashCode >= 0) s = s.Substring(0, dashCode);

            string[] parts = s.Split('.');
            if (parts.Length < 2 || parts.Length > 3) return false;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int major)) return false;
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int minor)) return false;
            int patch = 0;
            if (parts.Length == 3 &&
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out patch))
                return false;

            version = new AppVersion(major, minor, patch, code);
            return true;
        }

        /// <summary>
        /// Parse a VERSION file body: line1 = semver, optional line2 = versionCode.
        /// </summary>
        public static bool TryParseVersionFile(string contents, out AppVersion version)
        {
            version = default;
            if (string.IsNullOrWhiteSpace(contents)) return false;
            string[] lines = contents.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) return false;
            if (!TryParse(lines[0].Trim(), out version)) return false;
            if (lines.Length >= 2 &&
                int.TryParse(lines[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int code))
            {
                version = new AppVersion(version.Major, version.Minor, version.Patch, code);
            }
            return true;
        }

        /// <summary>
        /// True when remote is newer. Prefer versionCode when both sides have a positive code;
        /// otherwise compare semver (major.minor.patch).
        /// </summary>
        public static bool IsRemoteNewer(AppVersion remote, AppVersion local)
        {
            if (remote.VersionCode > 0 && local.VersionCode > 0)
                return remote.VersionCode > local.VersionCode;

            int cmp = remote.CompareSemVer(local);
            if (cmp != 0) return cmp > 0;
            // Semver equal: a positive remote code still wins over missing/zero local code.
            if (remote.VersionCode > local.VersionCode) return true;
            return false;
        }

        public int CompareSemVer(AppVersion other)
        {
            int c = Major.CompareTo(other.Major);
            if (c != 0) return c;
            c = Minor.CompareTo(other.Minor);
            if (c != 0) return c;
            return Patch.CompareTo(other.Patch);
        }

        public int CompareTo(AppVersion other)
        {
            if (VersionCode > 0 && other.VersionCode > 0)
                return VersionCode.CompareTo(other.VersionCode);
            return CompareSemVer(other);
        }

        public bool Equals(AppVersion other) =>
            Major == other.Major && Minor == other.Minor && Patch == other.Patch &&
            VersionCode == other.VersionCode;

        public override bool Equals(object obj) => obj is AppVersion v && Equals(v);
        public override int GetHashCode() =>
            (Major * 397) ^ (Minor * 397) ^ (Patch * 397) ^ VersionCode;
        public override string ToString() =>
            VersionCode > 0 ? $"{SemVer}+{VersionCode}" : SemVer;
    }
}
