using System.Text;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Infrastructure.Subtitles.Matroska;
using CineGloss.Infrastructure.Subtitles.Text;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class MatroskaSubtitleReaderTests
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void Lists_subtitle_tracks()
    {
        using var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "sample.mkv"));
        var reader = MatroskaSubtitleReader.Open(stream);

        Assert.Collection(reader.Tracks,
            t => AssertTrack(t, "mkv:4", "en", "Full", false, SubtitleFormat.Srt, 4),
            t => AssertTrack(t, "mkv:5", "en", "Styled", false, SubtitleFormat.Ass, 5),
            t => AssertTrack(t, "mkv:6", "en", "Forced", true, SubtitleFormat.Srt, 6),
            t => AssertTrack(t, "mkv:7", "en", "Zlib", false, SubtitleFormat.Srt, 7));
    }

    [Theory]
    [InlineData(4, "srt")]
    [InlineData(5, "ass")]
    [InlineData(6, "srt")]
    [InlineData(7, "srt")]
    public void Cues_path_matches_mkvextract_export(int trackNumber, string extension)
    {
        using var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "sample.mkv"));
        var reader = MatroskaSubtitleReader.Open(stream);
        var id = $"mkv:{trackNumber}";
        var result = reader.Read([id], MatroskaReadMode.CuesOnly, null, TestToken);

        Assert.Equal("cues", result.Method);
        Assert.Empty(result.Failures);
        var actual = result.Cues[id];

        var expectedPath = Path.Combine(TestPaths.SamplesDir, "expected", $"sample-track{trackNumber}.{extension}");
        var expectedText = File.ReadAllText(expectedPath);
        var expected = Cues.Build(extension == "ass" ? AssFileParser.Parse(expectedText) : SrtParser.Parse(expectedText));

        Assert.Equal(expected, actual);

        if (extension == "ass")
        {
            var expectedLines = expectedText.ReplaceLineEndings("\n").Split('\n')
                .Where(l => l.StartsWith("Dialogue:", StringComparison.Ordinal))
                .ToArray();
            Assert.Equal(expectedLines, actual.Select(c => c.RawAss).ToArray());
        }
    }

    [Fact]
    public void Scan_path_matches_cues_path()
    {
        string[] ids = ["mkv:4", "mkv:5", "mkv:6", "mkv:7"];
        SubtitleReadResult cuesResult;
        SubtitleReadResult scanResult;

        using (var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "sample.mkv")))
            cuesResult = MatroskaSubtitleReader.Open(stream).Read(ids, MatroskaReadMode.CuesOnly, null, TestToken);

        using (var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "sample-nocues.mkv")))
            scanResult = MatroskaSubtitleReader.Open(stream).Read(ids, MatroskaReadMode.ScanOnly, null, TestToken);

        Assert.Equal("cues", cuesResult.Method);
        Assert.Equal("scan", scanResult.Method);
        foreach (var id in ids)
            Assert.Equal(cuesResult.Cues[id], scanResult.Cues[id]);
    }

    [Fact]
    public void Auto_uses_cues_when_indexed_and_scan_otherwise()
    {
        using (var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "sample.mkv")))
        {
            var result = MatroskaSubtitleReader.Open(stream).Read(["mkv:4"], MatroskaReadMode.Auto, null, TestToken);
            Assert.Equal("cues", result.Method);
        }

        using (var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "sample-nocues.mkv")))
        {
            var result = MatroskaSubtitleReader.Open(stream).Read(["mkv:4"], MatroskaReadMode.Auto, null, TestToken);
            Assert.Equal("scan", result.Method);
        }
    }

    [Fact]
    public void Zlib_track_matches_plain_track()
    {
        using var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "sample.mkv"));
        var result = MatroskaSubtitleReader.Open(stream).Read(["mkv:4", "mkv:7"], MatroskaReadMode.Auto, null, TestToken);
        Assert.Equal(result.Cues["mkv:4"], result.Cues["mkv:7"]);
    }

    [Fact]
    public void Header_stripping_block_is_restored()
    {
        var track = EbmlTestWriter.Element(0xAE, EbmlTestWriter.Concat(
            EbmlTestWriter.UIntElement(0xD7, 1),
            EbmlTestWriter.UIntElement(0x83, 17),
            EbmlTestWriter.StringElement(0x86, "S_TEXT/UTF8"),
            EbmlTestWriter.Element(0x6D80,
                EbmlTestWriter.Element(0x6240,
                    EbmlTestWriter.Element(0x5034, EbmlTestWriter.Concat(
                        EbmlTestWriter.UIntElement(0x4254, 3),
                        EbmlTestWriter.Element(0x4255, Encoding.UTF8.GetBytes("Hel"))))))));

        var zeroCluster = EbmlTestWriter.UIntElement(0xE7, 0);
        var tsElem = EbmlTestWriter.UIntElement(0xE7, 1000);
        var blockGroup = EbmlTestWriter.Element(0xA0, EbmlTestWriter.Concat(
            EbmlTestWriter.Element(0xA1, EbmlTestWriter.BlockPayload(1, 500, 0, Encoding.UTF8.GetBytes("lo world"))),
            EbmlTestWriter.UIntElement(0x9B, 1500)));
        var clusterPayload = EbmlTestWriter.Concat(tsElem, blockGroup);
        var bytes = EbmlTestWriter.BuildFile(track, [(zeroCluster, false), (clusterPayload, false)], [(1, 1, tsElem.Length)]);

        foreach (var mode in new[] { MatroskaReadMode.CuesOnly, MatroskaReadMode.ScanOnly })
        {
            using var ms = new MemoryStream(bytes);
            var result = MatroskaSubtitleReader.Open(ms).Read(["mkv:1"], mode, null, TestToken);
            var cue = Assert.Single(result.Cues["mkv:1"]);
            Assert.Equal(TimeSpan.FromSeconds(1.5), cue.Start);
            Assert.Equal(TimeSpan.FromSeconds(3.0), cue.End);
            Assert.Equal("Hello world", cue.Text);
        }
    }

    [Fact]
    public void Block_without_duration_ends_at_next_cue()
    {
        var track = SimpleUtf8Track(1);
        var cluster = EbmlTestWriter.Concat(
            EbmlTestWriter.UIntElement(0xE7, 0),
            EbmlTestWriter.Element(0xA3, EbmlTestWriter.BlockPayload(1, 0, 0, Encoding.UTF8.GetBytes("First"))),
            EbmlTestWriter.Element(0xA3, EbmlTestWriter.BlockPayload(1, 4000, 0, Encoding.UTF8.GetBytes("Second"))));
        var bytes = EbmlTestWriter.BuildFile(track, [(cluster, false)]);

        using var ms = new MemoryStream(bytes);
        var result = MatroskaSubtitleReader.Open(ms).Read(["mkv:1"], MatroskaReadMode.ScanOnly, null, TestToken);
        Assert.Collection(result.Cues["mkv:1"],
            c => Assert.Equal((TimeSpan.Zero, TimeSpan.FromSeconds(4), "First"), (c.Start, c.End, c.Text)),
            c => Assert.Equal((TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(9), "Second"), (c.Start, c.End, c.Text)));
    }

    [Fact]
    public void Laced_block_fails_only_that_track()
    {
        var tracks = EbmlTestWriter.Concat(SimpleUtf8Track(1), SimpleUtf8Track(2));
        var cluster = EbmlTestWriter.Concat(
            EbmlTestWriter.UIntElement(0xE7, 0),
            EbmlTestWriter.Element(0xA0, EbmlTestWriter.Concat(
                EbmlTestWriter.Element(0xA1, EbmlTestWriter.BlockPayload(1, 1000, 0, Encoding.UTF8.GetBytes("OK"))),
                EbmlTestWriter.UIntElement(0x9B, 1000))),
            EbmlTestWriter.Element(0xA3, EbmlTestWriter.BlockPayload(2, 1000, 0x02, Encoding.UTF8.GetBytes("Laced"))));
        var bytes = EbmlTestWriter.BuildFile(tracks, [(cluster, false)]);

        using var ms = new MemoryStream(bytes);
        var result = MatroskaSubtitleReader.Open(ms).Read(["mkv:1", "mkv:2"], MatroskaReadMode.ScanOnly, null, TestToken);
        Assert.Equal("unsupported-lacing", result.Failures["mkv:2"]);
        Assert.False(result.Cues.ContainsKey("mkv:2"));
        var cue = Assert.Single(result.Cues["mkv:1"]);
        Assert.Equal("OK", cue.Text);
    }

    [Fact]
    public void Unknown_size_cluster_is_scanned()
    {
        var track = SimpleUtf8Track(1);
        var cluster1 = EbmlTestWriter.Concat(
            EbmlTestWriter.UIntElement(0xE7, 0),
            EbmlTestWriter.Element(0xA0, EbmlTestWriter.Concat(
                EbmlTestWriter.Element(0xA1, EbmlTestWriter.BlockPayload(1, 1000, 0, Encoding.UTF8.GetBytes("One"))),
                EbmlTestWriter.UIntElement(0x9B, 1000))));
        var cluster2 = EbmlTestWriter.Concat(
            EbmlTestWriter.UIntElement(0xE7, 3000),
            EbmlTestWriter.Element(0xA0, EbmlTestWriter.Concat(
                EbmlTestWriter.Element(0xA1, EbmlTestWriter.BlockPayload(1, 500, 0, Encoding.UTF8.GetBytes("Two"))),
                EbmlTestWriter.UIntElement(0x9B, 1000))));
        var bytes = EbmlTestWriter.BuildFile(track, [(cluster1, true), (cluster2, true)]);

        using var ms = new MemoryStream(bytes);
        var result = MatroskaSubtitleReader.Open(ms).Read(["mkv:1"], MatroskaReadMode.ScanOnly, null, TestToken);
        Assert.Equal(["One", "Two"], result.Cues["mkv:1"].Select(c => c.Text).ToArray());
    }

    [Fact]
    public void Reports_progress_up_to_one()
    {
        var values = new List<double>();
        var progress = new SyncProgress(values.Add);
        using var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "sample.mkv"));
        MatroskaSubtitleReader.Open(stream).Read(["mkv:4"], MatroskaReadMode.Auto, progress, TestToken);

        Assert.NotEmpty(values);
        for (var i = 1; i < values.Count; i++)
            Assert.True(values[i] >= values[i - 1]);
        Assert.Equal(1.0, values[^1]);
    }

    [Fact]
    public void Cancellation_stops_read()
    {
        using var stream = File.OpenRead(Path.Combine(TestPaths.SamplesDir, "sample.mkv"));
        var reader = MatroskaSubtitleReader.Open(stream);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => reader.Read(["mkv:4"], MatroskaReadMode.Auto, null, cts.Token));
    }

    [Fact]
    public void Rejects_non_matroska_stream()
    {
        using var ms = new MemoryStream([1, 2, 3, 4, 5, 6, 7, 8]);
        Assert.Throws<InvalidDataException>(() => MatroskaSubtitleReader.Open(ms));
    }

    [Fact]
    public void Start_time_is_first_cluster_time()
    {
        var track = SimpleUtf8Track(1);
        var cluster = EbmlTestWriter.Concat(
            EbmlTestWriter.UIntElement(0xE7, 12000),
            EbmlTestWriter.Element(0xA0, EbmlTestWriter.Concat(
                EbmlTestWriter.Element(0xA1, EbmlTestWriter.BlockPayload(1, 0, 0, Encoding.UTF8.GetBytes("Offset"))),
                EbmlTestWriter.UIntElement(0x9B, 1000))));
        var bytes = EbmlTestWriter.BuildFile(track, [(cluster, false)], timestampScale: 1_000_000);

        using var ms = new MemoryStream(bytes);
        var reader = MatroskaSubtitleReader.Open(ms);
        var start = reader.StartTime;
        var cues = reader.Read(["mkv:1"], MatroskaReadMode.ScanOnly, null, TestToken).Cues["mkv:1"];
        Assert.Equal(TimeSpan.FromSeconds(12), start);
        Assert.Equal(TimeSpan.Zero, cues[0].Start);
    }

    [Fact]
    public void Cues_over_http_range_stream_uses_small_reads_and_matches_direct_read()
    {
        var track = SimpleUtf8Track(1);
        var padding = EbmlTestWriter.Element(0xEC, new byte[2 * 1024 * 1024]);
        var ts0 = EbmlTestWriter.UIntElement(0xE7, 0);
        var block0 = EbmlTestWriter.Element(0xA0, EbmlTestWriter.Concat(
            EbmlTestWriter.Element(0xA1, EbmlTestWriter.BlockPayload(1, 500, 0, Encoding.UTF8.GetBytes("Alpha"))),
            EbmlTestWriter.UIntElement(0x9B, 1000)));
        var ts1 = EbmlTestWriter.UIntElement(0xE7, 10000);
        var block1 = EbmlTestWriter.Element(0xA0, EbmlTestWriter.Concat(
            EbmlTestWriter.Element(0xA1, EbmlTestWriter.BlockPayload(1, 0, 0, Encoding.UTF8.GetBytes("Beta"))),
            EbmlTestWriter.UIntElement(0x9B, 1000)));
        var ts2 = EbmlTestWriter.UIntElement(0xE7, 20000);
        var block2 = EbmlTestWriter.Element(0xA0, EbmlTestWriter.Concat(
            EbmlTestWriter.Element(0xA1, EbmlTestWriter.BlockPayload(1, 0, 0, Encoding.UTF8.GetBytes("Gamma"))),
            EbmlTestWriter.UIntElement(0x9B, 1000)));

        var file = EbmlTestWriter.BuildFile(
            track,
            [
                (EbmlTestWriter.Concat(ts0, block0, padding), false),
                (EbmlTestWriter.Concat(ts1, block1, padding), false),
                (EbmlTestWriter.Concat(ts2, block2), false)
            ],
            [(1, 0, ts0.Length), (1, 1, ts1.Length), (1, 2, ts2.Length)]);

        SubtitleReadResult direct;
        using (var directStream = new MemoryStream(file))
            direct = MatroskaSubtitleReader.Open(directStream).Read(["mkv:1"], MatroskaReadMode.Auto, null, TestToken);

        var handler = new CineGloss.Infrastructure.Tests.MediaServers.HttpRangeStreamTests.RangeHandler(file);
        using var http = new HttpMessageInvoker(handler);
        using var rangeStream = new HttpRangeStream(http, new Uri("http://nas.invalid/sparse.mkv"), [], file.Length);
        var reader = MatroskaSubtitleReader.Open(rangeStream);
        var openBytes = handler.Bytes;
        var remote = reader.Read(["mkv:1"], MatroskaReadMode.Auto, null, TestToken);
        var readBytes = handler.Bytes - openBytes;

        Assert.Equal("cues", remote.Method);
        Assert.Equal(direct.Cues["mkv:1"], remote.Cues["mkv:1"]);
        Assert.True(readBytes <= 64 * 1024, $"Expected ReadViaCues to download <= 64 KB, got {readBytes} bytes.");
    }

    private static byte[] SimpleUtf8Track(int trackNumber) => EbmlTestWriter.Element(0xAE, EbmlTestWriter.Concat(
        EbmlTestWriter.UIntElement(0xD7, (ulong)trackNumber),
        EbmlTestWriter.UIntElement(0x83, 17),
        EbmlTestWriter.StringElement(0x86, "S_TEXT/UTF8")));

    private static void AssertTrack(SubtitleTrack t, string id, string lang, string title, bool forced,
        SubtitleFormat format, int containerNumber)
    {
        Assert.Equal(id, t.Id);
        Assert.Equal(lang, t.Language);
        Assert.Equal(title, t.Title);
        Assert.Equal(forced, t.IsForced);
        Assert.Equal(format, t.Format);
        Assert.Equal(containerNumber, t.ContainerTrackNumber);
        Assert.Equal("mkv-1", t.ExtractorVersion);
    }

    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
