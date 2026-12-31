using BambuMaster.Core.Updating;

namespace BambuMaster.Core.Tests;

/// <summary>Self-update (#44): versions, the release feed, which copy updates itself, and which setup may run.</summary>
public class UpdateTests
{
    [Theory]
    [InlineData("v12", "v11", 1)]
    [InlineData("v11", "v12", -1)]
    [InlineData("v11", "11", 0)]
    [InlineData("v100", "v99", 1)]
    [InlineData("v11.1", "v11", 1)]
    [InlineData("v11", "v11.0", 0)]
    public void WholeVersionsCompareAsNumbers(string a, string b, int expected) =>
        Assert.Equal(expected, WholeVersion.Compare(WholeVersion.Parse(a), WholeVersion.Parse(b)));

    [Fact]
    public void AnEmptyTagHasNoVersion()
    {
        Assert.Empty(WholeVersion.Parse(null));
        Assert.Empty(WholeVersion.Parse("latest"));
    }

    private const string Feed = """
        {
          "tag_name": "v12",
          "html_url": "https://github.com/elliot-borst/BambuMaster/releases/tag/v12",
          "assets": [
            { "name": "notes.txt", "browser_download_url": "https://github.com/elliot-borst/BambuMaster/releases/download/v12/notes.txt" },
            { "name": "BambuMaster-12-windows-arm64.exe", "browser_download_url": "https://github.com/elliot-borst/BambuMaster/releases/download/v12/BambuMaster-12-windows-arm64.exe" },
            { "name": "BambuMaster-12-windows-x64.exe", "browser_download_url": "https://github.com/elliot-borst/BambuMaster/releases/download/v12/BambuMaster-12-windows-x64.exe" }
          ]
        }
        """;

    [Fact]
    public void TheFeedGivesTheSetupForThisPc()
    {
        var release = ReleaseFeed.Parse(Feed, "x64")!;
        Assert.Equal([12], release.Version);
        Assert.Equal("v12", release.Tag);
        Assert.Equal("https://github.com/elliot-borst/BambuMaster/releases/download/v12/BambuMaster-12-windows-x64.exe", release.InstallerUrl);
        Assert.Equal("https://github.com/elliot-borst/BambuMaster/releases/tag/v12", release.Page);
        Assert.EndsWith("arm64.exe", ReleaseFeed.Parse(Feed, "arm64")!.InstallerUrl);
    }

    [Fact]
    public void OnlyThisReleasesSetupFromThisRepoCounts()
    {
        // Another release's number, another host, and another repo's download are all ignored.
        var json = """
            {
              "tag_name": "v13",
              "assets": [
                { "name": "BambuMaster-12-windows-x64.exe", "browser_download_url": "https://github.com/elliot-borst/BambuMaster/releases/download/v13/BambuMaster-12-windows-x64.exe" },
                { "name": "BambuMaster-13-windows-x64.exe", "browser_download_url": "https://example.com/BambuMaster-13-windows-x64.exe" },
                { "name": "BambuMaster-13-windows-x64.exe", "browser_download_url": "https://github.com/someone/BambuMaster/releases/download/v13/BambuMaster-13-windows-x64.exe" }
              ]
            }
            """;
        var release = ReleaseFeed.Parse(json, "x64")!;
        Assert.Equal([13], release.Version);
        Assert.Null(release.InstallerUrl);
        Assert.Equal(ReleaseFeed.LatestPage, release.Page);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{ "message": "Not Found" }""")]
    [InlineData("""{ "tag_name": "nightly" }""")]
    public void AnythingElseIsNoRelease(string json) => Assert.Null(ReleaseFeed.Parse(json, "x64"));

    [Theory]
    [InlineData(@"C:\Users\Someone\AppData\Local\Programs\BambuMaster\", true)]
    [InlineData(@"c:\users\someone\appdata\local\programs\bambumaster", true)]
    [InlineData(@"C:\GitHub\BambuMaster\build\windows\win-x64\", false)]
    [InlineData(@"C:\Users\Someone\AppData\Local\Programs\BambuMaster\Old\", false)]
    [InlineData(@"C:\Program Files\BambuMaster\", false)]
    public void OnlyTheInstalledCopyUpdatesItself(string folder, bool installed) =>
        Assert.Equal(installed, ReleaseFeed.IsInstalledCopy(folder, @"C:\Users\Someone\AppData\Local"));

    [Fact]
    public void ANewerSignedSetupOfThatReleasePasses()
    {
        Assert.True(InstallerVersion.Check("BambuMaster", "12.0.0.0", [12], [11], out var reason), reason);
        // Inno Setup pads the product name.
        Assert.True(InstallerVersion.Check("BambuMaster  \0", "12.0.0.0", [12], [11], out reason), reason);
    }

    [Theory]
    [InlineData("SomethingElse", "12.0.0.0", 12, 11)] // another product
    [InlineData(null, "12.0.0.0", 12, 11)]
    [InlineData("BambuMaster", "10.0.0.0", 10, 9)] // before self-update existed
    [InlineData("BambuMaster", "", 12, 11)]
    [InlineData("BambuMaster", "11.0.0.0", 12, 10)] // an older setup published under a newer tag
    [InlineData("BambuMaster", "12.0.0.0", 12, 12)] // not newer than the running copy
    [InlineData("BambuMaster", "12.0.0.0", 12, 13)] // a downgrade
    public void AnyOtherSetupIsRefused(string? product, string version, int tag, int running) =>
        Assert.False(InstallerVersion.Check(product, version, [tag], [running], out _));
}
