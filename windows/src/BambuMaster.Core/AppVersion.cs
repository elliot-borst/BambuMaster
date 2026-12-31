using System.Reflection;

namespace BambuMaster.Core;

/// <summary>The app's version: one whole number, one higher with every build-local.ps1 build (0 for any other).</summary>
public static class AppVersion
{
    public static string Number { get; } = Read();

    private static string Read()
    {
        var informational = typeof(AppVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0";
        // The SDK appends "+<commit>" when it builds from a Git checkout.
        var plus = informational.IndexOf('+');
        return plus < 0 ? informational : informational[..plus];
    }
}
