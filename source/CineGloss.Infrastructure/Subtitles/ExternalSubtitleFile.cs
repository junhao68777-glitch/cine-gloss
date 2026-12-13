using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Subtitles.Text;

namespace CineGloss.Infrastructure.Subtitles;

public static class ExternalSubtitleFile
{
    public static async Task<IReadOnlyList<Cue>> ReadAsync(SubtitleTrack track, CancellationToken ct)
    {
        var bytes = await File.ReadAllBytesAsync(track.ExternalPath!, ct).ConfigureAwait(false);
        var text = SubtitleFileDecoder.Decode(bytes);
        return Cues.Build(track.Format == SubtitleFormat.Ass ? AssFileParser.Parse(text) : SrtParser.Parse(text));
    }
}
