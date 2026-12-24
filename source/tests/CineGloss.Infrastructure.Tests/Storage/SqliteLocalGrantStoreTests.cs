using CineGloss.Core.Abstractions;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteLocalGrantStoreTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();

    [Fact]
    public void Numbers_are_not_reused_after_delete()
    {
        var store = new SqliteLocalGrantStore(new SqliteDatabase(Path.Combine(directory, "grants.db")));
        var now = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

        var first = store.Add(LocalGrantKind.Folder, "content://a", "auth|primary:A", "A", now);
        store.Delete(first.Id);
        var second = store.Add(LocalGrantKind.Folder, "content://b", "auth|primary:B", "B", now.AddMinutes(1));

        Assert.True(second.Id > first.Id);
        Assert.Null(store.Find(first.Id));
        Assert.Equal(second, store.FindByDocument(LocalGrantKind.Folder, "auth|primary:B"));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
