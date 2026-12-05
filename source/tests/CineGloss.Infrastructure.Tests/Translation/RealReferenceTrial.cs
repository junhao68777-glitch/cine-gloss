using System.Globalization;
using System.Text;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Reference;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Subtitles;
using CineGloss.Infrastructure.Subtitles.Text;

namespace CineGloss.Infrastructure.Tests.Translation;

public sealed class RealReferenceTrial
{
    [Fact(Explicit = true)]
    public async Task Aligns_embedded_and_shifted_external_reference()
    {
        var path = Environment.GetEnvironmentVariable("CINEGLOSS_REAL_MKV");
        if (string.IsNullOrWhiteSpace(path))
            Assert.Skip("CINEGLOSS_REAL_MKV is not set.");
        var video = new LocalFileVideoSourceFactory().TryCreate(path);
        Assert.NotNull(video);
        var source = new LocalSubtitleSource(video);
        var ct = TestContext.Current.CancellationToken;
        var tracks = await source.ListTracksAsync(ct);
        var referenceTrack = Assert.Single(tracks, track => track.Id == "mkv:4");
        var read = await source.ReadCuesAsync(["mkv:13", referenceTrack.Id], null, ct);
        var english = read.Cues["mkv:13"];
        var chinese = read.Cues[referenceTrack.Id];
        var candidate = new ReferenceCandidate(referenceTrack, ReferenceKind.Simplified, chinese.Count);
        var label = referenceTrack.Title ?? "简体中文";

        var original = Assert.IsType<ReferenceState.Ready>(ReferencePreparation.Prepare(candidate, label, chinese, english));
        Assert.Equal(TimeSpan.Zero, original.Reference.Offset);

        var directory = TestPaths.NewTempDirectory();
        try
        {
            var srtPath = Path.Combine(directory, "shifted.zh.srt");
            var shift = TimeSpan.FromSeconds(3);
            var srt = new StringBuilder();
            foreach (var cue in chinese)
            {
                srt.Append(CultureInfo.InvariantCulture,
                    $"{cue.Index + 1}\n{SrtTime(cue.Start + shift)} --> {SrtTime(cue.End + shift)}\n{cue.Text}\n\n");
            }
            var gb18030 = CodePagesEncodingProvider.Instance.GetEncoding(54936)!;
            await File.WriteAllTextAsync(srtPath, srt.ToString(), gb18030, ct);
            var externalCues = Cues.Build(SrtParser.Parse(SubtitleFileDecoder.Decode(await File.ReadAllBytesAsync(srtPath, ct))));
            var external = Assert.IsType<ReferenceState.Ready>(ReferencePreparation.Prepare(candidate, label, externalCues, english));
            Assert.InRange((external.Reference.Offset + shift).TotalMilliseconds, -100, 100);
            TestContext.Current.TestOutputHelper?.WriteLine($"Resolved external offset: {external.Reference.Offset.TotalMilliseconds:F0} ms");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }

        var end = english.Max(cue => cue.End);
        var mirrored = chinese.Select(cue => cue with { Start = end - cue.End, End = end - cue.Start }).ToArray();
        Assert.Equal(new ReferenceState.Unavailable(ReferenceSkipReason.TimingMismatch),
            ReferencePreparation.Prepare(candidate, label, mirrored, english));
    }

    private static string SrtTime(TimeSpan time) => time.ToString(@"hh\:mm\:ss\,fff", CultureInfo.InvariantCulture);
}
