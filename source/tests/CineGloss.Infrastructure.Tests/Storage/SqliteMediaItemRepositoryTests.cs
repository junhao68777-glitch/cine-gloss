using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteMediaItemRepositoryTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();

    [Fact]
    public void GetOrAdd_creates_then_reuses_id()
    {
        var repository = CreateRepository();
        var identity = CreateIdentity("Sample.mkv");
        var item = repository.GetOrAdd(identity);
        Assert.Equal(item.Id, repository.GetOrAdd(identity).Id);
        Assert.Equal("Sample", item.Title);
        Assert.Equal(item, repository.Find(item.Id));
    }

    [Fact]
    public void Path_match_ignores_case_and_updates_identity()
    {
        var repository = CreateRepository();
        var item = repository.GetOrAdd(CreateIdentity("Sample.mkv"));
        var identity = CreateIdentity("sample.MKV") with { Size = 200, LastWriteTimeUtc = item.LastWriteTimeUtc.AddDays(1) };
        var updated = repository.GetOrAdd(identity);
        Assert.Equal(item.Id, updated.Id);
        Assert.Equal(identity.Size, updated.Size);
        Assert.Equal(identity.LastWriteTimeUtc, updated.LastWriteTimeUtc);
        Assert.Equal(updated, repository.Find(updated.Id));
    }

    [Fact]
    public void Find_unknown_returns_null() => Assert.Null(CreateRepository().Find("missing"));

    [Fact]
    public void Identification_is_written_on_add()
    {
        var repository = CreateRepository();
        var item = repository.GetOrAdd(CreateIdentity("Example.Show.S02E05.mkv"));
        Assert.Equal("tv:example show", item.Identification?.SeriesKey);
        Assert.Equal(item.Identification, repository.Find(item.Id)?.Identification);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Existing_rows_are_backfilled(bool useFind)
    {
        var database = new SqliteDatabase(Path.Combine(directory, "test.db"));
        var repository = new SqliteMediaItemRepository(database);
        var identity = CreateIdentity("Example.Show.S02E05.mkv");
        var created = repository.GetOrAdd(identity);
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE media_item SET kind = NULL, identified_title = NULL, year = NULL, season = NULL, episode = NULL, series_key = NULL, identify_version = NULL";
        command.ExecuteNonQuery();

        var result = useFind ? repository.Find(created.Id) : repository.GetOrAdd(identity);
        Assert.Equal(created.Id, result?.Id);
        Assert.Equal(created.Identification, result?.Identification);
        command.CommandText = "SELECT identify_version FROM media_item";
        Assert.Equal(1L, command.ExecuteScalar());
    }

    private SqliteMediaItemRepository CreateRepository() => new(new SqliteDatabase(Path.Combine(directory, "test.db")));

    private VideoIdentity CreateIdentity(string name) => new(Path.Combine(directory, name), 100, DateTimeOffset.UnixEpoch);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }
}
