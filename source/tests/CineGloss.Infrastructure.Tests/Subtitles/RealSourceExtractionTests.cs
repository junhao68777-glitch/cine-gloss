using System.Diagnostics;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Subtitles.Matroska;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class RealSourceExtractionTests
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact(Explicit = true)]
    public void RealSource_paths_agree()
    {
        var path = Environment.GetEnvironmentVariable("CINEGLOSS_REAL_MKV");
        if (string.IsNullOrWhiteSpace(path))
            Assert.Skip("CINEGLOSS_REAL_MKV is not set.");

        var openWatch = Stopwatch.StartNew();
        using var stream = File.OpenRead(path);
        var reader = MatroskaSubtitleReader.Open(stream);
        openWatch.Stop();

        var trackIds = reader.Tracks
            .Where(t => t.Format != SubtitleFormat.Graphic &&
                (string.Equals(t.Language, "eng", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(t.Language, "en", StringComparison.OrdinalIgnoreCase) ||
                 (t.Language?.StartsWith("en-", StringComparison.OrdinalIgnoreCase) ?? false) ||
                 string.IsNullOrEmpty(t.Language) ||
                 string.Equals(t.Language, "und", StringComparison.OrdinalIgnoreCase)))
            .Select(t => t.Id)
            .ToArray();

        var cuesWatch = Stopwatch.StartNew();
        var cuesResult = reader.Read(trackIds, MatroskaReadMode.CuesOnly, null, TestToken);
        cuesWatch.Stop();

        var scanWatch = Stopwatch.StartNew();
        var scanResult = reader.Read(trackIds, MatroskaReadMode.ScanOnly, null, TestToken);
        scanWatch.Stop();

        var equal = trackIds.All(id =>
            cuesResult.Cues.TryGetValue(id, out var a) &&
            scanResult.Cues.TryGetValue(id, out var b) &&
            a.SequenceEqual(b));
        var totalCues = trackIds.Sum(id => cuesResult.Cues.TryGetValue(id, out var list) ? list.Count : 0);

        var outDir = Path.Combine(TestPaths.RepoRoot, "tmp", "m2-real");
        Directory.CreateDirectory(outDir);
        File.WriteAllText(
            Path.Combine(outDir, "t01-extract.txt"),
            $"open_ms={openWatch.ElapsedMilliseconds} cues_ms={cuesWatch.ElapsedMilliseconds} scan_ms={scanWatch.ElapsedMilliseconds} tracks={trackIds.Length} cues={totalCues} equal={equal}{Environment.NewLine}");

        Assert.True(equal, "Cues path and scan path returned different cues.");
    }
}
