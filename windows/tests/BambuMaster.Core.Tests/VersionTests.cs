namespace BambuMaster.Core.Tests;

public class VersionTests
{
    [Fact]
    public void VersionIsAWholeNumber() => Assert.Matches("^[0-9]+$", AppVersion.Number);
}
