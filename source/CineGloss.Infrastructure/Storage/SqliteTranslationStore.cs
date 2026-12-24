using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Cache;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteTranslationStore(SqliteDatabase database, IAppLog? log = null) : ITranslationStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public TranslationRevision? Find(string cacheKey, RevisionState state)
    {
        try
        {
            using var conn = database.OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT id, source_hash, profile_fingerprint, cache_key, glossary_series_key, glossary_revision, state, cue_count, created_utc,
                       reference_fingerprint, reference_track_label
                FROM translation_revision
                WHERE cache_key = $cacheKey AND state = $state
                ORDER BY id DESC
                LIMIT 1;
                """;
            cmd.Parameters.AddWithValue("$cacheKey", cacheKey);
            cmd.Parameters.AddWithValue("$state", StateToString(state));
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? ReadRevision(reader) : null;
        }
        catch (SqliteException ex)
        {
            LogSqliteError(nameof(Find), ex);
            throw;
        }
    }

    public TranslationRevision? LatestReadyForSource(string sourceHash, string excludeCacheKey)
    {
        using var conn = database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, source_hash, profile_fingerprint, cache_key, glossary_series_key, glossary_revision, state, cue_count, created_utc,
                   reference_fingerprint, reference_track_label
            FROM translation_revision
            WHERE source_hash = $sourceHash AND state = 'ready' AND cache_key <> $excludeKey
            ORDER BY completed_utc DESC, id DESC
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$sourceHash", sourceHash);
        cmd.Parameters.AddWithValue("$excludeKey", excludeCacheKey);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadRevision(reader) : null;
    }

    public TranslationRevision CreateBuilding(
        string sourceHash,
        string fingerprint,
        string cacheKey,
        GlossaryLock? glossary,
        int cueCount,
        DateTimeOffset now,
        RevisionReference? reference)
    {
        using var conn = database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO translation_revision
                (source_hash, profile_fingerprint, cache_key, glossary_series_key, glossary_revision, state, cue_count, created_utc,
                 reference_fingerprint, reference_track_label)
            VALUES ($sourceHash, $fp, $cacheKey, $seriesKey, $glossRev, 'building', $cueCount, $createdUtc, $referenceFp, $referenceLabel);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$sourceHash", sourceHash);
        cmd.Parameters.AddWithValue("$fp", fingerprint);
        cmd.Parameters.AddWithValue("$cacheKey", cacheKey);
        cmd.Parameters.AddWithValue("$seriesKey", (object?)glossary?.SeriesKey ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$glossRev", glossary is not null ? glossary.Revision : DBNull.Value);
        cmd.Parameters.AddWithValue("$cueCount", cueCount);
        cmd.Parameters.AddWithValue("$createdUtc", now.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$referenceFp", reference?.Fingerprint ?? "");
        cmd.Parameters.AddWithValue("$referenceLabel", reference?.TrackLabel ?? "");
        var id = Convert.ToInt64(cmd.ExecuteScalar());
        return new TranslationRevision(id, sourceHash, fingerprint, cacheKey, glossary, RevisionState.Building, cueCount, now)
        {
            Reference = reference,
        };
    }

    public void SaveResults(long revisionId, IReadOnlyList<CueResult> results)
    {
        if (results.Count == 0)
            return;

        try
        {
            using var conn = database.OpenConnection();
            using var tx = conn.BeginTransaction();
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO cue_result(revision_id, cue_index, translation, glosses, source)
                VALUES ($revId, $cueIndex, $translation, $glosses, $source)
                ON CONFLICT(revision_id, cue_index) DO UPDATE SET
                    translation = excluded.translation,
                    glosses = excluded.glosses,
                    source = excluded.source;
                """;
            var pRev = cmd.Parameters.Add("$revId", SqliteType.Integer);
            var pIdx = cmd.Parameters.Add("$cueIndex", SqliteType.Integer);
            var pTrans = cmd.Parameters.Add("$translation", SqliteType.Text);
            var pGloss = cmd.Parameters.Add("$glosses", SqliteType.Text);
            var pSource = cmd.Parameters.Add("$source", SqliteType.Text);

            pRev.Value = revisionId;
            foreach (var item in results)
            {
                pIdx.Value = item.CueIndex;
                pTrans.Value = item.Translation;
                pGloss.Value = SerializeGlosses(item.Glosses);
                pSource.Value = item.Source switch { CueSource.Official => "official", CueSource.Own => "own", _ => "" };
                cmd.ExecuteNonQuery();
            }

            tx.Commit();
        }
        catch (SqliteException ex)
        {
            LogSqliteError(nameof(SaveResults), ex);
            throw;
        }
    }

    private void LogSqliteError(string method, SqliteException ex) =>
        log?.Write("translation.sqlite_error",
            FormattableString.Invariant($"method={method} code={ex.SqliteErrorCode} extended={ex.SqliteExtendedErrorCode}"));

    public IReadOnlyDictionary<int, CueResult> LoadResults(long revisionId)
    {
        using var conn = database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT cue_index, translation, glosses, source
            FROM cue_result
            WHERE revision_id = $revId
            ORDER BY cue_index;
            """;
        cmd.Parameters.AddWithValue("$revId", revisionId);
        using var reader = cmd.ExecuteReader();
        var dict = new Dictionary<int, CueResult>();
        while (reader.Read())
        {
            var idx = reader.GetInt32(0);
            var translation = reader.GetString(1);
            var glosses = DeserializeGlosses(reader.GetString(2));
            var source = reader.GetString(3) switch { "official" => CueSource.Official, "own" => CueSource.Own, _ => CueSource.Unmarked };
            dict[idx] = new CueResult(idx, translation, glosses) { Source = source };
        }
        return dict;
    }

    public int CountResults(long revisionId)
    {
        using var conn = database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM cue_result WHERE revision_id = $revId;";
        cmd.Parameters.AddWithValue("$revId", revisionId);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public void Promote(long revisionId)
    {
        try
        {
            using var conn = database.OpenConnection();
            using var tx = conn.BeginTransaction();

            string cacheKey;
            using (var findCmd = conn.CreateCommand())
            {
                findCmd.Transaction = tx;
                findCmd.CommandText = "SELECT cache_key FROM translation_revision WHERE id = $id;";
                findCmd.Parameters.AddWithValue("$id", revisionId);
                cacheKey = findCmd.ExecuteScalar() as string
                    ?? throw new InvalidOperationException($"Revision {revisionId} not found.");
            }

            using (var supersedeCmd = conn.CreateCommand())
            {
                supersedeCmd.Transaction = tx;
                supersedeCmd.CommandText = """
                    UPDATE translation_revision
                    SET state = 'superseded'
                    WHERE cache_key = $cacheKey AND state = 'ready' AND id <> $id;
                    """;
                supersedeCmd.Parameters.AddWithValue("$cacheKey", cacheKey);
                supersedeCmd.Parameters.AddWithValue("$id", revisionId);
                supersedeCmd.ExecuteNonQuery();
            }

            using (var promoteCmd = conn.CreateCommand())
            {
                promoteCmd.Transaction = tx;
                promoteCmd.CommandText = """
                    UPDATE translation_revision
                    SET state = 'ready', completed_utc = $now
                    WHERE id = $id;
                    """;
                promoteCmd.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                promoteCmd.Parameters.AddWithValue("$id", revisionId);
                promoteCmd.ExecuteNonQuery();
            }

            tx.Commit();
        }
        catch (SqliteException ex)
        {
            LogSqliteError(nameof(Promote), ex);
            throw;
        }
    }

    public void LinkMedia(TrackLink link)
    {
        using var conn = database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO media_translation(media_id, track_id, source_hash, track_label, linked_utc, reference_fingerprint)
            VALUES($mediaId, $trackId, $sourceHash, $trackLabel, $linkedUtc, $referenceFp)
            ON CONFLICT(media_id, track_id) DO UPDATE SET
                source_hash = excluded.source_hash, track_label = excluded.track_label, linked_utc = excluded.linked_utc,
                reference_fingerprint = excluded.reference_fingerprint;
            """;
        cmd.Parameters.AddWithValue("$mediaId", link.MediaId);
        cmd.Parameters.AddWithValue("$trackId", link.TrackId);
        cmd.Parameters.AddWithValue("$sourceHash", link.SourceHash);
        cmd.Parameters.AddWithValue("$trackLabel", link.TrackLabel);
        cmd.Parameters.AddWithValue("$linkedUtc", link.LinkedUtc.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$referenceFp", link.ReferenceFingerprint);
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<TrackLink> LinkedTracks(string mediaId)
    {
        using var conn = database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT track_id, track_label, source_hash, linked_utc, reference_fingerprint
            FROM media_translation WHERE media_id = $mediaId
            ORDER BY linked_utc DESC, track_id;
            """;
        cmd.Parameters.AddWithValue("$mediaId", mediaId);
        using var reader = cmd.ExecuteReader();
        var links = new List<TrackLink>();
        while (reader.Read())
        {
            links.Add(new TrackLink(mediaId, reader.GetString(0), reader.GetString(1), reader.GetString(2),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3)))
            {
                ReferenceFingerprint = reader.GetString(4),
            });
        }
        return links;
    }

    private static TranslationRevision ReadRevision(SqliteDataReader reader)
    {
        var id = reader.GetInt64(0);
        var sourceHash = reader.GetString(1);
        var fp = reader.GetString(2);
        var cacheKey = reader.GetString(3);
        GlossaryLock? glossary = !reader.IsDBNull(4) && !reader.IsDBNull(5)
            ? new GlossaryLock(reader.GetString(4), reader.GetInt32(5))
            : null;
        var state = StringToState(reader.GetString(6));
        var cueCount = reader.GetInt32(7);
        var created = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(8));
        var referenceFingerprint = reader.GetString(9);
        return new TranslationRevision(id, sourceHash, fp, cacheKey, glossary, state, cueCount, created)
        {
            Reference = referenceFingerprint.Length == 0 ? null : new RevisionReference(referenceFingerprint, reader.GetString(10)),
        };
    }

    private static string StateToString(RevisionState state) => state switch
    {
        RevisionState.Building => "building",
        RevisionState.Ready => "ready",
        RevisionState.Superseded => "superseded",
        _ => throw new ArgumentOutOfRangeException(nameof(state))
    };

    private static RevisionState StringToState(string state) => state switch
    {
        "building" => RevisionState.Building,
        "ready" => RevisionState.Ready,
        "superseded" => RevisionState.Superseded,
        _ => throw new InvalidOperationException($"Unknown revision state: {state}")
    };

    private static string SerializeGlosses(IReadOnlyList<Gloss> glosses)
    {
        if (glosses.Count == 0)
            return "[]";
        var dto = new GlossDto[glosses.Count];
        for (var i = 0; i < glosses.Count; i++)
            dto[i] = new GlossDto(glosses[i].Term, glosses[i].Meaning);
        return JsonSerializer.Serialize(dto, JsonOptions);
    }

    private static IReadOnlyList<Gloss> DeserializeGlosses(string json)
    {
        var dto = JsonSerializer.Deserialize<GlossDto[]>(json, JsonOptions);
        if (dto is null || dto.Length == 0)
            return [];
        var list = new Gloss[dto.Length];
        for (var i = 0; i < dto.Length; i++)
            list[i] = new Gloss(dto[i].T, dto[i].M);
        return list;
    }

    private sealed record GlossDto(
        [property: JsonPropertyName("t")] string T,
        [property: JsonPropertyName("m")] string M);
}
