using CineGloss.Core.SeriesContext;
using CineGloss.Core.Translation;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteSeriesContextStoreTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();

    [Fact]
    public void Revisions_increment_and_latest_ready_skips_failed()
    {
        var store = Create();
        var now = DateTimeOffset.UnixEpoch;
        Assert.Null(store.Latest("tv:example"));
        var ready = store.Save("tv:example", true, "背景", [], new(false, 0), now);
        var failed = store.Save("tv:example", false, "", [], new(false, 0), now);
        Assert.Equal(1, ready.Revision);
        Assert.Equal(2, failed.Revision);
        Assert.False(store.Latest("tv:example")!.IsReady);
        Assert.Equal(1, store.LatestReady("tv:example")!.Revision);
        Assert.Equal(1, store.Save("tv:other", true, "", [], new(false, 0), now).Revision);
    }

    [Fact]
    public void Glossary_round_trip()
    {
        var store = Create();
        var glossary = new GlossaryEntry[] { new("Captain", "船长", "职位"), new("Harbor", "港口", null) };
        var now = DateTimeOffset.UnixEpoch.AddSeconds(42);
        store.Save("tv:example", true, "背景", glossary, new(true, 3), now);
        var result = Assert.IsType<SeriesContextRecord>(store.Find("tv:example", 1));
        Assert.Equal(glossary, result.Glossary);
        Assert.Equal(new SeriesContextSources(true, 3), result.Sources);
        Assert.Equal("背景", result.Background);
        Assert.Equal(now, result.CreatedUtc);
    }

    private SqliteSeriesContextStore Create() => new(new SqliteDatabase(Path.Combine(directory, "test.db")));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }
}
