using NUnit.Framework;
using XRChess.Core;

namespace XRChess.Core.Tests
{
    [TestFixture]
    public class AppVersionTests
    {
        [Test]
        public void Parse_SemVer_And_Tag()
        {
            Assert.IsTrue(AppVersion.TryParse("1.2.3", out var v));
            Assert.AreEqual(1, v.Major);
            Assert.AreEqual(2, v.Minor);
            Assert.AreEqual(3, v.Patch);
            Assert.AreEqual("v1.2.3", v.Tag);

            Assert.IsTrue(AppVersion.TryParse("v0.1.0", out var t));
            Assert.AreEqual("0.1.0", t.SemVer);
        }

        [Test]
        public void Parse_VersionFile_WithCode()
        {
            Assert.IsTrue(AppVersion.TryParseVersionFile("0.1.0\n7\n", out var v));
            Assert.AreEqual("0.1.0", v.SemVer);
            Assert.AreEqual(7, v.VersionCode);
        }

        [Test]
        public void IsRemoteNewer_BySemVer()
        {
            var local = new AppVersion(0, 1, 0, 1);
            var remote = new AppVersion(0, 1, 1, 0);
            Assert.IsTrue(AppVersion.IsRemoteNewer(remote, local));
            Assert.IsFalse(AppVersion.IsRemoteNewer(local, remote));
        }

        [Test]
        public void IsRemoteNewer_PrefersVersionCode_WhenBothPresent()
        {
            // Semver says remote is older, but versionCode is higher.
            var local = new AppVersion(1, 0, 0, 5);
            var remote = new AppVersion(0, 9, 0, 6);
            Assert.IsTrue(AppVersion.IsRemoteNewer(remote, local));
        }

        [Test]
        public void IsRemoteNewer_Equal_IsFalse()
        {
            var a = new AppVersion(0, 1, 0, 1);
            var b = new AppVersion(0, 1, 0, 1);
            Assert.IsFalse(AppVersion.IsRemoteNewer(a, b));
        }

        [Test]
        public void Parse_WithPlusVersionCode()
        {
            Assert.IsTrue(AppVersion.TryParse("0.2.0+12", out var v));
            Assert.AreEqual(0, v.Major);
            Assert.AreEqual(2, v.Minor);
            Assert.AreEqual(12, v.VersionCode);
        }
    }
}
