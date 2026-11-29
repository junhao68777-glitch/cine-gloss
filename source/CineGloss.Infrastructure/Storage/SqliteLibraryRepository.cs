using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteLibraryRepository(SqliteDatabase database) : ILibraryRepository
{
    private static readonly JsonSerializerOptions ProbeJsonOptions = new(JsonSerializerDefaults.Web);
    public IReadOnlyList<LibraryRoot> ListRoots()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT r.id, r.path,
                   COUNT(CASE WHEN m.id IS NOT NULL AND m.is_missing = 0 THEN 1 END) AS item_count,
                   r.last_scan_utc
            FROM library_root r
            LEFT JOIN media_item m ON m.root_id = r.id
            GROUP BY r.id, r.path, r.last_scan_utc
            ORDER BY r.id ASC;
            """;
        var roots = new List<LibraryRoot>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            roots.Add(ReadRoot(reader));
        return roots;
    }

    public LibraryRoot AddRoot(string path, DateTimeOffset addedUtc)
    {
        var fullPath = NormalizeRootPath(path);
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);

        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT OR IGNORE INTO library_root (path, added_utc)
                VALUES ($path, $added);
                """;
            insert.Parameters.AddWithValue("$path", fullPath);
            insert.Parameters.AddWithValue("$added", addedUtc.ToUnixTimeMilliseconds());
            insert.ExecuteNonQuery();
        }

        LibraryRoot root;
        using (var select = connection.CreateCommand())
        {
            select.Transaction = transaction;
            select.CommandText = """
                SELECT r.id, r.path,
                       COUNT(CASE WHEN m.id IS NOT NULL AND m.is_missing = 0 THEN 1 END) AS item_count,
                       r.last_scan_utc
                FROM library_root r
                LEFT JOIN media_item m ON m.root_id = r.id
                WHERE r.path = $path
                GROUP BY r.id, r.path, r.last_scan_utc;
                """;
            select.Parameters.AddWithValue("$path", fullPath);
            using var reader = select.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException("The library root was not saved.");
            root = ReadRoot(reader);
        }

        transaction.Commit();
        return root;
    }

    public void RemoveRoot(long rootId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM library_root WHERE id = $id";
        command.Parameters.AddWithValue("$id", rootId);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<IndexedFile> ListFiles(long rootId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, path, size, last_write_utc, identify_version, is_missing
            FROM media_item
            WHERE root_id = $rootId
            ORDER BY path COLLATE NOCASE ASC;
            """;
        command.Parameters.AddWithValue("$rootId", rootId);
        var files = new List<IndexedFile>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            files.Add(new IndexedFile(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt64(2),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3)),
                reader.IsDBNull(4) ? null : reader.GetInt32(4),
                reader.GetInt64(5) != 0));
        }
        return files;
    }

    public ScanApplyResult ApplyScan(long rootId, ScanChanges changes, Func<string, bool> fileExists, DateTimeOffset scannedUtc)
    {
        var scannedMs = scannedUtc.ToUnixTimeMilliseconds();
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);

        var added = 0;
        var updated = 0;
        var relinked = 0;
        var missing = 0;

        foreach (var scanned in changes.Changed)
        {
            var fullPath = Path.GetFullPath(scanned.File.Path);
            var size = scanned.File.Size;
            var lastWriteMs = scanned.File.LastWriteTimeUtc.ToUnixTimeMilliseconds();
            var fileTitle = Path.GetFileNameWithoutExtension(fullPath);

            var existingId = FindMediaIdByPath(connection, transaction, fullPath);
            if (existingId is not null)
            {
                var titleId = UpsertTitle(connection, transaction, existingId, fileTitle, scanned.Identification);
                UpdateMediaItem(connection, transaction, existingId, fullPath, size, lastWriteMs, fileTitle,
                    scanned.Identification, scanned.IdentifyVersion, rootId, titleId);
                updated++;
                continue;
            }

            var relinkId = FindRelinkCandidate(connection, transaction, fullPath, size, lastWriteMs, fileExists);
            if (relinkId is not null)
            {
                var titleId = UpsertTitle(connection, transaction, relinkId, fileTitle, scanned.Identification);
                UpdateMediaItem(connection, transaction, relinkId, fullPath, size, lastWriteMs, fileTitle,
                    scanned.Identification, scanned.IdentifyVersion, rootId, titleId);
                relinked++;
                continue;
            }

            var newId = Guid.NewGuid().ToString("N");
            var newTitleId = UpsertTitle(connection, transaction, newId, fileTitle, scanned.Identification);
            InsertMediaItem(connection, transaction, newId, fullPath, size, lastWriteMs, fileTitle, scannedMs,
                scanned.Identification, scanned.IdentifyVersion, rootId, newTitleId);
            added++;
        }

        foreach (var missingId in changes.MissingMediaIds)
        {
            using var markMissing = connection.CreateCommand();
            markMissing.Transaction = transaction;
            markMissing.CommandText = """
                UPDATE media_item
                SET is_missing = 1
                WHERE id = $id AND root_id = $rootId AND is_missing = 0;
                """;
            markMissing.Parameters.AddWithValue("$id", missingId);
            markMissing.Parameters.AddWithValue("$rootId", rootId);
            if (markMissing.ExecuteNonQuery() > 0)
                missing++;
        }

        using (var cleanup = connection.CreateCommand())
        {
            cleanup.Transaction = transaction;
            cleanup.CommandText = """
                DELETE FROM library_title
                WHERE id NOT IN (SELECT DISTINCT title_id FROM media_item WHERE title_id IS NOT NULL);
                """;
            cleanup.ExecuteNonQuery();
        }

        using (var updateRoot = connection.CreateCommand())
        {
            updateRoot.Transaction = transaction;
            updateRoot.CommandText = "UPDATE library_root SET last_scan_utc = $scanned WHERE id = $rootId;";
            updateRoot.Parameters.AddWithValue("$scanned", scannedMs);
            updateRoot.Parameters.AddWithValue("$rootId", rootId);
            updateRoot.ExecuteNonQuery();
        }

        transaction.Commit();
        return new ScanApplyResult(added, updated, relinked, missing);
    }

    public IReadOnlyList<LibraryTitleSummary> ListTitles(MediaKind kind)
    {
        using var connection = database.OpenConnection();
        var kindText = kind == MediaKind.Tv ? "tv" : "movie";
        var seasonsByTitle = ReadSeasonsByTitle(connection, kindText);
        var framesByTitle = ReadLatestFramesByTitle(connection, kindText);

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.id, t.kind, t.title, t.year, MAX(m.created_utc) AS added_utc, COUNT(m.id) AS file_count
            FROM library_title t
            JOIN media_item m ON m.title_id = t.id
            WHERE t.kind = $kind AND m.root_id IS NOT NULL AND m.is_missing = 0
            GROUP BY t.id, t.kind, t.title, t.year
            ORDER BY added_utc DESC, t.id DESC;
            """;
        command.Parameters.AddWithValue("$kind", kindText);

        var titles = new List<LibraryTitleSummary>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetInt64(0);
            titles.Add(new LibraryTitleSummary(
                id,
                reader.GetString(1) == "tv" ? MediaKind.Tv : MediaKind.Movie,
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetInt32(3),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(4)),
                reader.GetInt32(5),
                seasonsByTitle.TryGetValue(id, out var seasons) ? seasons : [])
            {
                FrameFile = framesByTitle.TryGetValue(id, out var frame) ? frame : null
            });
        }
        return titles;
    }

    public LibraryTitleDetail? GetTitle(long titleId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.id, t.kind, t.title, t.year,
                   m.id, m.path, m.season, m.episode, m.created_utc, m.frame_file, m.probe
            FROM library_title t
            JOIN media_item m ON m.title_id = t.id
            WHERE t.id = $titleId AND m.root_id IS NOT NULL AND m.is_missing = 0
            ORDER BY m.season IS NULL, m.season ASC, m.episode IS NULL, m.episode ASC, m.path COLLATE NOCASE ASC;
            """;
        command.Parameters.AddWithValue("$titleId", titleId);

        var files = new List<LibraryFileEntry>();
        var seasons = new SortedSet<int>();
        long maxCreated = long.MinValue;
        long latestFrameCreated = long.MinValue;
        string? latestFrameFile = null;
        MediaKind kind = MediaKind.Movie;
        string title = "";
        int? year = null;

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (files.Count == 0)
            {
                kind = reader.GetString(1) == "tv" ? MediaKind.Tv : MediaKind.Movie;
                title = reader.GetString(2);
                year = reader.IsDBNull(3) ? null : reader.GetInt32(3);
            }

            var season = reader.IsDBNull(6) ? (int?)null : reader.GetInt32(6);
            var episode = reader.IsDBNull(7) ? (int?)null : reader.GetInt32(7);
            var createdMs = reader.GetInt64(8);
            var frameFile = reader.IsDBNull(9) ? null : reader.GetString(9);
            var probeJson = reader.IsDBNull(10) ? null : reader.GetString(10);

            if (createdMs > maxCreated)
                maxCreated = createdMs;
            if (frameFile is not null && createdMs >= latestFrameCreated)
            {
                latestFrameCreated = createdMs;
                latestFrameFile = frameFile;
            }
            if (season is not null)
                seasons.Add(season.Value);

            files.Add(new LibraryFileEntry(
                reader.GetString(4),
                reader.GetString(5),
                season,
                episode,
                DateTimeOffset.FromUnixTimeMilliseconds(createdMs))
            {
                FrameFile = frameFile,
                Tech = DeserializeTech(probeJson)
            });
        }

        if (files.Count == 0)
            return null;

        var summary = new LibraryTitleSummary(
            titleId,
            kind,
            title,
            year,
            DateTimeOffset.FromUnixTimeMilliseconds(maxCreated),
            files.Count,
            [.. seasons])
        {
            FrameFile = latestFrameFile
        };
        return new LibraryTitleDetail(summary, files);
    }

    public IReadOnlyList<ProbeTarget> ListProbePending(int version, int limit)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.id, m.path
            FROM media_item m
            WHERE m.is_missing = 0
              AND (m.root_id IS NOT NULL OR EXISTS (SELECT 1 FROM watch_history h WHERE h.media_id = m.id))
              AND (m.probe_version IS NULL OR m.probe_version < $version)
            ORDER BY m.created_utc DESC, m.id ASC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$version", version);
        command.Parameters.AddWithValue("$limit", limit);

        var targets = new List<ProbeTarget>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            targets.Add(new ProbeTarget(reader.GetString(0), reader.GetString(1)));
        return targets;
    }

    public void SaveProbe(string mediaId, MediaTechInfo? tech, string? frameFile, int version)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE media_item
            SET probe = $probe,
                frame_file = $frameFile,
                probe_version = $version
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$probe", tech is null ? DBNull.Value : JsonSerializer.Serialize(tech, ProbeJsonOptions));
        command.Parameters.AddWithValue("$frameFile", (object?)frameFile ?? DBNull.Value);
        command.Parameters.AddWithValue("$version", version);
        command.Parameters.AddWithValue("$id", mediaId);
        command.ExecuteNonQuery();
    }

    private static Dictionary<long, string> ReadLatestFramesByTitle(SqliteConnection connection, string kindText)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.id, m.frame_file
            FROM library_title t
            JOIN media_item m ON m.title_id = t.id
            WHERE t.kind = $kind AND m.root_id IS NOT NULL AND m.is_missing = 0 AND m.frame_file IS NOT NULL
            ORDER BY m.created_utc DESC, m.id DESC;
            """;
        command.Parameters.AddWithValue("$kind", kindText);

        var map = new Dictionary<long, string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetInt64(0);
            map.TryAdd(id, reader.GetString(1));
        }
        return map;
    }

    private static MediaTechInfo? DeserializeTech(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<MediaTechInfo>(json, ProbeJsonOptions);

    private static Dictionary<long, IReadOnlyList<int>> ReadSeasonsByTitle(SqliteConnection connection, string kindText)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT t.id, m.season
            FROM library_title t
            JOIN media_item m ON m.title_id = t.id
            WHERE t.kind = $kind AND m.root_id IS NOT NULL AND m.is_missing = 0 AND m.season IS NOT NULL
            ORDER BY t.id ASC, m.season ASC;
            """;
        command.Parameters.AddWithValue("$kind", kindText);

        var map = new Dictionary<long, List<int>>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetInt64(0);
            if (!map.TryGetValue(id, out var list))
            {
                list = [];
                map[id] = list;
            }
            list.Add(reader.GetInt32(1));
        }
        return map.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<int>)pair.Value);
    }

    private static string? FindMediaIdByPath(SqliteConnection connection, SqliteTransaction transaction, string path)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT id FROM media_item WHERE path = $path;";
        command.Parameters.AddWithValue("$path", path);
        return command.ExecuteScalar() as string;
    }

    private static string? FindRelinkCandidate(SqliteConnection connection, SqliteTransaction transaction,
        string fullPath, long size, long lastWriteMs, Func<string, bool> fileExists)
    {
        var fileName = Path.GetFileName(fullPath);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT id, path
            FROM media_item
            WHERE size = $size AND last_write_utc = $lastWrite
            ORDER BY created_utc ASC, id ASC;
            """;
        command.Parameters.AddWithValue("$size", size);
        command.Parameters.AddWithValue("$lastWrite", lastWriteMs);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var candidateId = reader.GetString(0);
            var candidatePath = reader.GetString(1);
            if (string.Equals(Path.GetFileName(candidatePath), fileName, StringComparison.OrdinalIgnoreCase) &&
                !fileExists(candidatePath))
                return candidateId;
        }
        return null;
    }

    private static long UpsertTitle(SqliteConnection connection, SqliteTransaction transaction,
        string mediaId, string fileTitle, MediaIdentification? identification)
    {
        var groupKey = identification?.SeriesKey ?? $"file:{mediaId}";
        var kind = identification?.Kind == MediaKind.Tv ? "tv" : "movie";
        var title = identification?.Title ?? fileTitle;
        var year = identification?.Year;

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO library_title (group_key, kind, title, year)
            VALUES ($groupKey, $kind, $title, $year)
            ON CONFLICT (group_key) DO UPDATE SET
                kind = excluded.kind,
                title = excluded.title,
                year = excluded.year;
            SELECT id FROM library_title WHERE group_key = $groupKey;
            """;
        command.Parameters.AddWithValue("$groupKey", groupKey);
        command.Parameters.AddWithValue("$kind", kind);
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$year", (object?)year ?? DBNull.Value);
        return (long)command.ExecuteScalar()!;
    }

    private static void UpdateMediaItem(SqliteConnection connection, SqliteTransaction transaction,
        string mediaId, string path, long size, long lastWriteMs, string fileTitle,
        MediaIdentification? identification, int identifyVersion, long rootId, long titleId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE media_item
            SET path = $path,
                probe_version = CASE WHEN size != $size OR last_write_utc != $lastWrite THEN NULL ELSE probe_version END,
                frame_file = CASE WHEN size != $size OR last_write_utc != $lastWrite THEN NULL ELSE frame_file END,
                probe = CASE WHEN size != $size OR last_write_utc != $lastWrite THEN NULL ELSE probe END,
                size = $size,
                last_write_utc = $lastWrite,
                title = $fileTitle,
                kind = $kind,
                identified_title = $identifiedTitle,
                year = $year,
                season = $season,
                episode = $episode,
                series_key = $seriesKey,
                identify_version = $identifyVersion,
                root_id = $rootId,
                title_id = $titleId,
                is_missing = 0
            WHERE id = $id;
            """;
        BindMediaParameters(command, mediaId, path, size, lastWriteMs, fileTitle, identification, identifyVersion, rootId, titleId);
        command.ExecuteNonQuery();
    }

    private static void InsertMediaItem(SqliteConnection connection, SqliteTransaction transaction,
        string mediaId, string path, long size, long lastWriteMs, string fileTitle, long createdMs,
        MediaIdentification? identification, int identifyVersion, long rootId, long titleId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO media_item (
                id, path, size, last_write_utc, title, created_utc,
                kind, identified_title, year, season, episode, series_key, identify_version,
                root_id, title_id, is_missing)
            VALUES (
                $id, $path, $size, $lastWrite, $fileTitle, $created,
                $kind, $identifiedTitle, $year, $season, $episode, $seriesKey, $identifyVersion,
                $rootId, $titleId, 0);
            """;
        BindMediaParameters(command, mediaId, path, size, lastWriteMs, fileTitle, identification, identifyVersion, rootId, titleId);
        command.Parameters.AddWithValue("$created", createdMs);
        command.ExecuteNonQuery();
    }

    private static void BindMediaParameters(SqliteCommand command, string mediaId, string path, long size, long lastWriteMs,
        string fileTitle, MediaIdentification? identification, int identifyVersion, long rootId, long titleId)
    {
        command.Parameters.AddWithValue("$id", mediaId);
        command.Parameters.AddWithValue("$path", path);
        command.Parameters.AddWithValue("$size", size);
        command.Parameters.AddWithValue("$lastWrite", lastWriteMs);
        command.Parameters.AddWithValue("$fileTitle", fileTitle);
        command.Parameters.AddWithValue("$kind", identification is null ? DBNull.Value : identification.Kind == MediaKind.Tv ? "tv" : "movie");
        command.Parameters.AddWithValue("$identifiedTitle", (object?)identification?.Title ?? DBNull.Value);
        command.Parameters.AddWithValue("$year", (object?)identification?.Year ?? DBNull.Value);
        command.Parameters.AddWithValue("$season", (object?)identification?.Season ?? DBNull.Value);
        command.Parameters.AddWithValue("$episode", (object?)identification?.Episode ?? DBNull.Value);
        command.Parameters.AddWithValue("$seriesKey", (object?)identification?.SeriesKey ?? DBNull.Value);
        command.Parameters.AddWithValue("$identifyVersion", identifyVersion);
        command.Parameters.AddWithValue("$rootId", rootId);
        command.Parameters.AddWithValue("$titleId", titleId);
    }

    private static LibraryRoot ReadRoot(SqliteDataReader reader) => new(
        reader.GetInt64(0),
        reader.GetString(1),
        reader.GetInt32(2),
        reader.IsDBNull(3) ? null : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3)));

    private static string NormalizeRootPath(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
