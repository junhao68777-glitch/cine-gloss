using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Subtitles.Matroska;
using CineGloss.Infrastructure.Subtitles.Mp4;

namespace CineGloss.Infrastructure.Subtitles;

public enum EmbeddedContainer { None, Matroska, Mp4 }

public static class EmbeddedSubtitleReader
{
    public static EmbeddedContainer FromExtension(string extension) => extension.ToLowerInvariant() switch
    {
        ".mkv" or ".mka" or ".webm" => EmbeddedContainer.Matroska,
        ".mp4" or ".m4v" or ".mov" => EmbeddedContainer.Mp4,
        _ => EmbeddedContainer.None
    };

    public static EmbeddedContainer FromServerContainer(string? container)
    {
        foreach (var format in (container ?? "").Split(',', StringSplitOptions.TrimEntries))
        {
            if (format.Equals("matroska", StringComparison.OrdinalIgnoreCase))
                return EmbeddedContainer.Matroska;
            if (FromExtension("." + format) is var recognized && recognized != EmbeddedContainer.None)
                return recognized;
        }
        return EmbeddedContainer.None;
    }

    public static async ValueTask<IReadOnlyList<SubtitleTrack>> ListAsync(Func<CancellationToken, ValueTask<Stream>> open,
        EmbeddedContainer container, CancellationToken ct)
    {
        if (container == EmbeddedContainer.None)
            return [];
        await using var stream = await open(ct).ConfigureAwait(false);
        return container == EmbeddedContainer.Matroska ? MatroskaSubtitleReader.Open(stream).Tracks : Mp4SubtitleReader.Open(stream).Tracks;
    }

    public static async ValueTask<TimeSpan> ReadStartTimeAsync(Func<CancellationToken, ValueTask<Stream>> open,
        EmbeddedContainer container, CancellationToken ct)
    {
        if (container != EmbeddedContainer.Matroska)
            return TimeSpan.Zero;
        await using var stream = await open(ct).ConfigureAwait(false);
        return MatroskaSubtitleReader.Open(stream).StartTime;
    }

    public static async ValueTask<SubtitleReadResult> ReadAsync(Func<CancellationToken, ValueTask<Stream>> open,
        EmbeddedContainer container, IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct)
    {
        if (container == EmbeddedContainer.None || trackIds.Count == 0)
            return new(new Dictionary<string, IReadOnlyList<Cue>>(), new Dictionary<string, string>(), "file");
        await using var stream = await open(ct).ConfigureAwait(false);
        return container == EmbeddedContainer.Matroska
            ? MatroskaSubtitleReader.Open(stream).Read(trackIds, MatroskaReadMode.Auto, progress, ct)
            : Mp4SubtitleReader.Open(stream).Read(trackIds, progress, ct);
    }
}
