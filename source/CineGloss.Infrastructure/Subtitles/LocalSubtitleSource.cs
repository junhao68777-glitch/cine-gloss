using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Subtitles.Matroska;
using CineGloss.Infrastructure.Subtitles.Mp4;
using CineGloss.Infrastructure.Subtitles.Text;

namespace CineGloss.Infrastructure.Subtitles;

public sealed class LocalSubtitleSource(IVideoSource video) : ISubtitleSource
{
    private IReadOnlyList<SubtitleTrack>? _cachedExternal;

    public async ValueTask<IReadOnlyList<SubtitleTrack>> ListTracksAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var tracks = new List<SubtitleTrack>();
        var ext = Path.GetExtension(video.Identity.Path);

        if (IsMatroska(ext))
        {
            await using var stream = await video.OpenReadAsync(ct).ConfigureAwait(false);
            var reader = MatroskaSubtitleReader.Open(stream);
            tracks.AddRange(reader.Tracks);
        }
        else if (IsMp4(ext))
        {
            await using var stream = await video.OpenReadAsync(ct).ConfigureAwait(false);
            var reader = Mp4SubtitleReader.Open(stream);
            tracks.AddRange(reader.Tracks);
        }

        _cachedExternal = ExternalSubtitleFinder.Find(video.Identity.Path);
        tracks.AddRange(_cachedExternal);
        return tracks;
    }

    public async ValueTask<SubtitleReadResult> ReadCuesAsync(IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var externalTracks = _cachedExternal ?? ExternalSubtitleFinder.Find(video.Identity.Path);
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
            var ext = Path.GetExtension(video.Identity.Path);
            if (IsMatroska(ext))
            {
                await using var stream = await video.OpenReadAsync(ct).ConfigureAwait(false);
                var reader = MatroskaSubtitleReader.Open(stream);
                var res = reader.Read(embeddedIds, MatroskaReadMode.Auto, progress, ct);
                method = res.Method;
                foreach (var kv in res.Cues) cues[kv.Key] = kv.Value;
                foreach (var kv in res.Failures) failures[kv.Key] = kv.Value;
            }
            else if (IsMp4(ext))
            {
                await using var stream = await video.OpenReadAsync(ct).ConfigureAwait(false);
                var reader = Mp4SubtitleReader.Open(stream);
                var res = reader.Read(embeddedIds, progress, ct);
                method = res.Method;
                foreach (var kv in res.Cues) cues[kv.Key] = kv.Value;
                foreach (var kv in res.Failures) failures[kv.Key] = kv.Value;
            }
        }

        for (var i = 0; i < externalIds.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var track = externalIds[i];
            try
            {
                var bytes = await File.ReadAllBytesAsync(track.ExternalPath!, ct).ConfigureAwait(false);
                var text = SubtitleFileDecoder.Decode(bytes);
                var drafts = track.Format == SubtitleFormat.Ass
                    ? AssFileParser.Parse(text)
                    : SrtParser.Parse(text);
                cues[track.Id] = Cues.Build(drafts);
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

    private static bool IsMatroska(string ext) =>
        ext.Equals(".mkv", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".mka", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".webm", StringComparison.OrdinalIgnoreCase);

    private static bool IsMp4(string ext) =>
        ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".m4v", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".mov", StringComparison.OrdinalIgnoreCase);
}

public sealed class LocalSubtitleSourceFactory : ISubtitleSourceFactory
{
    public ISubtitleSource Create(IVideoSource video) => new LocalSubtitleSource(video);
}
