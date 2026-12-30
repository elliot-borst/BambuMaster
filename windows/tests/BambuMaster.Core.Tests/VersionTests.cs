namespace BambuMaster.Core.Tests;

public class VersionTests
{
    /// <summary>The build takes its version from VERSION, the only place it's written.</summary>
    [Fact]
    public void VersionIsTheRepositorys() =>
        Assert.Equal(File.ReadAllText(Path.Combine(Repo.Root, "VERSION")).Trim(), AppVersion.Marketing);
}
