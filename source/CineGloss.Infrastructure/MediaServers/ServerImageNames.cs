using System.Security.Cryptography;
using System.Text;

namespace CineGloss.Infrastructure.MediaServers;

public static class ServerImageNames
{
    public static string Frame(string serverId, string itemId, string tag) =>
        Title(serverId, itemId, "frame", tag);

    internal static string Title(string serverId, string itemId, string label, string tag) =>
        $"srv-{SafeSegment(serverId)}-{SafeSegment(itemId)}-{label}-{SafeSegment(tag)}.jpg";

    private static string SafeSegment(string value) => value.Length is > 0 and <= 64 &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-')
        ? value : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
