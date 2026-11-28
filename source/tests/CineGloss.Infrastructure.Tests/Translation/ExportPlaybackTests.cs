using System.Text;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Export;
using CineGloss.Infrastructure.Mpv;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Tests.Mpv;

namespace CineGloss.Infrastructure.Tests.Translation;

public sealed class ExportPlaybackTests
{
    [Fact]
    public Task Srt_shows_both_lines() => CheckPlaybackAsync(false);

    [Fact]
    public Task Ass_shows_both_lines() => CheckPlaybackAsync(true);

    private static async Task CheckPlaybackAsync(bool ass)
    {
        var ct = TestContext.Current.CancellationToken;
        var timeout = TimeSpan.FromSeconds(10);
        var start = TimeSpan.FromSeconds(2);
        var target = start + TimeSpan.FromSeconds(0.5);
        Cue[] cues =
        [
            new(0, TimeSpan.Zero, TimeSpan.FromSeconds(1), "First line", null),
            new(1, start, TimeSpan.FromSeconds(4), "Second line", null)
        ];
        var results = new Dictionary<int, CueResult> { [1] = new(1, "第二句", []) };
        var directory = TestPaths.NewTempDirectory();
        try
        {
            var path = Path.Combine(directory, ass ? "bilingual.ass" : "bilingual.srt");
            var text = ass ? BilingualExporter.ToAss(cues, results, false) : BilingualExporter.ToSrt(cues, results);
            await File.WriteAllTextAsync(path, text, new UTF8Encoding(true), ct);
            await using var engine = new MpvPlaybackEngine([new("vo", "null"), new("ao", "null")]);
            var sample = new LocalFileVideoSourceFactory().TryCreate(Path.Combine(TestPaths.SamplesDir, "sample.mp4"));
            Assert.NotNull(sample);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(timeout);
            await engine.OpenAsync(sample, null, deadline.Token);
            await engine.WaitForAsync(s => s.HasStarted, timeout);
            engine.SetPaused(true);
            engine.AddSubtitleFile(path);
            var tracks = await engine.WaitForAsync(s => s.IsPaused && s.Tracks.Any(t => t.Kind == MediaTrackKind.Subtitle && t.IsExternal), timeout);
            engine.SetEngineSubtitle(Assert.Single(tracks.Tracks, t => t.Kind == MediaTrackKind.Subtitle && t.IsExternal).Id, true);
            engine.Seek(target);
            var state = await engine.WaitForAsync(s => Math.Abs((s.Position - target).TotalSeconds) <= 0.1 &&
                s.EngineSubtitle is { Start: var cueStart } && Math.Abs((cueStart - start).TotalSeconds) <= 0.1, timeout);
            Assert.Contains("Second line", state.EngineSubtitle!.Text);
            Assert.Contains("第二句", state.EngineSubtitle.Text);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
