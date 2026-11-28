using System.Text.Json;
using System.Text.Json.Serialization;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Translation;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteSeriesContextStore(SqliteDatabase database) : ISeriesContextStore
{
    public SeriesContextRecord? LatestReady(string seriesKey) => Read(seriesKey, readyOnly: true);
    public SeriesContextRecord? Latest(string seriesKey) => Read(seriesKey);
    public SeriesContextRecord? Find(string seriesKey, int revision) => Read(seriesKey, revision);

    public SeriesContextRecord Save(string seriesKey, bool isReady, string background, IReadOnlyList<GlossaryEntry> glossary,
        SeriesContextSources sources, DateTimeOffset now)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO series_context (series_key, revision, status, background, glossary, sources, created_utc)
            SELECT $key, COALESCE(MAX(revision), 0) + 1, $status, $background, $glossary, $sources, $created
            FROM series_context WHERE series_key = $key
            RETURNING revision
            """;
        cmd.Parameters.AddWithValue("$key", seriesKey);
        cmd.Parameters.AddWithValue("$status", isReady ? "ready" : "failed");
        cmd.Parameters.AddWithValue("$background", background);
        cmd.Parameters.AddWithValue("$glossary", JsonSerializer.Serialize(glossary.Select(g => new StoredEntry(g.Source, g.Target, g.Note))));
        cmd.Parameters.AddWithValue("$sources", JsonSerializer.Serialize(new StoredSources(sources.UsedSearch, sources.SearchResults)));
        cmd.Parameters.AddWithValue("$created", now.ToUnixTimeMilliseconds());
        var revision = checked((int)(long)cmd.ExecuteScalar()!);
        transaction.Commit();
        return new(seriesKey, revision, isReady, background, Array.AsReadOnly(glossary.ToArray()), sources, now);
    }

    private SeriesContextRecord? Read(string seriesKey, int? revision = null, bool readyOnly = false)
    {
        using var connection = database.OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT revision, status, background, glossary, sources, created_utc
            FROM series_context WHERE series_key = $key AND ($revision IS NULL OR revision = $revision)
              AND ($readyOnly = 0 OR status = 'ready') ORDER BY revision DESC LIMIT 1
            """;
        cmd.Parameters.AddWithValue("$key", seriesKey);
        cmd.Parameters.AddWithValue("$revision", (object?)revision ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$readyOnly", readyOnly ? 1 : 0);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;
        var glossary = JsonSerializer.Deserialize<StoredEntry[]>(reader.GetString(3)) ?? [];
        var sources = JsonSerializer.Deserialize<StoredSources>(reader.GetString(4))!;
        return new(seriesKey, reader.GetInt32(0), reader.GetString(1) == "ready", reader.GetString(2),
            Array.AsReadOnly(glossary.Select(g => new GlossaryEntry(g.Source, g.Target, g.Note)).ToArray()),
            new(sources.Search, sources.Results), DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(5)));
    }

    private sealed record StoredEntry([property: JsonPropertyName("s")] string Source, [property: JsonPropertyName("t")] string Target,
        [property: JsonPropertyName("n")] string? Note);
    private sealed record StoredSources([property: JsonPropertyName("search")] bool Search, [property: JsonPropertyName("results")] int Results);
}
