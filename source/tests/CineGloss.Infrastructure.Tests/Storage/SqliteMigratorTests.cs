using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class SqliteMigratorTests : IDisposable
{
    private const string VersionQuery = "PRAGMA user_version";
    private readonly string directory = TestPaths.NewTempDirectory();

    [Fact]
    public void Fresh_database_reaches_latest_version()
    {
        using var connection = Open();
        SqliteMigrator.Migrate(connection);
        var migrationCount = typeof(SqliteMigrator).Assembly
            .GetManifestResourceNames()
            .Count(name => name.StartsWith("migrations/", StringComparison.Ordinal) && name.EndsWith(".sql", StringComparison.Ordinal));
        Assert.Equal((long)migrationCount, Execute(connection, VersionQuery));
        Assert.True(HasTable(connection, "request_trace"));
        Assert.True(HasTable(connection, "series_context"));
        Assert.True(HasTable(connection, "library_root"));
        Assert.True(HasTable(connection, "library_title"));
        Assert.True(HasTable(connection, "library_episode_name"));
        Assert.True(HasTable(connection, "media_item"));
        Assert.True(HasTable(connection, "watch_history"));
        Assert.True(HasTable(connection, "subtitle_track_cache"));
        Assert.True(HasTable(connection, "media_subtitle_choice"));
        Assert.True(HasTable(connection, "translation_revision"));
        Assert.True(HasTable(connection, "cue_result"));
        Assert.True(HasTable(connection, "media_translation"));
        Assert.Equal("wal", Execute(connection, "PRAGMA journal_mode"));
    }

    [Fact]
    public void Running_twice_is_a_no_op()
    {
        using var connection = Open();
        (int, string)[] scripts = [(1, "CREATE TABLE a(x)")];
        SqliteMigrator.Migrate(connection, scripts);
        SqliteMigrator.Migrate(connection, scripts);
        Assert.Equal(1L, Execute(connection, VersionQuery));
    }

    [Fact]
    public void Upgrades_from_older_version()
    {
        using var connection = Open();
        SqliteMigrator.Migrate(connection, [(1, "CREATE TABLE a(x)")]);
        SqliteMigrator.Migrate(connection, [(1, "CREATE TABLE a(x)"), (2, "CREATE TABLE b(y)")]);
        Assert.Equal(2L, Execute(connection, VersionQuery));
        Assert.True(HasTable(connection, "a"));
        Assert.True(HasTable(connection, "b"));
    }

    [Fact]
    public void Upgrade_keeps_watch_history()
    {
        using var connection = Open();
        var assembly = typeof(SqliteMigrator).Assembly;
        var scripts = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("migrations/", StringComparison.Ordinal) && name.EndsWith(".sql", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select((name, index) =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
                return (index + 1, reader.ReadToEnd());
            })
            .ToArray();
        SqliteMigrator.Migrate(connection, scripts[..16]);
        Execute(connection, """
            INSERT INTO media_item (id, path, size, last_write_utc, title, created_utc) VALUES ('old', 'old.mkv', 1, 0, 'old', 0);
            INSERT INTO watch_history (media_id, last_watched_utc, position_ms, duration_ms, is_completed, from_other_device)
            VALUES ('old', 1000, 2000, 3000, 1, 1);
            """);

        SqliteMigrator.Migrate(connection, scripts[..17]);

        Assert.Equal(17L, Execute(connection, VersionQuery));
        Assert.Equal("old|1000|2000|3000|1|1", Execute(connection,
            "SELECT media_id || '|' || last_watched_utc || '|' || position_ms || '|' || duration_ms || '|' || is_completed || '|' || from_other_device FROM watch_history"));
        Assert.True(HasTable(connection, "server_history_deletion"));
    }

    [Fact]
    public void Failing_script_rolls_back()
    {
        using var connection = Open();
        SqliteMigrator.Migrate(connection, [(1, "CREATE TABLE a(x)")]);
        Assert.Throws<SqliteException>(() => SqliteMigrator.Migrate(connection,
            [(1, "CREATE TABLE a(x)"), (2, "CREATE TABLE b(y); NOT SQL")]));
        Assert.Equal(1L, Execute(connection, VersionQuery));
        Assert.False(HasTable(connection, "b"));
    }

    [Fact]
    public void Newer_database_is_rejected()
    {
        using var connection = Open();
        Execute(connection, "PRAGMA user_version = 99");
        Assert.Throws<InvalidOperationException>(() => SqliteMigrator.Migrate(connection));
        Assert.Equal(99L, Execute(connection, VersionQuery));
    }

    [Fact]
    public void Version_gap_is_rejected()
    {
        using var connection = Open();
        Assert.Throws<InvalidOperationException>(() => SqliteMigrator.Migrate(connection,
            [(1, "CREATE TABLE a(x)"), (3, "CREATE TABLE b(y)")]));
        Assert.Equal(0L, Execute(connection, VersionQuery));
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "test.db")
        }.ToString());
        connection.Open();
        return connection;
    }

    private static object? Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static bool HasTable(SqliteConnection connection, string table) =>
        Execute(connection, $"SELECT name FROM sqlite_master WHERE type = 'table' AND name = '{table}'") is string;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, recursive: true);
    }
}
