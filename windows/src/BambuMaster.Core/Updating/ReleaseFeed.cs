using System.Text.Json;

namespace BambuMaster.Core.Updating;

/// <summary>A published release: its number, its tag, the setup for this PC (null when it has none) and its page.</summary>
public sealed record Release(int[] Version, string Tag, string? InstallerUrl, string Page);

/// <summary>BambuMaster's public GitHub releases: where the updater looks, and how it reads the answer (#44).</summary>
public static class ReleaseFeed
{
    public const string Owner = "elliot-borst";
    public const string Repo = "BambuMaster";
    public const string LatestApi = $"https://api.github.com/repos/{Owner}/{Repo}/releases/latest";
    public const string LatestPage = $"https://github.com/{Owner}/{Repo}/releases/latest";
    private const string Downloads = $"https://github.com/{Owner}/{Repo}/releases/download/";

    /// <summary>The setup a release carries for <paramref name="arch"/> ("x64", "arm64"): the name build-local.ps1 gives it.</summary>
    public static string InstallerName(int release, string arch) => $"BambuMaster-{release}-windows-{arch}.exe";

    /// <summary>Reads GitHub's <c>releases/latest</c> answer; null when it isn't one. Only a setup named for this release
    /// and this PC, downloaded from this repo's releases, counts.</summary>
    public static Release? Parse(string json, string arch)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            var tag = root.TryGetProperty("tag_name", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? "" : "";
            var version = WholeVersion.Parse(tag);
            if (version.Length == 0) return null;
            var page = root.TryGetProperty("html_url", out var h) && h.ValueKind == JsonValueKind.String ? h.GetString() ?? LatestPage : LatestPage;
            string? installer = null;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                var wanted = InstallerName(version[0], arch);
                foreach (var asset in assets.EnumerateArray())
                {
                    if (asset.ValueKind != JsonValueKind.Object) continue;
                    var name = asset.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                    var url = asset.TryGetProperty("browser_download_url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
                    if (string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase) && url is not null
                        && url.StartsWith(Downloads, StringComparison.Ordinal))
                    {
                        installer = url;
                        break;
                    }
                }
            }
            return new Release(version, tag, installer, page);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Whether <paramref name="appFolder"/> is where the installer puts BambuMaster for this user
    /// (<c>%LOCALAPPDATA%\Programs\BambuMaster</c>). Only such a copy updates itself; any other only shows the release.</summary>
    public static bool IsInstalledCopy(string appFolder, string localAppData)
    {
        static string Clean(string path) => path.Replace('/', '\\').TrimEnd('\\');
        var installed = Clean(localAppData) + @"\Programs\BambuMaster";
        return localAppData.Length > 0 && string.Equals(Clean(appFolder), installed, StringComparison.OrdinalIgnoreCase);
    }
}
