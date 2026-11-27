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

    private SqliteMediaItemRepository CreateRepository() => new(new SqliteDatabase(Path.Combine(directory, "test.db")));

    private VideoIdentity CreateIdentity(string name) => new(Path.Combine(directory, name), 100, DateTimeOffset.UnixEpoch);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }
}
