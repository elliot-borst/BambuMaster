using System.Reflection;

namespace BambuMaster.Core;

/// <summary>The app's version: one whole number, one higher with every build-local.ps1 build (0 for any other).</summary>
public static class AppVersion
{
    public static string Number { get; } = Read();

    /// <summary>The day the build was made ("2026-12-31", from the ReleaseDate assembly metadata), or null.</summary>
    public static string? Date { get; } = typeof(AppVersion).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "ReleaseDate")?.Value;

    private static string Read()
    {
        var informational = typeof(AppVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0";
        // The SDK appends "+<commit>" when it builds from a Git checkout.
        var plus = informational.IndexOf('+');
        return plus < 0 ? informational : informational[..plus];
    }
}
