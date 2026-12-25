using System.Globalization;

namespace CineGloss.Core.Updates;

/// <summary>A version such as 1.2.3 or 1.2.3-dev.1; a suffixed build comes before the release it leads to.</summary>
public readonly record struct ReleaseVersion(int Major, int Minor, int Patch, bool IsPrerelease) : IComparable<ReleaseVersion>
{
    public static bool TryParse(string text, out ReleaseVersion version)
    {
        version = default;
        var dash = text.IndexOf('-', StringComparison.Ordinal);
        if (dash == text.Length - 1)
            return false;
        var parts = (dash < 0 ? text : text[..dash]).Split('.');
        if (parts.Length != 3 ||
            !TryParsePart(parts[0], out var major) ||
            !TryParsePart(parts[1], out var minor) ||
            !TryParsePart(parts[2], out var patch))
            return false;
        version = new ReleaseVersion(major, minor, patch, dash >= 0);
        return true;
    }

    public int CompareTo(ReleaseVersion other)
    {
        var order = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));
        return order != 0 ? order : other.IsPrerelease.CompareTo(IsPrerelease);
    }

    private static bool TryParsePart(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
