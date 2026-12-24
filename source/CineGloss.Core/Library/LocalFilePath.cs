using System.Globalization;

namespace CineGloss.Core.Library;

public static class LocalFilePath
{
    public const string Scheme = "cinegloss-local";
    private const string Prefix = Scheme + "://";

    public static string ForFolder(long grantId, string folderName)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(grantId);
        var trimmed = (folderName ?? string.Empty).Trim('/', '\\');
        if (trimmed.Length == 0)
            throw new ArgumentException("Folder name is required.", nameof(folderName));
        return FormattableString.Invariant($"{Prefix}{grantId}/{trimmed}");
    }

    public static string ForFile(long grantId, string fileName)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(grantId);
        var trimmed = (fileName ?? string.Empty).Trim('/', '\\');
        if (trimmed.Length == 0)
            throw new ArgumentException("File name is required.", nameof(fileName));
        return FormattableString.Invariant($"{Prefix}{grantId}/{trimmed}");
    }

    public static string Combine(string folderAddress, string relativePath)
    {
        if (!TryParse(folderAddress, out _, out _))
            throw new ArgumentException("A local folder address is required.", nameof(folderAddress));
        var normalized = (relativePath ?? string.Empty).Replace('\\', '/').Trim('/');
        var baseAddress = folderAddress.TrimEnd('/');
        return normalized.Length == 0 ? baseAddress : $"{baseAddress}/{normalized}";
    }

    public static bool TryParse(string path, out long grantId, out string name)
    {
        grantId = 0;
        name = string.Empty;
        if (string.IsNullOrEmpty(path) || !path.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        var rest = path[Prefix.Length..];
        var separator = rest.IndexOf('/');
        if (separator <= 0 || separator == rest.Length - 1)
            return false;

        if (!long.TryParse(rest[..separator], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
            return false;

        var tail = rest[(separator + 1)..];
        if (string.IsNullOrWhiteSpace(tail))
            return false;

        grantId = parsed;
        name = tail;
        return true;
    }

    public static string Normalize(string path) =>
        TryParse(path, out _, out _) ? path : Path.GetFullPath(path);

    public static string DisplayPath(string path) =>
        TryParse(path, out _, out var name) ? name : path;
}
