using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Library;

namespace CineGloss.Infrastructure.Subtitles;

public sealed class LocalSubtitleSource(IVideoSource video, ILocalFileAccess? files = null) : ISubtitleSource
{
    private readonly ILocalFileAccess fileAccess = files ?? SystemLocalFileAccess.Instance;
    private IReadOnlyList<SubtitleTrack>? _cachedExternal;

    public async ValueTask<IReadOnlyList<SubtitleTrack>> ListTracksAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var embedded = await EmbeddedSubtitleReader.ListAsync(video.OpenReadAsync, Container, ct).ConfigureAwait(false);
        _cachedExternal = ExternalSubtitleFinder.Find(video.Identity.Path, fileAccess);
        return [.. embedded, .. _cachedExternal];
    }

    public async ValueTask<SubtitleReadResult> ReadCuesAsync(IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var externalTracks = _cachedExternal ?? ExternalSubtitleFinder.Find(video.Identity.Path, fileAccess);
        var externalById = externalTracks.ToDictionary(t => t.Id, StringComparer.Ordinal);

        var embeddedIds = new List<string>();
        var externalIds = new List<SubtitleTrack>();
        foreach (var id in trackIds)
        {
            if (externalById.TryGetValue(id, out var extTrack))
                externalIds.Add(extTrack);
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
            var track = externalIds[i];
            try
            {
                cues[track.Id] = await ExternalSubtitleFile.ReadAsync(track, fileAccess, ct).ConfigureAwait(false);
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

    private EmbeddedContainer Container => EmbeddedSubtitleReader.FromExtension(Path.GetExtension(video.Identity.Path));
}

public sealed class LocalSubtitleSourceFactory(ILocalFileAccess? files = null) : ISubtitleSourceFactory
{
    public ISubtitleSource Create(IVideoSource video) => new LocalSubtitleSource(video, files);
}
