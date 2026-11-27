using CineGloss.Core.Abstractions;
using CineGloss.Infrastructure.Storage;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class FileAppLogTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly FixedClock clock = new(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Writes_one_line_per_event()
    {
        new FileAppLog(directory, clock).Write("app.started", "version=1.0.0");
        var line = Assert.Single(File.ReadAllLines(LogPath(0)));
        Assert.EndsWith(" app.started version=1.0.0", line);
    }

    [Fact]
    public void Prunes_files_older_than_seven_days()
    {
        File.WriteAllText(LogPath(-8), "old");
        File.WriteAllText(LogPath(-6), "recent");
        _ = new FileAppLog(directory, clock);
        Assert.False(File.Exists(LogPath(-8)));
        Assert.True(File.Exists(LogPath(-6)));
    }

    private string LogPath(int days) => Path.Combine(directory, $"cinegloss-{clock.UtcNow.ToLocalTime().AddDays(days):yyyyMMdd}.log");

    public void Dispose() => Directory.Delete(directory, recursive: true);

    private sealed record FixedClock(DateTimeOffset UtcNow) : IClock;
}
