using System.Globalization;
using System.Text.Json;
using CineGloss.Core.Playback;

namespace CineGloss.Infrastructure.Mpv;

internal static class MpvTrackListParser
{
    public static IReadOnlyList<MediaTrack> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
            return [];

        var tracks = new List<MediaTrack>();
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var kind = ReadString(item, "type") switch
            {
                "video" => MediaTrackKind.Video,
                "audio" => MediaTrackKind.Audio,
                "sub" => MediaTrackKind.Subtitle,
                _ => (MediaTrackKind?)null,
            };
            if (kind is null || !item.TryGetProperty("id", out var id) ||
                id.ValueKind != JsonValueKind.Number || !id.TryGetInt64(out var trackId))
                continue;

            tracks.Add(new(trackId.ToString(CultureInfo.InvariantCulture), kind.Value,
                ReadString(item, "title"), ReadString(item, "lang"), ReadString(item, "codec"),
                ReadString(item, "codec-profile"), ReadInt(item, "demux-channel-count"),
                ReadFlag(item, "default"), ReadFlag(item, "forced"), ReadFlag(item, "external"), ReadFlag(item, "selected"))
            {
                SourceId = ReadInt(item, "src-id"),
                ExternalFileName = ReadString(item, "external-filename"),
            });
        }

        return tracks.AsReadOnly();
    }

    internal static string? ReadString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    internal static int? ReadInt(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;

    private static bool ReadFlag(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
