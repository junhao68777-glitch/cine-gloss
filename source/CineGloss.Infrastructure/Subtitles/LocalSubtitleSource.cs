using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Library;

namespace CineGloss.Infrastructure.Subtitles;

public sealed class LocalSubtitleSource(
    IVideoSource video,
    ILocalFileAccess? files = null,
    AddedSubtitles? addedSubtitles = null,
    string? mediaId = null) : ISubtitleSource
{
    private readonly ILocalFileAccess fileAccess = files ?? SystemLocalFileAccess.Instance;
    private IReadOnlyList<(SubtitleTrack Track, bool FromAdded)>? _cachedExternal;

    public async ValueTask<IReadOnlyList<SubtitleTrack>> ListTracksAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var embedded = await EmbeddedSubtitleReader.ListAsync(video.OpenReadAsync, Container, ct).ConfigureAwait(false);
        _cachedExternal = ResolveExternalTracks();
        return [.. embedded, .. _cachedExternal.Select(entry => entry.Track)];
    }

    public async ValueTask<SubtitleReadResult> ReadCuesAsync(IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var externalEntries = _cachedExternal ?? ResolveExternalTracks();
        var externalById = externalEntries.ToDictionary(entry => entry.Track.Id, StringComparer.Ordinal);

        var embeddedIds = new List<string>();
        var externalIds = new List<(SubtitleTrack Track, bool FromAdded)>();
        foreach (var id in trackIds)
        {
            if (externalById.TryGetValue(id, out var extEntry))
                externalIds.Add(extEntry);
            else
                embeddedIds.Add(id);
        }

        var cues = new Dictionary<string, IReadOnlyList<Cue>>(StringComparer.Ordinal);
        var failures = new Dictionary<string, string>(StringComparer.Ordinal);
        var method = "file";

        if (embeddedIds.Count > 0)
        {
            var result = await EmbeddedSubtitleReader.ReadAsync(video.OpenReadAsync, Container, embeddedIds, progress, ct).ConfigureAwait(false);
            method = result.Method;
            foreach (var entry in result.Cues) cues[entry.Key] = entry.Value;
            foreach (var entry in result.Failures) failures[entry.Key] = entry.Value;
        }

        for (var i = 0; i < externalIds.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var (track, fromAdded) = externalIds[i];
            try
            {
                cues[track.Id] = await ExternalSubtitleFile.ReadAsync(track, fromAdded ? null : fileAccess, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                failures[track.Id] = ex.GetType().Name;
            }

            if (embeddedIds.Count == 0 && progress is not null)
                progress.Report((double)(i + 1) / externalIds.Count);
        }

        progress?.Report(1.0);
        return new SubtitleReadResult(cues, failures, method);
    }

    private IReadOnlyList<(SubtitleTrack Track, bool FromAdded)> ResolveExternalTracks()
    {
        var result = new List<(SubtitleTrack Track, bool FromAdded)>();
        var byId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var track in ExternalSubtitleFinder.Find(video.Identity.Path, fileAccess))
        {
            byId[track.Id] = result.Count;
            result.Add((track, false));
        }

        if (addedSubtitles is not null && !string.IsNullOrEmpty(mediaId))
        {
            foreach (var added in addedSubtitles.List(mediaId))
            {
                var track = BuildAddedTrack(added);
                if (track is null)
                    continue;
                if (byId.TryGetValue(track.Id, out var index))
                    result[index] = (track, true);
                else
                {
                    byId[track.Id] = result.Count;
                    result.Add((track, true));
                }
            }
        }

        return result;
    }

    private static SubtitleTrack? BuildAddedTrack(AddedSubtitle added)
    {
        var ext = Path.GetExtension(added.FileName);
        SubtitleFormat format;
        string version;
        if (ext.Equals(".srt", StringComparison.OrdinalIgnoreCase))
        {
            format = SubtitleFormat.Srt;
            version = "srt-2";
        }
        else if (ext.Equals(".ass", StringComparison.OrdinalIgnoreCase))
        {
            format = SubtitleFormat.Ass;
            version = "ass-2";
        }
        else
        {
            return null;
        }

        string? language = null;
        var isForced = false;
        var nameWithoutExt = Path.GetFileNameWithoutExtension(added.FileName);
        foreach (var segment in nameWithoutExt.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment.Equals("en", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("eng", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("english", StringComparison.OrdinalIgnoreCase))
            {
                language = segment.Equals("english", StringComparison.OrdinalIgnoreCase) ? "en" : segment.ToLowerInvariant();
            }
            else if (segment.Equals("forced", StringComparison.OrdinalIgnoreCase))
            {
                isForced = true;
            }
        }

        return new SubtitleTrack($"file:{added.FileName}", language, added.FileName, isForced, format)
        {
            IsExternal = true,
            ExternalPath = added.FullPath,
            ExternalSuffix = added.FileName,
            ExtractorVersion = version
        };
    }

    private EmbeddedContainer Container => EmbeddedSubtitleReader.FromExtension(Path.GetExtension(video.Identity.Path));
}

public sealed class LocalSubtitleSourceFactory(ILocalFileAccess? files = null, AddedSubtitles? addedSubtitles = null) : ISubtitleSourceFactory
{
    public ISubtitleSource Create(IVideoSource video, string? mediaId = null) =>
        new LocalSubtitleSource(video, files, addedSubtitles, mediaId);
}
