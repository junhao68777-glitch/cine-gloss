using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteReferenceChoiceRepositoryTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();

    [Fact]
    public void Saves_and_finds_choice()
    {
        var db = new SqliteDatabase(Path.Combine(directory, "test.db"));
        var media = new SqliteMediaItemRepository(db)
            .GetOrAdd(new VideoIdentity(@"E:\videos\ep1.mkv", 100, DateTimeOffset.UnixEpoch));
        var choices = new SqliteReferenceChoiceRepository(db);
        Assert.Null(choices.Find(media.Id));

        var track = new ReferenceChoice(media.Id, ReferenceChoiceMode.Track, "mkv:4");
        choices.Save(track);
        Assert.Equal(track, choices.Find(media.Id));

        var none = new ReferenceChoice(media.Id, ReferenceChoiceMode.None, "");
        choices.Save(none);
        Assert.Equal(none, choices.Find(media.Id));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }
}
