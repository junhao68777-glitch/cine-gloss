using System.Text;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Storage;
using CineGloss.Infrastructure.Subtitles;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Subtitles;

public sealed class AddedSubtitlesTests : IDisposable
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    private readonly string directory = TestPaths.NewTempDirectory();
    private readonly SqliteDatabase database;
    private readonly SqliteMediaItemRepository items;
    private readonly SqliteSubtitleTrackCache cache;
    private readonly AddedSubtitles added;

    public AddedSubtitlesTests()
    {
        database = new SqliteDatabase(Path.Combine(directory, "subs.db"));
        items = new SqliteMediaItemRepository(database);
        cache = new SqliteSubtitleTrackCache(database);
        added = new AddedSubtitles(database, Path.Combine(directory, "subtitles"), cache, new FixedClock(BaseTime));
    }

    [Fact]
    public async Task Added_file_is_listed_after_the_original_is_gone()
    {
        var media = items.GetOrAdd(new VideoIdentity("cinegloss-local://1/Clip.mkv", 100, BaseTime));
        var originalPath = Path.Combine(directory, "orig.srt");
        await File.WriteAllTextAsync(originalPath, "1\n00:00:01,000 --> 00:00:02,000\nHello world\n", TestToken);

        string? trackId;
        await using (var stream = File.OpenRead(originalPath))
            trackId = await added.AddAsync(media.Id, "Clip.en.srt", stream, TestToken);

        File.Delete(originalPath);
        Assert.Equal("file:Clip.en.srt", trackId);

        var listed = Assert.Single(added.List(media.Id));
        Assert.Equal("Clip.en.srt", listed.FileName);
        Assert.True(File.Exists(listed.FullPath));
    }

    [Fact]
    public async Task Replacing_a_file_drops_its_cached_track()
    {
        var media = items.GetOrAdd(new VideoIdentity("cinegloss-local://1/Clip.mkv", 100, BaseTime));
        await using (var s1 = new MemoryStream(Encoding.UTF8.GetBytes("1\n00:00:01,000 --> 00:00:02,000\nFirst line\n")))
            await added.AddAsync(media.Id, "Clip.srt", s1, TestToken);

        var firstStored = Assert.Single(added.List(media.Id)).FullPath;
        cache.Save(new CachedSubtitleTrack(media.Id, "file:Clip.srt", "srt-2", 100, BaseTime, "h1",
            [new Cue(0, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), "First line", null)]));
        Assert.NotNull(cache.Find(media.Id, "file:Clip.srt"));

        await using (var s2 = new MemoryStream(Encoding.UTF8.GetBytes("1\n00:00:01,000 --> 00:00:02,000\nSecond line\n")))
            await added.AddAsync(media.Id, "Clip.srt", s2, TestToken);

        Assert.Null(cache.Find(media.Id, "file:Clip.srt"));
        Assert.False(File.Exists(firstStored));
        var secondStored = Assert.Single(added.List(media.Id)).FullPath;
        Assert.Contains("Second line", await File.ReadAllTextAsync(secondStored, TestToken));
    }

    [Fact]
    public async Task File_without_cues_is_not_kept()
    {
        var media = items.GetOrAdd(new VideoIdentity("cinegloss-local://1/Clip.mkv", 100, BaseTime));
        await using var empty = new MemoryStream(Encoding.UTF8.GetBytes("not a valid subtitle file"));

        var trackId = await added.AddAsync(media.Id, "Empty.srt", empty, TestToken);

        Assert.Null(trackId);
        Assert.Empty(added.List(media.Id));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
