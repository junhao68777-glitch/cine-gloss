using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using CineGloss.DictBuilder.Build;
using CineGloss.Infrastructure.Lexicon;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Tests.Lexicon;

public sealed class SqliteLexiconStoreTests : IDisposable
{
    private readonly string _dir = TestPaths.NewTempDirectory();
    private readonly string _dbPath;

    public SqliteLexiconStoreTests()
    {
        _dbPath = Path.Combine(_dir, "dict.db");
        DictWriter.Write(_dbPath, new DictData(LexiconFixture.Words, LexiconFixture.Lemmas, LexiconFixture.Phrases));
    }

    [Fact]
    public void Reads_words_lemmas_and_phrases()
    {
        var log = new RecordingLog();
        using var store = SqliteLexiconStore.TryOpen(_dbPath, log);
        Assert.NotNull(store);

        var read = store.FindWord("read");
        Assert.NotNull(read);
        Assert.Equal(["riːd", "red"], read.PhoneticsUk);
        Assert.Equal(ExamTags.Zk | ExamTags.Gk, read.Tags);
        Assert.Null(read.Lemma);

        var running = store.FindWord("running");
        Assert.NotNull(running);
        Assert.Equal("run", running.Lemma);

        Assert.Equal("run", store.FindLemma("ran"));

        var phrases = store.FindPhrases("leave behind");
        Assert.Equal(["leave behind", "left behind"], phrases.Select(static p => p.Phrase).ToArray());
    }

    [Fact]
    public void Lookup_works_over_sqlite()
    {
        var log = new RecordingLog();
        using var store = SqliteLexiconStore.TryOpen(_dbPath, log);
        Assert.NotNull(store);

        var result = new StoreLexicon(store).Lookup("running");
        Assert.NotNull(result);
        Assert.Equal("run", result.Entry.Word);
    }

    [Fact]
    public void Missing_file_returns_null_and_logs()
    {
        var log = new RecordingLog();
        var store = SqliteLexiconStore.TryOpen(Path.Combine(_dir, "missing.db"), log);
        Assert.Null(store);
        Assert.Contains(("lexicon.missing", "reason=file"), log.Events);
    }

    [Fact]
    public void Version_mismatch_returns_null()
    {
        using (var conn = new SqliteConnection($"Data Source={_dbPath};Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA user_version = 2;";
            cmd.ExecuteNonQuery();
        }
        SqliteConnection.ClearAllPools();

        var log = new RecordingLog();
        var store = SqliteLexiconStore.TryOpen(_dbPath, log);
        Assert.Null(store);
        Assert.Contains(("lexicon.missing", "reason=version"), log.Events);
    }

    [Fact]
    public void Opened_event_is_logged()
    {
        var log = new RecordingLog();
        using var store = SqliteLexiconStore.TryOpen(_dbPath, log);
        Assert.NotNull(store);
        Assert.Contains(log.Events, static e => e.Name == "lexicon.opened" && e.Fields.StartsWith("ms=", StringComparison.Ordinal));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, true);
    }

    private sealed class RecordingLog : IAppLog
    {
        public List<(string Name, string Fields)> Events { get; } = [];
        public void Write(string eventName, string fields) => Events.Add((eventName, fields));
    }
}
