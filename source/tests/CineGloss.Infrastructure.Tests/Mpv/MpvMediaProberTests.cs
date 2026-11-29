using CineGloss.Core.Library;
using CineGloss.Infrastructure.Mpv;
using System.Text.Json;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Mpv;

public sealed class MpvMediaProberTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();

    [Fact]
    public async Task Probes_sdr_sample_tracks_and_writes_frame()
    {
        var samplesDir = FindSamplesDirectory();
        var sampleFile = Path.Combine(samplesDir, "sample.mkv");
        var frameFile = Path.Combine(directory, "sdr.jpg");
        var prober = new MpvMediaProber();

        var result = await prober.ProbeAsync(sampleFile, frameFile, TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal(640, result.Tech.Width);
        Assert.Equal(360, result.Tech.Height);
        Assert.Equal(VideoDynamicRange.Sdr, result.Tech.DynamicRange);
        Assert.Equal("ac3", result.Tech.AudioCodec);
        Assert.Equal(6, result.Tech.AudioChannels);
        Assert.Equal(ExpectedEnglishSubCount(samplesDir, "sample.mkv"), result.Tech.EnglishSubtitleTracks);
        Assert.True(result.Tech.Duration > TimeSpan.Zero);
        Assert.True(result.FrameWritten);
        var bytes = await File.ReadAllBytesAsync(frameFile, TestContext.Current.CancellationToken);
        Assert.True(bytes.Length > 2);
        Assert.Equal(0xFF, bytes[0]);
        Assert.Equal(0xD8, bytes[1]);
    }

    [Fact]
    public async Task Probes_hdr10_sample_and_writes_frame()
    {
        var samplesDir = FindSamplesDirectory();
        var sampleFile = Path.Combine(samplesDir, "hdr10.mkv");
        var frameFile = Path.Combine(directory, "hdr10.jpg");
        var prober = new MpvMediaProber();

        var result = await prober.ProbeAsync(sampleFile, frameFile, TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal(VideoDynamicRange.Hdr10, result.Tech.DynamicRange);
        Assert.Equal(1, result.Tech.EnglishSubtitleTracks);
        Assert.True(result.FrameWritten);
        var bytes = await File.ReadAllBytesAsync(frameFile, TestContext.Current.CancellationToken);
        Assert.True(bytes.Length > 2);
        Assert.Equal(0xFF, bytes[0]);
        Assert.Equal(0xD8, bytes[1]);
    }

    [Fact]
    public async Task Missing_file_returns_null()
    {
        var prober = new MpvMediaProber();
        var frameFile = Path.Combine(directory, "missing.jpg");

        var result = await prober.ProbeAsync(Path.Combine(directory, "does-not-exist.mkv"), frameFile, TestContext.Current.CancellationToken);

        Assert.Null(result);
        Assert.False(File.Exists(frameFile));
    }

    private static string FindSamplesDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "tmp", "samples");
            if (File.Exists(Path.Combine(candidate, "sample.mkv")))
                return candidate;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("tmp/samples directory not found.");
    }

    private static int ExpectedEnglishSubCount(string samplesDir, string fileName)
    {
        var json = File.ReadAllText(Path.Combine(samplesDir, "tracks.json"));
        using var doc = JsonDocument.Parse(json);
        foreach (var entry in doc.RootElement.EnumerateArray())
        {
            if (entry.GetProperty("file").GetString() != fileName)
                continue;
            var count = 0;
            foreach (var stream in entry.GetProperty("streams").EnumerateArray())
            {
                if (stream.GetProperty("type").GetString() == "subtitle" &&
                    stream.TryGetProperty("language", out var lang) &&
                    lang.GetString() == "eng")
                {
                    count++;
                }
            }
            return count;
        }
        return 0;
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
