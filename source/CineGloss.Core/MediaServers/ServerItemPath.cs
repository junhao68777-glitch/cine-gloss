namespace CineGloss.Core.MediaServers;

public static class ServerItemPath
{
    public const string Scheme = "cinegloss-server";

    public static string Format(string serverId, string itemId)
    {
        if (string.IsNullOrWhiteSpace(serverId) || string.IsNullOrWhiteSpace(itemId))
            throw new ArgumentException("Server and item identifiers are required.");
        return $"{Scheme}://{Uri.EscapeDataString(serverId)}/{Uri.EscapeDataString(itemId)}";
    }

    public static bool TryParse(string path, out string serverId, out string itemId)
    {
        serverId = string.Empty;
        itemId = string.Empty;
        const string prefix = Scheme + "://";
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        var identifiers = path[prefix.Length..];
        var separator = identifiers.IndexOf('/');
        if (separator <= 0 || separator == identifiers.Length - 1
            || identifiers.IndexOf('/', separator + 1) >= 0 || identifiers.IndexOfAny(['?', '#', '\\']) >= 0)
            return false;

        serverId = Uri.UnescapeDataString(identifiers[..separator]);
        itemId = Uri.UnescapeDataString(identifiers[(separator + 1)..]);
        return true;
    }
}
