using System.Diagnostics;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;

namespace CineGloss.Core.Subtitles;

public sealed record LoadedSubtitleTrack(SubtitleTrack Track, IReadOnlyList<Cue> Cues, string SourceHash);

public sealed record SubtitleLoadResult(
    IReadOnlyList<SubtitleTrack> Tracks,
    IReadOnlyDictionary<string, LoadedSubtitleTrack> Loaded,
    IReadOnlyCollection<string> Failed)
{
    public IReadOnlyDictionary<string, string> FailureReasons { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}

public sealed class SubtitleLoader(ISubtitleTrackCache cache, IAppLog log)
{
    public async Task<SubtitleLoadResult> LoadAsync(
        string mediaId,
        VideoIdentity identity,
        ISubtitleSource source,
        IProgress<double>? progress,
        CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var tracks = await source.ListTracksAsync(ct).ConfigureAwait(false);
        var trackIndexById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < tracks.Count; i++)
            trackIndexById[tracks[i].Id] = i;

        var candidates = tracks
            .Where(t => t.Format != SubtitleFormat.Graphic &&
                (SubtitleLanguage.IsEnglishOrUnknown(t.Language) || SubtitleLanguage.IsChinese(t.Language)))
            .ToArray();

        var loaded = new Dictionary<string, LoadedSubtitleTrack>(StringComparer.Ordinal);
        var failed = new List<string>();
        var failureReasons = new Dictionary<string, string>(StringComparer.Ordinal);
        var toRead = new List<SubtitleTrack>();
        var identityMs = identity.LastWriteTimeUtc.ToUnixTimeMilliseconds();
        var cachedCount = 0;

        foreach (var track in candidates)
        {
            var cached = cache.Find(mediaId, track.Id);
            if (cached is not null &&
                string.Equals(cached.ExtractorVersion, track.ExtractorVersion, StringComparison.Ordinal) &&
                cached.SourceSize == identity.Size &&
                cached.SourceLastWriteUtc.ToUnixTimeMilliseconds() == identityMs)
            {
                loaded[track.Id] = new LoadedSubtitleTrack(track, cached.Cues, cached.SourceHash);
                cachedCount++;
            }
            else
            {
                toRead.Add(track);
            }
        }

        var readCount = 0;
        var method = "none";

        if (toRead.Count > 0)
        {
            var trackById = toRead.ToDictionary(t => t.Id, StringComparer.Ordinal);
            var readResult = await source.ReadCuesAsync(trackById.Keys.ToArray(), progress, ct).ConfigureAwait(false);
            method = readResult.Method;

            foreach (var (id, cues) in readResult.Cues)
            {
                if (!trackById.TryGetValue(id, out var track))
                    continue;
                var hash = SourceHash.Compute(cues);
                loaded[id] = new LoadedSubtitleTrack(track, cues, hash);
                cache.Save(new CachedSubtitleTrack(
                    mediaId, id, track.ExtractorVersion, identity.Size, identity.LastWriteTimeUtc, hash, cues));
                readCount++;
            }

            foreach (var (id, reason) in readResult.Failures)
            {
                failed.Add(id);
                failureReasons[id] = reason;
                var index = trackIndexById.TryGetValue(id, out var idx) ? idx : -1;
                log.Write("subtitle.failed", FormattableString.Invariant($"track={index} reason={reason}"));
            }
        }

        sw.Stop();
        log.Write("subtitle.loaded", FormattableString.Invariant(
            $"ms={sw.ElapsedMilliseconds} tracks={tracks.Count} candidates={candidates.Length} cached={cachedCount} read={readCount} failed={failed.Count} method={method}"));

        return new SubtitleLoadResult(tracks, loaded, failed) { FailureReasons = failureReasons };
    }
}
