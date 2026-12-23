using NUnit.Framework;
using XRChess.Core;

namespace XRChess.Core.Tests
{
    [TestFixture]
    public class GitHubReleaseParserTests
    {
        const string SampleJson = @"{
  ""tag_name"": ""v0.2.0"",
  ""body"": ""Release notes\nversionCode: 12\n"",
  ""assets"": [
    {
      ""name"": ""xr-chess-v0.2.0.apk"",
      ""browser_download_url"": ""https://github.com/samuelmukoti/xr-chess/releases/download/v0.2.0/xr-chess-v0.2.0.apk""
    }
  ]
}";

        [Test]
        public void ParseLatest_ExtractsTagCodeAndApk()
        {
            Assert.IsTrue(GitHubReleaseParser.TryParseLatestRelease(SampleJson, out var version, out string tag,
                out string url));
            Assert.AreEqual("v0.2.0", tag);
            Assert.AreEqual(0, version.Major);
            Assert.AreEqual(2, version.Minor);
            Assert.AreEqual(12, version.VersionCode);
            Assert.IsTrue(url.EndsWith(".apk"));
        }

        [Test]
        public void Compare_RemoteFromRelease_IsNewer()
        {
            Assert.IsTrue(GitHubReleaseParser.TryParseLatestRelease(SampleJson, out var remote, out _, out _));
            var local = new AppVersion(0, 1, 0, 1);
            Assert.IsTrue(AppVersion.IsRemoteNewer(remote, local));
        }
    }
}
