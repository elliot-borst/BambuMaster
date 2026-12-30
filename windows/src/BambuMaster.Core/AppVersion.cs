using System.Reflection;

namespace BambuMaster.Core;

/// <summary>The app's version (VERSION, read at build time).</summary>
public static class AppVersion
{
    /// <summary>X.Y.Z.</summary>
    public static string Marketing { get; } = Read();

    private static string Read()
    {
        var informational = typeof(AppVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        // The SDK appends "+<commit>" when it builds from a Git checkout.
        var plus = informational.IndexOf('+');
        return plus < 0 ? informational : informational[..plus];
    }
}
