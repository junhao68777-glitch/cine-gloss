using System.Reflection;

namespace CineGloss.App.Windows;

internal static class AppVersion
{
    public static string Informational { get; } = ReadInformational();

    private static string ReadInformational()
    {
        var raw = typeof(AppVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(raw))
            return "0.0.0-dev";
        var plus = raw.IndexOf('+');
        return plus >= 0 ? raw[..plus] : raw;
    }
}
