namespace BambuMaster.Core.Updating;

/// <summary>
/// Binds a downloaded setup to the release it was offered as. The signature (<c>Signing</c> in the Windows app) proves
/// WHO built the file, not WHICH build it is: without this, anyone able to publish a release (a stolen GitHub token)
/// could publish an older owner-signed setup under a new tag and quietly downgrade every copy. The release number and
/// product name are in the setup's version info (BambuMaster.iss), which its Authenticode signature covers.
/// </summary>
public static class InstallerVersion
{
    public const string ProductName = "BambuMaster";

    /// <summary>The first release that updates itself: no older setup is ever accepted, whatever a release says.</summary>
    public const int MinimumRelease = 11;

    /// <summary>Pure check of a signed setup's <paramref name="product"/> and <paramref name="fileVersion"/> ("11.0.0.0")
    /// against the release <paramref name="tag"/> it came from and the <paramref name="running"/> version. A failure is
    /// always about the file itself: don't try this release again.</summary>
    public static bool Check(string? product, string? fileVersion, int[] tag, int[] running, out string reason)
    {
        reason = "";
        // Inno Setup pads the version-info strings with spaces (and the resource can carry NULs); the value sits inside
        // the signed resource, so trimming them loses nothing.
        if (product?.Trim().TrimEnd('\0').Trim() != ProductName)
        {
            reason = $"its version info names \"{product}\", not {ProductName}";
            return false;
        }

        var embedded = WholeVersion.Parse(fileVersion);
        if (embedded.Length == 0 || embedded[0] < MinimumRelease)
        {
            reason = $"it carries no release number (or one older than {MinimumRelease}): \"{fileVersion}\"";
            return false;
        }

        if (tag.Length == 0 || WholeVersion.Compare(embedded, tag) != 0)
        {
            reason = $"it is release {embedded[0]}, but was published as {string.Join('.', tag)}";
            return false;
        }

        if (WholeVersion.Compare(embedded, running) <= 0)
        {
            reason = $"it is release {embedded[0]}, not newer than the running {string.Join('.', running)}";
            return false;
        }

        return true;
    }
}
