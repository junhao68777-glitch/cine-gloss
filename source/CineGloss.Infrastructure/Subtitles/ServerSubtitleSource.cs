using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.MediaServers;

namespace CineGloss.Infrastructure.Subtitles;

public sealed class ServerSubtitleSource(ServerVideoSource video, string cacheDirectory) : ISubtitleSource
{
    private EmbeddedContainer Container => EmbeddedSubtitleReader.FromServerContainer(video.Media.Container);
    private IReadOnlyDictionary<string, SubtitleTrack>? externalTracks;
    private readonly Dictionary<string, string> failures = new(StringComparer.Ordinal);

    public async ValueTask<IReadOnlyList<SubtitleTrack>> ListTracksAsync(CancellationToken ct)
    {
        if (failures.Count > 0)
        {
            externalTracks = null;
            failures.Clear();
        }
        var external = await GetExternalTracksAsync(ct).ConfigureAwait(false);
        var embedded = video.Media.Size > 0
            ? await Task.Run(async () => await EmbeddedSubtitleReader.ListAsync(token => video.OpenReadAsync(64 * 1024, token), Container, ct).ConfigureAwait(false), ct).ConfigureAwait(false)
            : [];
        return [.. embedded, .. external.Values];
    }

    public async ValueTask<SubtitleReadResult> ReadCuesAsync(IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct)
    {
        var external = await GetExternalTracksAsync(ct).ConfigureAwait(false);
        var embeddedIds = trackIds.Where(id => !external.ContainsKey(id)).ToArray();
        var result = await Task.Run(async () => await EmbeddedSubtitleReader.ReadAsync(video.OpenReadAsync, Container,
            embeddedIds, progress, ct).ConfigureAwait(false), ct).ConfigureAwait(false);
        var cues = new Dictionary<string, IReadOnlyList<Cue>>(result.Cues, StringComparer.Ordinal);
        var errors = new Dictionary<string, string>(result.Failures, StringComparer.Ordinal);
        foreach (var id in trackIds.Where(external.ContainsKey))
        {
            if (failures.TryGetValue(id, out var failure))
            {
                errors[id] = failure;
                continue;
            }
            try { cues[id] = await ExternalSubtitleFile.ReadAsync(external[id], ct).ConfigureAwait(false); }
            catch (Exception exception) when (exception is not OperationCanceledException || !ct.IsCancellationRequested) { errors[id] = exception.GetType().Name; }
        }
        progress?.Report(1);
        return new(cues, errors, result.Method);
    }

    private async Task<IReadOnlyDictionary<string, SubtitleTrack>> GetExternalTracksAsync(CancellationToken ct)
    {
        if (externalTracks is not null)
            return externalTracks;
        var source = (await video.Client.GetItemAsync(video.Connection, video.Media.ItemId, ct).ConfigureAwait(false))?.MediaSource;
        var tracks = new Dictionary<string, SubtitleTrack>(StringComparer.Ordinal);
        foreach (var stream in source?.Streams ?? [])
        {
            if (!stream.IsExternal || !stream.Type.Equals("Subtitle", StringComparison.OrdinalIgnoreCase))
                continue;
            var format = stream.Codec?.ToLowerInvariant() switch
            {
                "srt" or "subrip" => "srt",
                "ass" or "ssa" => "ass",
                _ => null
            };
            if (format is null)
                continue;
            var name = stream.Path?.Split('/', '\\').LastOrDefault();
            var index = stream.Index.ToString(CultureInfo.InvariantCulture);
            var id = string.IsNullOrEmpty(name) ? "ext:" + index : "file:" + name;
            if (tracks.ContainsKey(id))
                id = "ext:" + index;
            var path = Path.Combine(cacheDirectory, $"{video.Media.ServerRowId}-{CacheSegment(video.Media.ItemId)}-{index}.{format}");
            tracks[id] = new(id, stream.Language, stream.Title ?? name, stream.IsForced, format == "ass" ? SubtitleFormat.Ass : SubtitleFormat.Srt)
            {
                IsExternal = true, IsServerFile = true, ExternalPath = path, ExtractorVersion = format + "-2"
            };
            try { await DownloadAsync(path, stream.Index, format, ct).ConfigureAwait(false); }
            catch (Exception exception) when (exception is not OperationCanceledException || !ct.IsCancellationRequested) { failures[id] = exception.GetType().Name; }
        }
        return externalTracks = tracks;
    }

    private async Task DownloadAsync(string path, int index, string format, CancellationToken ct)
    {
        if (new FileInfo(path) is { Exists: true, Length: > 0 })
            return;
        Directory.CreateDirectory(cacheDirectory);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var uri = video.Client.SubtitleUri(video.Connection, video.Media.ItemId, video.Media.MediaSourceId, index, format);
            await using var source = await video.Client.DownloadAsync(video.Connection, uri, ct).ConfigureAwait(false);
            await using (var destination = File.Create(temporary))
                await source.CopyToAsync(destination, ct).ConfigureAwait(false);
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    private static string CacheSegment(string value) => value.Length is > 0 and <= 64 &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_')
        ? value : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
