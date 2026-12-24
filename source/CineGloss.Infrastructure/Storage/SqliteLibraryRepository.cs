using CineGloss.Core.MediaServers;
using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteLibraryRepository(SqliteDatabase database) : ILibraryRepository
{
    private const string InLibrary = "(m.root_id IS NOT NULL OR m.server_id IS NOT NULL) AND m.is_missing = 0";
    private const string SourceSummary = $"""
        NOT EXISTS (SELECT 1 FROM media_item local
            WHERE local.title_id = t.id AND local.root_id IS NOT NULL AND local.is_missing = 0),
        (SELECT s.name FROM media_item m
            JOIN media_server s ON s.id = m.server_id
            WHERE m.title_id = t.id AND {InLibrary}
            ORDER BY s.id LIMIT 1)
        """;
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
            var fullPath = LocalFilePath.Normalize(scanned.File.Path);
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

            var relinkId = FindRelinkCandidate(connection, transaction, fullPath, scanned.File.DocumentKey, size, lastWriteMs, fileExists);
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
        command.CommandText = $"""
            SELECT t.id, t.kind, COALESCE(t.display_title, t.title) AS display_name, t.year,
                   MAX(m.created_utc) AS added_utc, COUNT(m.id) AS file_count,
                   t.original_title, t.release_date, t.rating, t.poster_file, t.metadata_state,
                   t.runtime_minutes, t.season_count, {SourceSummary}
            FROM library_title t
            JOIN media_item m ON m.title_id = t.id
            WHERE t.kind = $kind AND {InLibrary}
            GROUP BY t.id, t.kind, display_name, t.year, t.original_title, t.release_date, t.rating, t.poster_file, t.metadata_state,
                     t.runtime_minutes, t.season_count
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
                OriginalTitle = reader.IsDBNull(6) ? null : reader.GetString(6),
                ReleaseDate = reader.IsDBNull(7) ? null : reader.GetString(7),
                Rating = reader.IsDBNull(8) ? null : reader.GetDouble(8),
                PosterFile = reader.IsDBNull(9) ? null : reader.GetString(9),
                FrameFile = framesByTitle.TryGetValue(id, out var frame) ? frame : null,
                IsMatched = reader.GetString(10) == "matched",
                RuntimeMinutes = reader.IsDBNull(11) ? null : reader.GetInt32(11),
                SeasonCount = reader.IsDBNull(12) ? null : reader.GetInt32(12),
                IsServerOnly = reader.GetBoolean(13),
                ServerName = reader.IsDBNull(14) ? null : reader.GetString(14)
            });
        }
        return titles;
    }

    public LibraryTitleDetail? GetTitle(long titleId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT t.id, t.kind, COALESCE(t.display_title, t.title), t.year,
                   t.original_title, t.overview, t.rating, t.genres, t.release_date,
                   t.runtime_minutes, t.season_count, t.poster_file, t.backdrop_file,
                   t.tmdb_id, t.metadata_state,
                   m.id, m.path, m.season, m.episode, m.created_utc, m.frame_file, m.probe,
                   e.name, e.overview, e.runtime_minutes,
                   t.logo_file, t.tagline, t.tagline_en, t.certification, t.certification_region, t.vote_count,
                   t.countries, t.directors, t.writers, t.composers, t.creators, t.cast_members,
                   t.preferred_source, t.source, m.server_id, m.is_missing, srv.address, lib.name, srv.name
            FROM library_title t
            JOIN media_item m ON m.title_id = t.id
            LEFT JOIN library_episode_name e ON e.title_id = t.id AND e.season = m.season AND e.episode = m.episode
            LEFT JOIN media_server srv ON srv.id = m.server_id
            LEFT JOIN media_server_library lib ON lib.server_row_id = m.server_id AND lib.library_id = m.server_library_id
            WHERE t.id = $titleId AND (({InLibrary}) OR
                (m.root_id IS NOT NULL AND m.is_missing = 1 AND EXISTS (
                    SELECT 1 FROM media_item server_copy WHERE server_copy.title_id = t.id
                    AND server_copy.server_id IS NOT NULL AND server_copy.is_missing = 0)))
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
        string? originalTitle = null;
        string? overview = null;
        double? rating = null;
        IReadOnlyList<string> genres = [];
        string? releaseDate = null;
        int? runtimeMinutes = null;
        int? seasonCount = null;
        string? posterFile = null;
        string? backdropFile = null;
        int? tmdbId = null;
        bool isMatched = false;
        TitleCredits credits = TitleCredits.Empty;
        string? preferredSource = null;
        bool isServerSource = false;
        var serverNames = new SortedDictionary<long, string>();

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (files.Count == 0)
            {
                kind = reader.GetString(1) == "tv" ? MediaKind.Tv : MediaKind.Movie;
                title = reader.GetString(2);
                year = reader.IsDBNull(3) ? null : reader.GetInt32(3);
                originalTitle = reader.IsDBNull(4) ? null : reader.GetString(4);
                overview = reader.IsDBNull(5) ? null : reader.GetString(5);
                rating = reader.IsDBNull(6) ? null : reader.GetDouble(6);
                genres = DeserializeStringList(reader.IsDBNull(7) ? null : reader.GetString(7));
                releaseDate = reader.IsDBNull(8) ? null : reader.GetString(8);
                runtimeMinutes = reader.IsDBNull(9) ? null : reader.GetInt32(9);
                seasonCount = reader.IsDBNull(10) ? null : reader.GetInt32(10);
                posterFile = reader.IsDBNull(11) ? null : reader.GetString(11);
                backdropFile = reader.IsDBNull(12) ? null : reader.GetString(12);
                tmdbId = reader.IsDBNull(13) ? null : reader.GetInt32(13);
                isMatched = reader.GetString(14) == "matched";
                credits = ReadCredits(reader, 25);
                preferredSource = reader.IsDBNull(37) ? null : reader.GetString(37);
                isServerSource = reader.GetString(38) == "server";
            }

            var season = reader.IsDBNull(17) ? (int?)null : reader.GetInt32(17);
            var episode = reader.IsDBNull(18) ? (int?)null : reader.GetInt32(18);
            var createdMs = reader.GetInt64(19);
            var frameFile = reader.IsDBNull(20) ? null : reader.GetString(20);
            var probeJson = reader.IsDBNull(21) ? null : reader.GetString(21);
            var episodeName = reader.IsDBNull(22) ? null : reader.GetString(22);
            var episodeOverview = reader.IsDBNull(23) ? null : reader.GetString(23);
            int? episodeRuntime = reader.IsDBNull(24) ? null : reader.GetInt32(24);

            var serverId = reader.IsDBNull(39) ? (long?)null : reader.GetInt64(39);
            var isMissing = reader.GetBoolean(40);
            if (serverId is { } rowId && !reader.IsDBNull(43))
                serverNames[rowId] = reader.GetString(43);
            if (!isMissing && createdMs > maxCreated)
                maxCreated = createdMs;
            if (!isMissing && frameFile is not null && createdMs >= latestFrameCreated)
            {
                latestFrameCreated = createdMs;
                latestFrameFile = frameFile;
            }
            if (!isMissing && season is not null)
                seasons.Add(season.Value);

            files.Add(new LibraryFileEntry(
                reader.GetString(15),
                reader.GetString(16),
                season,
                episode,
                DateTimeOffset.FromUnixTimeMilliseconds(createdMs))
            {
                ServerId = serverId,
                IsMissing = isMissing,
                ServerAddress = reader.IsDBNull(41) ? null : reader.GetString(41),
                ServerLibraryName = reader.IsDBNull(42) ? null : reader.GetString(42),
                FrameFile = frameFile,
                Tech = DeserializeTech(probeJson),
                EpisodeName = episodeName,
                EpisodeOverview = episodeOverview,
                EpisodeRuntimeMinutes = episodeRuntime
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
            files.Count(file => !file.IsMissing),
            [.. seasons])
        {
            OriginalTitle = originalTitle,
            ReleaseDate = releaseDate,
            Rating = rating,
            PosterFile = posterFile,
            FrameFile = latestFrameFile,
            IsMatched = isMatched,
            IsServerOnly = files.All(file => file.IsMissing || file.ServerId is not null),
            ServerName = serverNames.Values.FirstOrDefault()
        };
        return new LibraryTitleDetail(summary, files)
        {
            PreferredSource = preferredSource,
            IsServerSource = isServerSource,
            ServerName = serverNames.Count == 1 ? serverNames.Values.Single() : null,
            Overview = overview,
            Genres = genres,
            RuntimeMinutes = runtimeMinutes,
            SeasonCount = seasonCount,
            BackdropFile = backdropFile,
            TmdbId = tmdbId,
            LogoFile = credits.LogoFile,
            Tagline = credits.Tagline,
            TaglineEn = credits.TaglineEn,
            Certification = credits.Certification,
            CertificationRegion = credits.CertificationRegion,
            VoteCount = credits.VoteCount,
            Countries = credits.Countries,
            Directors = credits.Directors,
            Writers = credits.Writers,
            Composers = credits.Composers,
            Creators = credits.Creators,
            Cast = credits.Cast
        };
    }

    /// <summary>The TMDB extras read with a title (logo, tagline, certification, crew, cast).</summary>
    private sealed record TitleCredits(
        string? LogoFile, string? Tagline, string? TaglineEn, string? Certification, string? CertificationRegion, int? VoteCount,
        IReadOnlyList<string> Countries, IReadOnlyList<string> Directors, IReadOnlyList<string> Writers,
        IReadOnlyList<string> Composers, IReadOnlyList<string> Creators, IReadOnlyList<CastMember> Cast)
    {
        public static readonly TitleCredits Empty = new(null, null, null, null, null, null, [], [], [], [], [], []);
    }

    private static TitleCredits ReadCredits(SqliteDataReader reader, int start)
    {
        string? Text(int offset) => reader.IsDBNull(start + offset) ? null : reader.GetString(start + offset);
        return new TitleCredits(
            Text(0), Text(1), Text(2), Text(3), Text(4),
            reader.IsDBNull(start + 5) ? null : reader.GetInt32(start + 5),
            DeserializeStringList(Text(6)), DeserializeStringList(Text(7)), DeserializeStringList(Text(8)),
            DeserializeStringList(Text(9)), DeserializeStringList(Text(10)), DeserializeCast(Text(11)));
    }

    private static IReadOnlyList<CastMember> DeserializeCast(string? json) =>
        string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<CastMember[]>(json, ProbeJsonOptions) ?? [];

    public IReadOnlyList<MetadataTarget> ListMetadataPending(bool includeFailed)
    {
        using var connection = database.OpenConnection();
        var seasonsByTitle = ReadAllSeasonsByTitle(connection);
        using var command = connection.CreateCommand();
        var states = includeFailed ? "'pending', 'failed'" : "'pending'";
        command.CommandText = $"""
            SELECT DISTINCT t.id, t.kind, t.title, t.year, t.metadata_state, t.tmdb_id, t.is_manual
            FROM library_title t
            JOIN media_item m ON m.title_id = t.id
            WHERE {InLibrary} AND t.source = 'local'
              AND (t.metadata_state IN ({states})
                   OR (t.metadata_state = 'matched' AND t.tmdb_id IS NOT NULL AND t.metadata_version < $version))
            ORDER BY t.id ASC;
            """;
        command.Parameters.AddWithValue("$version", MetadataVersion.Current);

        var targets = new List<MetadataTarget>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetInt64(0);
            targets.Add(new MetadataTarget(
                id,
                reader.GetString(1) == "tv" ? MediaKind.Tv : MediaKind.Movie,
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetInt32(3),
                seasonsByTitle.TryGetValue(id, out var seasons) ? seasons : [])
            {
                TmdbId = reader.GetString(4) == "matched" && !reader.IsDBNull(5) ? reader.GetInt32(5) : null,
                IsManual = reader.GetInt64(6) != 0
            });
        }
        return targets;
    }

    public void SaveMetadata(long titleId, MediaMetadata metadata, IReadOnlyList<EpisodeName> episodes,
        MetadataImages images, bool isManual, DateTimeOffset utc)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(images);
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);

        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE library_title
                SET metadata_state = 'matched',
                    metadata_utc = $utc,
                    tmdb_id = $tmdbId,
                    is_manual = $isManual,
                    display_title = $displayTitle,
                    original_title = $originalTitle,
                    overview = $overview,
                    rating = $rating,
                    genres = $genres,
                    release_date = $releaseDate,
                    runtime_minutes = $runtimeMinutes,
                    season_count = $seasonCount,
                    poster_file = $posterFile,
                    backdrop_file = $backdropFile,
                    characters = $characters,
                    metadata_version = $version,
                    logo_file = $logoFile,
                    tagline = $tagline,
                    tagline_en = $taglineEn,
                    certification = $certification,
                    certification_region = $certificationRegion,
                    vote_count = $voteCount,
                    countries = $countries,
                    directors = $directors,
                    writers = $writers,
                    composers = $composers,
                    creators = $creators,
                    cast_members = $cast
                WHERE id = $titleId AND source = 'local';
                """;
            update.Parameters.AddWithValue("$utc", utc.ToUnixTimeMilliseconds());
            update.Parameters.AddWithValue("$tmdbId", metadata.TmdbId);
            update.Parameters.AddWithValue("$isManual", isManual ? 1 : 0);
            update.Parameters.AddWithValue("$displayTitle", metadata.Title);
            update.Parameters.AddWithValue("$originalTitle", (object?)metadata.OriginalTitle ?? DBNull.Value);
            update.Parameters.AddWithValue("$overview", (object?)metadata.Overview ?? DBNull.Value);
            update.Parameters.AddWithValue("$rating", (object?)metadata.Rating ?? DBNull.Value);
            update.Parameters.AddWithValue("$genres", JsonSerializer.Serialize(metadata.Genres, ProbeJsonOptions));
            update.Parameters.AddWithValue("$releaseDate", (object?)metadata.ReleaseDate ?? DBNull.Value);
            update.Parameters.AddWithValue("$runtimeMinutes", (object?)metadata.RuntimeMinutes ?? DBNull.Value);
            update.Parameters.AddWithValue("$seasonCount", (object?)metadata.SeasonCount ?? DBNull.Value);
            update.Parameters.AddWithValue("$posterFile", (object?)images.Poster ?? DBNull.Value);
            update.Parameters.AddWithValue("$backdropFile", (object?)images.Backdrop ?? DBNull.Value);
            update.Parameters.AddWithValue("$version", MetadataVersion.Current);
            update.Parameters.AddWithValue("$logoFile", (object?)images.Logo ?? DBNull.Value);
            update.Parameters.AddWithValue("$tagline", (object?)metadata.Tagline ?? DBNull.Value);
            update.Parameters.AddWithValue("$taglineEn", (object?)metadata.TaglineEn ?? DBNull.Value);
            update.Parameters.AddWithValue("$certification", (object?)metadata.Certification ?? DBNull.Value);
            update.Parameters.AddWithValue("$certificationRegion", (object?)metadata.CertificationRegion ?? DBNull.Value);
            update.Parameters.AddWithValue("$voteCount", (object?)metadata.VoteCount ?? DBNull.Value);
            update.Parameters.AddWithValue("$countries", JsonSerializer.Serialize(metadata.Countries, ProbeJsonOptions));
            update.Parameters.AddWithValue("$directors", JsonSerializer.Serialize(metadata.Directors, ProbeJsonOptions));
            update.Parameters.AddWithValue("$writers", JsonSerializer.Serialize(metadata.Writers, ProbeJsonOptions));
            update.Parameters.AddWithValue("$composers", JsonSerializer.Serialize(metadata.Composers, ProbeJsonOptions));
            update.Parameters.AddWithValue("$creators", JsonSerializer.Serialize(metadata.Creators, ProbeJsonOptions));
            update.Parameters.AddWithValue("$cast", JsonSerializer.Serialize(metadata.Cast, ProbeJsonOptions));
            update.Parameters.AddWithValue("$characters", JsonSerializer.Serialize(metadata.Characters, ProbeJsonOptions));
            update.Parameters.AddWithValue("$titleId", titleId);
            if (update.ExecuteNonQuery() == 0)
                return;
        }

        using (var clearEpisodes = connection.CreateCommand())
        {
            clearEpisodes.Transaction = transaction;
            clearEpisodes.CommandText = "DELETE FROM library_episode_name WHERE title_id = $titleId;";
            clearEpisodes.Parameters.AddWithValue("$titleId", titleId);
            clearEpisodes.ExecuteNonQuery();
        }

        if (episodes.Count > 0)
        {
            using var insertEp = connection.CreateCommand();
            insertEp.Transaction = transaction;
            insertEp.CommandText = """
                INSERT OR REPLACE INTO library_episode_name (title_id, season, episode, name, overview, runtime_minutes)
                VALUES ($titleId, $season, $episode, $name, $overview, $runtime);
                """;
            var pTitle = insertEp.Parameters.Add("$titleId", SqliteType.Integer);
            var pSeason = insertEp.Parameters.Add("$season", SqliteType.Integer);
            var pEpisode = insertEp.Parameters.Add("$episode", SqliteType.Integer);
            var pName = insertEp.Parameters.Add("$name", SqliteType.Text);
            var pOverview = insertEp.Parameters.Add("$overview", SqliteType.Text);
            var pRuntime = insertEp.Parameters.Add("$runtime", SqliteType.Integer);
            pTitle.Value = titleId;

            foreach (var ep in episodes)
            {
                pSeason.Value = ep.Season;
                pEpisode.Value = ep.Episode;
                pName.Value = ep.Name;
                pOverview.Value = (object?)ep.Overview ?? DBNull.Value;
                pRuntime.Value = (object?)ep.RuntimeMinutes ?? DBNull.Value;
                insertEp.ExecuteNonQuery();
            }
        }

        AbsorbServerTitles(connection, transaction, titleId, metadata.TmdbId);
        transaction.Commit();
    }

    public void SetPreferredSource(long titleId, string? source)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE library_title SET preferred_source = $source WHERE id = $id;";
        command.Parameters.AddWithValue("$source", (object?)source ?? DBNull.Value);
        command.Parameters.AddWithValue("$id", titleId);
        command.ExecuteNonQuery();
    }

    private static void AbsorbServerTitles(SqliteConnection connection, SqliteTransaction transaction, long localId, int tmdbId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT id FROM library_title WHERE source = 'server' AND tmdb_id = $tmdb
                AND kind = (SELECT kind FROM library_title WHERE id = $local);
            """;
        command.Parameters.AddWithValue("$local", localId);
        command.Parameters.AddWithValue("$tmdb", tmdbId);
        var candidates = new List<TitleCandidate>();
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                candidates.Add(new(reader.GetInt64(0), true));
        }

        command.CommandText = """
            UPDATE library_title SET preferred_source = COALESCE(preferred_source,
                (SELECT preferred_source FROM library_title WHERE id = $server)) WHERE id = $local;
            UPDATE media_item SET title_id = $local WHERE title_id = $server;
            DELETE FROM library_title WHERE id = $server;
            """;
        var server = command.Parameters.Add("$server", SqliteType.Integer);
        foreach (var serverId in TitleMergePlanner.TitlesToAbsorb(localId, candidates))
        {
            server.Value = serverId;
            command.ExecuteNonQuery();
        }
    }

    public void SetMetadataState(long titleId, MetadataState state, DateTimeOffset utc)
    {
        var stateText = state switch
        {
            MetadataState.Pending => "pending",
            MetadataState.Matched => "matched",
            MetadataState.Unmatched => "unmatched",
            MetadataState.Failed => "failed",
            _ => throw new ArgumentOutOfRangeException(nameof(state))
        };
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE library_title SET metadata_state = $state, metadata_utc = $utc WHERE id = $id;";
        command.Parameters.AddWithValue("$state", stateText);
        command.Parameters.AddWithValue("$utc", utc.ToUnixTimeMilliseconds());
        command.Parameters.AddWithValue("$id", titleId);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<LibraryTitleSummary> Search(string text, int limit)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed) || limit <= 0)
            return [];

        var escaped = trimmed
            .Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
        var pattern = $"%{escaped}%";
        var prefix = $"{escaped}%";

        using var connection = database.OpenConnection();
        var seasonsByTitle = ReadAllSeasonsByTitle(connection);
        var framesByTitle = ReadAllLatestFramesByTitle(connection);

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT t.id, t.kind, COALESCE(t.display_title, t.title) AS display_name, t.year,
                   MAX(m.created_utc) AS added_utc, COUNT(m.id) AS file_count,
                   t.original_title, t.release_date, t.rating, t.poster_file, t.metadata_state,
                   CASE
                       WHEN COALESCE(t.display_title, t.title) LIKE $prefix ESCAPE '\'
                         OR t.title LIKE $prefix ESCAPE '\'
                       THEN 0 ELSE 1
                   END AS rank_group, {SourceSummary}
            FROM library_title t
            JOIN media_item m ON m.title_id = t.id
            WHERE {InLibrary}
              AND (
                  COALESCE(t.display_title, t.title) LIKE $pattern ESCAPE '\'
                  OR t.title LIKE $pattern ESCAPE '\'
                  OR t.original_title LIKE $pattern ESCAPE '\'
                  OR m.title LIKE $pattern ESCAPE '\'
              )
            GROUP BY t.id, t.kind, display_name, t.year, t.original_title, t.release_date, t.rating, t.poster_file, t.metadata_state
            ORDER BY rank_group ASC, added_utc DESC, t.id DESC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$pattern", pattern);
        command.Parameters.AddWithValue("$prefix", prefix);
        command.Parameters.AddWithValue("$limit", limit);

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
                OriginalTitle = reader.IsDBNull(6) ? null : reader.GetString(6),
                ReleaseDate = reader.IsDBNull(7) ? null : reader.GetString(7),
                Rating = reader.IsDBNull(8) ? null : reader.GetDouble(8),
                PosterFile = reader.IsDBNull(9) ? null : reader.GetString(9),
                FrameFile = framesByTitle.TryGetValue(id, out var frame) ? frame : null,
                IsMatched = reader.GetString(10) == "matched",
                IsServerOnly = reader.GetBoolean(12),
                ServerName = reader.IsDBNull(13) ? null : reader.GetString(13)
            });
        }
        return titles;
    }

    private static Dictionary<long, string> ReadAllLatestFramesByTitle(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT m.title_id, m.frame_file
            FROM media_item m
            WHERE m.title_id IS NOT NULL AND {InLibrary} AND m.frame_file IS NOT NULL
            ORDER BY m.created_utc DESC, m.id DESC;
            """;
        var map = new Dictionary<long, string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            map.TryAdd(reader.GetInt64(0), reader.GetString(1));
        return map;
    }

    private static Dictionary<long, IReadOnlyList<int>> ReadAllSeasonsByTitle(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT DISTINCT m.title_id, m.season
            FROM media_item m
            WHERE m.title_id IS NOT NULL AND {InLibrary} AND m.season IS NOT NULL
            ORDER BY m.title_id ASC, m.season ASC;
            """;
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

    private static IReadOnlyList<string> DeserializeStringList(string? json) =>
        string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<string[]>(json, ProbeJsonOptions) ?? [];

    public IReadOnlyList<ProbeTarget> ListProbePending(int version, int limit)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.id, m.path
            FROM media_item m
            WHERE m.is_missing = 0 AND m.server_id IS NULL
              AND (m.root_id IS NOT NULL OR (m.server_item_id IS NULL
                   AND EXISTS (SELECT 1 FROM watch_history h WHERE h.media_id = m.id)))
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
        command.CommandText = $"""
            SELECT t.id, m.frame_file
            FROM library_title t
            JOIN media_item m ON m.title_id = t.id
            WHERE t.kind = $kind AND {InLibrary} AND m.frame_file IS NOT NULL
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
        command.CommandText = $"""
            SELECT DISTINCT t.id, m.season
            FROM library_title t
            JOIN media_item m ON m.title_id = t.id
            WHERE t.kind = $kind AND {InLibrary} AND m.season IS NOT NULL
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
        string fullPath, string? documentKey, long size, long lastWriteMs, Func<string, bool> fileExists)
    {
        var fileName = Path.GetFileName(fullPath);

        if (LocalFilePath.TryParse(fullPath, out _, out _))
        {
            if (!string.IsNullOrEmpty(documentKey))
            {
                using var byDoc = connection.CreateCommand();
                byDoc.Transaction = transaction;
                byDoc.CommandText = """
                    SELECT m.id
                    FROM media_item m
                    JOIN local_grant g ON g.kind = 'file'
                        AND g.document_key = $docKey
                        AND m.path LIKE ('cinegloss-local://' || g.id || '/%')
                    WHERE m.server_item_id IS NULL
                    ORDER BY m.created_utc ASC, m.id ASC
                    LIMIT 1;
                    """;
                byDoc.Parameters.AddWithValue("$docKey", documentKey);
                if (byDoc.ExecuteScalar() is string matchedByDoc)
                    return matchedByDoc;
            }

            var targetSecond = lastWriteMs / 1000;
            using var byMeta = connection.CreateCommand();
            byMeta.Transaction = transaction;
            byMeta.CommandText = """
                SELECT m.id, m.path
                FROM media_item m
                WHERE m.size = $size
                  AND (m.last_write_utc / 1000) = $second
                  AND m.server_item_id IS NULL
                  AND m.path LIKE 'cinegloss-local://%'
                ORDER BY m.created_utc ASC, m.id ASC;
                """;
            byMeta.Parameters.AddWithValue("$size", size);
            byMeta.Parameters.AddWithValue("$second", targetSecond);
            var candidates = new List<(string Id, string Path)>();
            using (var reader = byMeta.ExecuteReader())
            {
                while (reader.Read())
                {
                    var candidatePath = reader.GetString(1);
                    if (string.Equals(Path.GetFileName(candidatePath), fileName, StringComparison.OrdinalIgnoreCase))
                        candidates.Add((reader.GetString(0), candidatePath));
                }
            }

            foreach (var (candidateId, candidatePath) in candidates)
            {
                if (IsSingleFileGrant(connection, transaction, candidatePath) || !fileExists(candidatePath))
                    return candidateId;
            }
            return null;
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT id, path
            FROM media_item
            WHERE size = $size AND last_write_utc = $lastWrite AND server_item_id IS NULL
            ORDER BY created_utc ASC, id ASC;
            """;
        command.Parameters.AddWithValue("$size", size);
        command.Parameters.AddWithValue("$lastWrite", lastWriteMs);
        using var fallbackReader = command.ExecuteReader();
        while (fallbackReader.Read())
        {
            var candidateId = fallbackReader.GetString(0);
            var candidatePath = fallbackReader.GetString(1);
            if (string.Equals(Path.GetFileName(candidatePath), fileName, StringComparison.OrdinalIgnoreCase) &&
                !fileExists(candidatePath))
                return candidateId;
        }
        return null;
    }

    private static bool IsSingleFileGrant(SqliteConnection connection, SqliteTransaction transaction, string path)
    {
        if (!LocalFilePath.TryParse(path, out var grantId, out _))
            return false;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT kind FROM local_grant WHERE id = $id;";
        command.Parameters.AddWithValue("$id", grantId);
        return string.Equals(command.ExecuteScalar() as string, "file", StringComparison.Ordinal);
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
        LocalFilePath.TryParse(path, out _, out _)
            ? path.TrimEnd('/')
            : Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
