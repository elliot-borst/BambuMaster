using System.IO;
using BambuMaster.Platform;

namespace BambuMaster.Core.Tests.Windows;

/// <summary>The updater only runs a setup the owner signed (#44).</summary>
public class SigningTests
{
    [Fact]
    public void OnlyTheOwnersCertificateFromCertumPasses()
    {
        Assert.True(Signing.IsOwnerCert(Signing.OwnerCN, Signing.OwnerO, Signing.OwnerL, Signing.OwnerS, Signing.OwnerC, "Certum Code Signing 2021 CA"));
        Assert.False(Signing.IsOwnerCert("Someone Else", Signing.OwnerO, Signing.OwnerL, Signing.OwnerS, Signing.OwnerC, "Certum Code Signing 2021 CA"));
        Assert.False(Signing.IsOwnerCert(Signing.OwnerCN, Signing.OwnerO, "Sydney", Signing.OwnerS, Signing.OwnerC, "Certum Code Signing 2021 CA"));
        Assert.False(Signing.IsOwnerCert(Signing.OwnerCN, Signing.OwnerO, Signing.OwnerL, Signing.OwnerS, Signing.OwnerC, "Some Other CA"));
        Assert.False(Signing.IsOwnerCert(Signing.OwnerCN, Signing.OwnerO, Signing.OwnerL, Signing.OwnerS, Signing.OwnerC, null));
    }

    [Fact]
    public void AnUnsignedFileIsRefused()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bambumaster-unsigned-{Guid.NewGuid():N}.exe");
        try
        {
            File.WriteAllBytes(path, new byte[4096]);
            Assert.False(Signing.VerifyOwnerSigned(path, out var reason, out _));
            Assert.NotEmpty(reason);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void AMissingFileIsRefused() =>
        Assert.False(Signing.VerifyOwnerSigned(Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.exe"), out _, out _));

    /// <summary>.NET's own library carries a valid signature, but Microsoft's, not the owner's.</summary>
    [Fact]
    public void SomeoneElsesSignatureIsRefusedForGood()
    {
        var signed = typeof(object).Assembly.Location;
        Assert.False(Signing.VerifyOwnerSigned(signed, out var reason, out var definite));
        Assert.True(definite, reason);
        Assert.Contains("not BambuMaster's publisher", reason);
    }

    [Fact]
    public void AChangedFileIsRefusedForGood()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bambumaster-tampered-{Guid.NewGuid():N}.dll");
        try
        {
            var bytes = File.ReadAllBytes(typeof(object).Assembly.Location);
            bytes[bytes.Length / 2] ^= 0xFF;
            File.WriteAllBytes(path, bytes);
            Assert.False(Signing.VerifyOwnerSigned(path, out var reason, out var definite));
            Assert.True(definite, reason);
        }
        finally { File.Delete(path); }
    }
}
