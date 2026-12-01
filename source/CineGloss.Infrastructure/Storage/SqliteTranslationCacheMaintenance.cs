using CineGloss.Core.Translation.Cache;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteTranslationCacheMaintenance(SqliteDatabase database, SqliteRequestTraceStore? traces = null) : ITranslationCacheMaintenance
{
    public IReadOnlyList<CachedVideo> ListVideos()
    {
        using var conn = database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                mt.media_id,
                mi.title,
                CASE WHEN lt.kind = 'tv' THEN COALESCE(NULLIF(TRIM(lt.display_title), ''), lt.title) ELSE NULL END,
                mi.season,
                mi.episode,
                mt.source_hash,
                MAX(tr.created_utc) AS last_utc
            FROM media_translation mt
            JOIN media_item mi ON mi.id = mt.media_id
            JOIN translation_revision tr ON tr.source_hash = mt.source_hash
            LEFT JOIN library_title lt ON lt.id = mi.title_id
            GROUP BY mt.media_id
            ORDER BY last_utc DESC, mt.media_id ASC;
            """;
        using var reader = cmd.ExecuteReader();
        var list = new List<CachedVideo>();
        while (reader.Read())
            list.Add(ReadCachedVideo(reader));
        return list;
    }

    public CacheTotals Totals()
    {
        using var conn = database.OpenConnection();
        int videos;
        using (var countCmd = conn.CreateCommand())
        {
            countCmd.CommandText = """
                SELECT COUNT(DISTINCT mt.media_id)
                FROM media_translation mt
                WHERE EXISTS (SELECT 1 FROM translation_revision tr WHERE tr.source_hash = mt.source_hash);
                """;
            videos = Convert.ToInt32(countCmd.ExecuteScalar());
        }

        long bytes;
        using (var bytesCmd = conn.CreateCommand())
        {
            bytesCmd.CommandText = """
                SELECT COALESCE(SUM(length(CAST(cr.translation AS BLOB)) + length(CAST(cr.glosses AS BLOB))), 0)
                FROM cue_result cr
                JOIN translation_revision tr ON tr.id = cr.revision_id
                WHERE tr.source_hash IN (SELECT DISTINCT source_hash FROM media_translation);
                """;
            bytes = Convert.ToInt64(bytesCmd.ExecuteScalar());
        }

        return new CacheTotals(videos, bytes);
    }

    public CacheDeletionPlan? Plan(string mediaId)
    {
        var all = ListVideos();
        var target = all.FirstOrDefault(v => string.Equals(v.MediaId, mediaId, StringComparison.Ordinal));
        if (target is null)
            return null;

        var shared = all
            .Where(v => string.Equals(v.SourceHash, target.SourceHash, StringComparison.Ordinal) &&
                        !string.Equals(v.MediaId, target.MediaId, StringComparison.Ordinal))
            .ToArray();

        using var conn = database.OpenConnection();
        var keys = ReadGlossaryKeys(conn, null, target.SourceHash);
        var glossaries = new List<GlossaryUse>(keys.Count);
        foreach (var key in keys)
        {
            var otherCount = CountOtherSourcesUsingGlossary(conn, null, key, target.SourceHash);
            glossaries.Add(new GlossaryUse(key, target.SeriesTitle, otherCount));
        }

        return new CacheDeletionPlan(target, shared, glossaries);
    }

    public CacheDeletionResult Delete(string mediaId, bool deleteUnusedGlossaries)
    {
        using var conn = database.OpenConnection();
        using var tx = conn.BeginTransaction();

        string? sourceHash;
        using (var findCmd = conn.CreateCommand())
        {
            findCmd.Transaction = tx;
            findCmd.CommandText = "SELECT source_hash FROM media_translation WHERE media_id = $mediaId;";
            findCmd.Parameters.AddWithValue("$mediaId", mediaId);
            sourceHash = findCmd.ExecuteScalar() as string;
        }

        if (string.IsNullOrEmpty(sourceHash))
        {
            tx.Commit();
            return new CacheDeletionResult(0, 0, 0);
        }

        var deletedRevisionIds = new List<long>();
        using (var revIdsCmd = conn.CreateCommand())
        {
            revIdsCmd.Transaction = tx;
            revIdsCmd.CommandText = "SELECT id FROM translation_revision WHERE source_hash = $sourceHash;";
            revIdsCmd.Parameters.AddWithValue("$sourceHash", sourceHash);
            using var reader = revIdsCmd.ExecuteReader();
            while (reader.Read())
                deletedRevisionIds.Add(reader.GetInt64(0));
        }

        var deletedGlossaries = 0;
        var deletedSeriesKeys = new List<string>();
        if (deleteUnusedGlossaries)
        {
            var keys = ReadGlossaryKeys(conn, tx, sourceHash);
            foreach (var key in keys)
            {
                if (CountOtherSourcesUsingGlossary(conn, tx, key, sourceHash) == 0)
                {
                    using var delCtx = conn.CreateCommand();
                    delCtx.Transaction = tx;
                    delCtx.CommandText = "DELETE FROM series_context WHERE series_key = $key;";
                    delCtx.Parameters.AddWithValue("$key", key);
                    if (delCtx.ExecuteNonQuery() > 0)
                    {
                        deletedGlossaries++;
                        deletedSeriesKeys.Add(key);
                    }

                    using var delTrace = conn.CreateCommand();
                    delTrace.Transaction = tx;
                    delTrace.CommandText = "DELETE FROM request_trace WHERE kind = 'series' AND series_key = $key;";
                    delTrace.Parameters.AddWithValue("$key", key);
                    delTrace.ExecuteNonQuery();
                }
            }
        }

        int deletedRevisions;
        using (var delRev = conn.CreateCommand())
        {
            delRev.Transaction = tx;
            delRev.CommandText = "DELETE FROM translation_revision WHERE source_hash = $sourceHash;";
            delRev.Parameters.AddWithValue("$sourceHash", sourceHash);
            deletedRevisions = delRev.ExecuteNonQuery();
        }

        int deletedVideos;
        using (var delMedia = conn.CreateCommand())
        {
            delMedia.Transaction = tx;
            delMedia.CommandText = "DELETE FROM media_translation WHERE source_hash = $sourceHash;";
            delMedia.Parameters.AddWithValue("$sourceHash", sourceHash);
            deletedVideos = delMedia.ExecuteNonQuery();
        }

        tx.Commit();

        if (traces is not null)
        {
            if (deletedRevisionIds.Count > 0)
                traces.DeleteRevisionFolders(deletedRevisionIds);
            foreach (var key in deletedSeriesKeys)
                traces.DeleteSeriesFolder(key);
        }

        return new CacheDeletionResult(deletedRevisions, deletedVideos, deletedGlossaries);
    }

    private static CachedVideo ReadCachedVideo(SqliteDataReader reader) => new(
        reader.GetString(0),
        reader.GetString(1),
        reader.IsDBNull(2) ? null : reader.GetString(2),
        reader.IsDBNull(3) ? null : reader.GetInt32(3),
        reader.IsDBNull(4) ? null : reader.GetInt32(4),
        reader.GetString(5),
        DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(6)));

    private static List<string> ReadGlossaryKeys(SqliteConnection conn, SqliteTransaction? tx, string sourceHash)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT DISTINCT glossary_series_key
            FROM translation_revision
            WHERE source_hash = $sourceHash AND glossary_series_key IS NOT NULL
            ORDER BY glossary_series_key;
            """;
        cmd.Parameters.AddWithValue("$sourceHash", sourceHash);
        using var reader = cmd.ExecuteReader();
        var keys = new List<string>();
        while (reader.Read())
            keys.Add(reader.GetString(0));
        return keys;
    }

    private static int CountOtherSourcesUsingGlossary(SqliteConnection conn, SqliteTransaction? tx, string seriesKey, string excludeSourceHash)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT COUNT(DISTINCT source_hash)
            FROM translation_revision
            WHERE glossary_series_key = $seriesKey AND source_hash <> $excludeSourceHash;
            """;
        cmd.Parameters.AddWithValue("$seriesKey", seriesKey);
        cmd.Parameters.AddWithValue("$excludeSourceHash", excludeSourceHash);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }
}
