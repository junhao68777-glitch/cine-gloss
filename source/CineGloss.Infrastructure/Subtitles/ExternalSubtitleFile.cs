using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Subtitles.Text;

namespace CineGloss.Infrastructure.Subtitles;

public static class ExternalSubtitleFile
{
    public static Task<IReadOnlyList<Cue>> ReadAsync(SubtitleTrack track, CancellationToken ct) =>
        ReadAsync(track, null, ct);

    public static async Task<IReadOnlyList<Cue>> ReadAsync(SubtitleTrack track, ILocalFileAccess? files, CancellationToken ct)
    {
        byte[] bytes;
        if (files is not null)
        {
            await using var stream = files.OpenRead(track.ExternalPath!);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, ct).ConfigureAwait(false);
            bytes = buffer.ToArray();
        }
        else
        {
            bytes = await File.ReadAllBytesAsync(track.ExternalPath!, ct).ConfigureAwait(false);
        }

        var text = SubtitleFileDecoder.Decode(bytes);
        return Cues.Build(track.Format == SubtitleFormat.Ass ? AssFileParser.Parse(text) : SrtParser.Parse(text));
    }
}
