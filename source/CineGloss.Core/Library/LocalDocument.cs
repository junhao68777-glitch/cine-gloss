namespace CineGloss.Core.Library;

public static class LocalDocument
{
    public static string Key(string authority, string documentId)
    {
        if (string.IsNullOrWhiteSpace(authority))
            throw new ArgumentException("Authority is required.", nameof(authority));
        if (string.IsNullOrWhiteSpace(documentId))
            throw new ArgumentException("Document ID is required.", nameof(documentId));
        return $"{authority}|{documentId}";
    }

    public static bool IsInside(string folderKey, string key) =>
        RelativePath(folderKey, key) is not null;

    public static string? RelativePath(string folderKey, string key)
    {
        if (string.IsNullOrEmpty(folderKey) || string.IsNullOrEmpty(key))
            return null;

        var folderSep = folderKey.IndexOf('|');
        var keySep = key.IndexOf('|');
        if (folderSep <= 0 || keySep <= 0)
            return null;

        if (!folderKey.AsSpan(0, folderSep).Equals(key.AsSpan(0, keySep), StringComparison.Ordinal))
            return null;

        var folderDoc = folderKey[(folderSep + 1)..];
        var keyDoc = key[(keySep + 1)..];
        if (folderDoc.Length == 0 || keyDoc.Length == 0 || string.Equals(folderDoc, keyDoc, StringComparison.Ordinal))
            return null;

        if (folderDoc.EndsWith(':') || folderDoc.EndsWith('/'))
        {
            if (!keyDoc.StartsWith(folderDoc, StringComparison.Ordinal) || keyDoc.Length <= folderDoc.Length)
                return null;
            var relative = keyDoc[folderDoc.Length..].TrimStart('/');
            return relative.Length == 0 ? null : relative;
        }

        var prefix = folderDoc + "/";
        if (!keyDoc.StartsWith(prefix, StringComparison.Ordinal) || keyDoc.Length <= prefix.Length)
            return null;
        var tail = keyDoc[prefix.Length..].TrimStart('/');
        return tail.Length == 0 ? null : tail;
    }
}
