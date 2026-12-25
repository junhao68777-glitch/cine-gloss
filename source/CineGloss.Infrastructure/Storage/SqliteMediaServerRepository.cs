using System.Globalization;
using System.Text.Json;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.MediaServers;
using CineGloss.Core.Playback;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteMediaServerRepository(SqliteDatabase database) : IMediaServerRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const string ServerColumns = """
        SELECT id, kind, server_id, name, address, user_id, user_name, added_utc, last_sync_utc, state, state_utc,
            (SELECT COUNT(*) FROM media_item WHERE server_id = s.id AND is_missing = 0),
            (SELECT COUNT(*) FROM media_server_library WHERE server_row_id = s.id AND is_selected = 1)
        FROM media_server s
        """;

    public IReadOnlyList<MediaServerInfo> List()
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, null, ServerColumns + " ORDER BY id");
        return ReadRows(command, ReadServer);
    }

    public MediaServerInfo? Find(long id)
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, null, ServerColumns + " WHERE id = $id", ("$id", id));
        return ReadRows(command, ReadServer).SingleOrDefault();
    }

    public MediaServerInfo Upsert(ServerSession session, DateTimeOffset utc)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);
        var endpoint = session.Endpoint;
        using var command = Command(connection, transaction, """
            INSERT INTO media_server (kind, server_id, name, address, user_id, user_name, added_utc, state_utc)
            VALUES ($kind, $server, $name, $address, $user, $userName, $utc, $utc)
            ON CONFLICT(server_id) DO UPDATE SET kind = excluded.kind, name = excluded.name, address = excluded.address,
                user_id = excluded.user_id, user_name = excluded.user_name, state = 'online', state_utc = excluded.state_utc;
            """, ("$kind", endpoint.Kind == ServerKind.Jellyfin ? "jellyfin" : "emby"), ("$server", endpoint.ServerId),
            ("$name", endpoint.Name), ("$address", endpoint.Address), ("$user", session.UserId),
            ("$userName", session.UserName), ("$utc", utc.ToUnixTimeMilliseconds()));
        command.ExecuteNonQuery();
        using var lookup = Command(connection, transaction, ServerColumns + " WHERE server_id = $server", ("$server", endpoint.ServerId));
        var result = ReadRows(lookup, ReadServer).Single();
        transaction.Commit();
        return result;
    }

    public void Remove(long id)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = Command(connection, transaction, """
            DELETE FROM watch_history WHERE media_id IN (SELECT id FROM media_item WHERE server_id = $id);
            UPDATE media_item SET is_missing = 1 WHERE server_id = $id;
            DELETE FROM media_server WHERE id = $id;
            """, ("$id", id));
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public IReadOnlyList<ServerLibrary> ListLibraries(long serverRowId)
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, null, """
            SELECT library_id, name, kind, item_count, is_selected FROM media_server_library
            WHERE server_row_id = $id ORDER BY name COLLATE NOCASE, library_id;
            """, ("$id", serverRowId));
        return ReadRows(command, r => new ServerLibrary(r.GetString(0), r.GetString(1),
            r.GetString(2) == "tv" ? MediaKind.Tv : MediaKind.Movie, r.GetInt32(3), r.GetBoolean(4)));
    }

    public void SaveLibraries(long serverRowId, IReadOnlyList<ServerLibrary> libraries)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var clear = Command(connection, transaction, "DELETE FROM media_server_library WHERE server_row_id = $id", ("$id", serverRowId));
        clear.ExecuteNonQuery();
        foreach (var library in libraries)
        {
            using var insert = Command(connection, transaction, """
                INSERT INTO media_server_library (server_row_id, library_id, name, kind, item_count, is_selected)
                VALUES ($server, $library, $name, $kind, $count, $selected);
                """, ("$server", serverRowId), ("$library", library.Id), ("$name", library.Name),
                ("$kind", KindText(library.Kind)), ("$count", library.ItemCount), ("$selected", library.IsSelected));
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public void SetState(long serverRowId, ServerState state, DateTimeOffset utc) => Execute("""
        UPDATE media_server SET state = $state, state_utc = $utc WHERE id = $id;
        """, ("$state", state.ToString().ToLowerInvariant()), ("$utc", utc.ToUnixTimeMilliseconds()), ("$id", serverRowId));

    public ServerSyncApplied ApplySync(long serverRowId, ServerSyncBatch batch, DateTimeOffset utc)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var lookup = Command(connection, transaction, "SELECT server_id FROM media_server WHERE id = $id", ("$id", serverRowId));
        if (lookup.ExecuteScalar() is not string serverId)
            return new(0, 0, 0, [], [], []);

        var titles = new Dictionary<string, (long Id, bool IsServer, ServerItem Item)>(StringComparer.Ordinal);
        var images = new Dictionary<long, ServerTitleImages>();
        foreach (var title in batch.Titles)
        {
            var (id, isServer, tagSignature) = SaveTitle(connection, transaction, serverId, title, utc);
            titles[title.Item.Id] = (id, isServer, title.Item);
            if (isServer && tagSignature != ImageSignature(title.Item.Images))
                images[id] = new(id, title.Item.Id, title.Item.Images);
        }

        using var existing = Command(connection, transaction,
            "SELECT id FROM media_item WHERE server_id = $id AND is_missing = 0", ("$id", serverRowId));
        var unseen = ReadRows(existing, r => r.GetString(0)).ToHashSet(StringComparer.Ordinal);
        var progress = new List<RemoteProgress>();
        var frames = new List<ServerFrameImage>();
        var added = 0;
        var updated = 0;
        foreach (var entry in batch.Media)
        {
            if (!titles.TryGetValue(entry.SeriesItemId ?? entry.Item.Id, out var title))
                continue;
            var (mediaId, wasAdded, wasUpdated, frameFile) = SaveMedia(connection, transaction, serverRowId, serverId, entry, title.Id, title.Item, utc);
            var frame = FrameFor(mediaId, entry.Item);
            if (frame is not null && frameFile != ServerImageNames.Frame(serverId, frame.ItemId, frame.Tag))
                frames.Add(frame);
            if (frame is null && frameFile is not null)
            {
                using var clear = Command(connection, transaction, "UPDATE media_item SET frame_file = NULL WHERE id = $id",
                    ("$id", mediaId));
                clear.ExecuteNonQuery();
            }
            unseen.Remove(mediaId);
            added += wasAdded ? 1 : 0;
            updated += wasUpdated ? 1 : 0;
            if (entry.Item.UserData is { } userData)
                progress.Add(new(mediaId, userData, Duration(entry.Item.RunTimeTicks)));
            if (title.IsServer && entry.Item is { SeasonNumber: { } season, EpisodeNumber: { } episode })
                SaveEpisode(connection, transaction, title.Id, season, episode, entry.Item);
        }

        using var markMissing = Command(connection, transaction, "UPDATE media_item SET is_missing = 1 WHERE id = $id");
        var media = markMissing.Parameters.Add("$id", SqliteType.Text);
        foreach (var id in unseen)
        {
            media.Value = id;
            markMissing.ExecuteNonQuery();
        }
        using var lastSync = Command(connection, transaction, "UPDATE media_server SET last_sync_utc = $utc WHERE id = $id",
            ("$utc", utc.ToUnixTimeMilliseconds()), ("$id", serverRowId));
        lastSync.ExecuteNonQuery();
        transaction.Commit();
        return new(added, updated, unseen.Count, images.Values.ToArray(), progress, frames);
    }

    public void SaveTitleImages(long titleId, string? posterFile, string? backdropFile, string? logoFile, string tagsSignature) => Execute("""
        UPDATE library_title SET poster_file = $poster, backdrop_file = $backdrop, logo_file = $logo, image_signature = $tags
        WHERE id = $id AND source = 'server';
        """, ("$id", titleId), ("$poster", posterFile), ("$backdrop", backdropFile), ("$logo", logoFile), ("$tags", tagsSignature));

    public void SaveMediaFrame(string mediaId, string frameFile) => Execute("""
        UPDATE media_item SET frame_file = $file WHERE id = $id AND server_id IS NOT NULL;
        """, ("$file", frameFile), ("$id", mediaId));

    public string? GetTitleImageSignature(long titleId) => Scalar("SELECT image_signature FROM library_title WHERE id = $id", ("$id", titleId)) as string;

    public void ApplyRemoteProgress(string mediaId, WatchRecord record) =>
        new SqliteWatchHistoryRepository(database).Save(record with { MediaId = mediaId }, fromOtherDevice: true);

    public DateTimeOffset? GetPushedUtc(string mediaId) =>
        Scalar("SELECT pushed_utc FROM watch_history WHERE media_id = $id", ("$id", mediaId)) is long ms
            ? DateTimeOffset.FromUnixTimeMilliseconds(ms) : null;

    public void MarkPushed(string mediaId, DateTimeOffset utc) => Execute("""
        UPDATE watch_history SET pushed_utc = $utc WHERE media_id = $id AND (pushed_utc IS NULL OR pushed_utc < $utc);
        """, ("$utc", utc.ToUnixTimeMilliseconds()), ("$id", mediaId));

    public void SavePending(PendingProgress pending) => Execute("""
        INSERT INTO server_pending_progress (media_id, position_ms, is_completed, recorded_utc)
        SELECT $id, $position, $completed, $utc
        WHERE NOT EXISTS (SELECT 1 FROM server_history_deletion WHERE media_id = $id AND deleted_utc >= $utc)
        ON CONFLICT(media_id) DO UPDATE SET position_ms = excluded.position_ms, is_completed = excluded.is_completed,
            recorded_utc = excluded.recorded_utc WHERE excluded.recorded_utc >= server_pending_progress.recorded_utc;
        """, ("$id", pending.MediaId), ("$position", pending.Position.Ticks / TimeSpan.TicksPerMillisecond),
        ("$completed", pending.Completed), ("$utc", pending.RecordedUtc.ToUnixTimeMilliseconds()));

    public DateTimeOffset? GetHistoryDeletedUtc(string mediaId)
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, null,
            "SELECT deleted_utc FROM server_history_deletion WHERE media_id = $id", ("$id", mediaId));
        return command.ExecuteScalar() is long value ? DateTimeOffset.FromUnixTimeMilliseconds(value) : null;
    }

    public IReadOnlyList<PendingProgress> ListPending(long serverRowId)
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, null, """
            SELECT m.id, m.server_item_id, m.media_source_id, p.position_ms, p.is_completed, p.recorded_utc
            FROM server_pending_progress p JOIN media_item m ON m.id = p.media_id
            WHERE m.server_id = $id ORDER BY p.recorded_utc, m.id;
            """, ("$id", serverRowId));
        return ReadRows(command, r => new PendingProgress(r.GetString(0), r.GetString(1), r.GetString(2),
            TimeSpan.FromMilliseconds(r.GetInt64(3)), r.GetBoolean(4), DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(5))));
    }

    public void DeletePending(string mediaId) => Execute("DELETE FROM server_pending_progress WHERE media_id = $id", ("$id", mediaId));
    public ServerMediaRef? FindMedia(string path) => FindMediaCore("path", path);
    public ServerMediaRef? FindMediaById(string mediaId) => FindMediaCore("id", mediaId);

    private ServerMediaRef? FindMediaCore(string column, string value)
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, null, $"""
            SELECT id, server_id, server_item_id, media_source_id, container, size, last_write_utc FROM media_item
            WHERE server_id IS NOT NULL AND is_missing = 0 AND {column} = $value;
            """, ("$value", value));
        return ReadRows(command, r => new ServerMediaRef(r.GetString(0), r.GetInt64(1), r.GetString(2), r.GetString(3),
            NullableString(r, 4), r.GetInt64(5), DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(6)))).SingleOrDefault();
    }

    internal static string ImageSignature(ServerImageTags tags) =>
        JsonSerializer.Serialize(new { tags.Primary, tags.Backdrop, tags.Logo }, JsonOptions);

    private static ServerFrameImage? FrameFor(string mediaId, ServerItem item) => item.Type switch
    {
        ServerItemType.Episode when item.Images.Primary is { Length: > 0 } still => new(mediaId, item.Id, "Primary", still),
        ServerItemType.Movie when item.Images.Thumb is { Length: > 0 } thumb => new(mediaId, item.Id, "Thumb", thumb),
        ServerItemType.Movie when item.Images.Backdrop is { Length: > 0 } backdrop => new(mediaId, item.Id, "Backdrop", backdrop),
        _ => null
    };

    private static (long Id, bool IsServer, string? TagSignature) SaveTitle(SqliteConnection connection,
        SqliteTransaction transaction, string serverId, ServerTitleWrite title, DateTimeOffset utc)
    {
        var item = title.Item;
        var kind = KindText(title.Kind);
        var group = TitleMergePlanner.ServerGroupKey(title.Kind, item.TmdbId, serverId, item.Id);
        long? existingId = null;
        if (item.TmdbId is { } tmdb)
        {
            using var search = Command(connection, transaction,
                "SELECT id, source FROM library_title WHERE kind = $kind AND tmdb_id = $tmdb", ("$kind", kind), ("$tmdb", tmdb));
            existingId = TitleMergePlanner.ChooseExisting(ReadRows(search, r => new TitleCandidate(r.GetInt64(0), r.GetString(1) == "server")));
        }

        if (existingId is null)
        {
            using var insert = Command(connection, transaction, """
                INSERT INTO library_title (group_key, kind, title, source) VALUES ($group, $kind, $title, 'server')
                ON CONFLICT(group_key) DO NOTHING;
                SELECT id FROM library_title WHERE group_key = $group;
                """, ("$group", group), ("$kind", kind), ("$title", item.Name));
            existingId = (long)insert.ExecuteScalar()!;
        }

        using var update = Command(connection, transaction, """
            UPDATE library_title SET title = $title, year = $year, original_title = $original, overview = $overview,
                rating = $rating, genres = $genres, runtime_minutes = $runtime, release_date = $release, tagline = $tagline,
                cast_members = $cast, tmdb_id = $tmdb, metadata_state = 'matched', metadata_utc = $utc
            WHERE id = $id AND source = 'server' RETURNING image_signature;
            """, ("$title", item.Name), ("$year", item.ProductionYear), ("$original", item.OriginalTitle),
            ("$overview", item.Overview), ("$rating", item.CommunityRating), ("$genres", JsonSerializer.Serialize(item.Genres, JsonOptions)),
            ("$runtime", RuntimeMinutes(item.RunTimeTicks)), ("$release", item.PremiereDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("$tagline", item.Tagline), ("$cast", JsonSerializer.Serialize(item.Cast.Take(10).Select(name => new CastMember(0, name, null, null)), JsonOptions)),
            ("$tmdb", item.TmdbId), ("$utc", utc.ToUnixTimeMilliseconds()), ("$id", existingId));
        using var reader = update.ExecuteReader();
        return reader.Read() ? (existingId.Value, true, NullableString(reader, 0)) : (existingId.Value, false, null);
    }

    private static (string Id, bool Added, bool Updated, string? FrameFile) SaveMedia(SqliteConnection connection, SqliteTransaction transaction,
        long serverRowId, string serverId, ServerMediaWrite entry, long titleId, ServerItem title, DateTimeOffset utc)
    {
        var item = entry.Item;
        var path = ServerItemPath.Format(serverId, item.Id);
        using var lookup = Command(connection, transaction, "SELECT id, frame_file FROM media_item WHERE path = $path", ("$path", path));
        string? existingId = null;
        string? frameFile = null;
        using (var reader = lookup.ExecuteReader())
        {
            if (reader.Read())
            {
                existingId = reader.GetString(0);
                frameFile = NullableString(reader, 1);
            }
        }
        var id = existingId ?? Guid.NewGuid().ToString("N");
        var kind = item.Type == ServerItemType.Episode ? MediaKind.Tv : MediaKind.Movie;
        var name = kind == MediaKind.Tv ? item.SeriesName ?? title.Name : item.Name;
        var fileTitle = kind == MediaKind.Tv && item is { SeasonNumber: { } season, EpisodeNumber: { } episode }
            ? FormattableString.Invariant($"{name} S{season:00}E{episode:00}") : name;
        var source = item.MediaSource;
        var probe = source is null ? null : JsonSerializer.Serialize(ServerTechMapper.ToTech(source, item.RunTimeTicks), JsonOptions);
        using var command = Command(connection, transaction, """
            INSERT INTO media_item (id, path, size, last_write_utc, title, created_utc, kind, identified_title, year,
                season, episode, series_key, title_id, server_id, server_item_id, media_source_id, container, server_library_id, probe, is_missing)
            VALUES ($id, $path, $size, $write, $title, $utc, $kind, $name, $year,
                $season, $episode, $key, $titleId, $server, $item, $source, $container, $library, $probe, 0)
            ON CONFLICT(path) DO UPDATE SET size = excluded.size, last_write_utc = excluded.last_write_utc,
                title = excluded.title, kind = excluded.kind, identified_title = excluded.identified_title,
                year = excluded.year, season = excluded.season, episode = excluded.episode, series_key = excluded.series_key,
                title_id = excluded.title_id, server_id = excluded.server_id, server_item_id = excluded.server_item_id,
                media_source_id = excluded.media_source_id, container = excluded.container, server_library_id = excluded.server_library_id,
                probe = excluded.probe, is_missing = 0
            WHERE (size, last_write_utc, title, kind, identified_title, year, season, episode, series_key,
                title_id, server_id, server_item_id, media_source_id, container, server_library_id, probe, is_missing)
                IS NOT (excluded.size, excluded.last_write_utc, excluded.title, excluded.kind, excluded.identified_title,
                excluded.year, excluded.season, excluded.episode, excluded.series_key, excluded.title_id, excluded.server_id,
                excluded.server_item_id, excluded.media_source_id, excluded.container, excluded.server_library_id, excluded.probe, 0);
            """, ("$id", id), ("$path", path), ("$size", source?.Size ?? 0),
            ("$write", item.DateCreated?.ToUnixTimeMilliseconds() ?? 0), ("$title", fileTitle), ("$utc", utc.ToUnixTimeMilliseconds()),
            ("$kind", KindText(kind)), ("$name", name), ("$year", title.ProductionYear), ("$season", item.SeasonNumber),
            ("$episode", item.EpisodeNumber), ("$key", FileNameIdentifier.SeriesKeyFor(kind, name, title.ProductionYear)),
            ("$titleId", titleId), ("$server", serverRowId), ("$item", item.Id), ("$source", source?.Id ?? item.Id),
            ("$container", source?.Container), ("$library", entry.LibraryId), ("$probe", probe));
        var changed = command.ExecuteNonQuery() != 0;
        return (id, existingId is null, existingId is not null && changed, frameFile);
    }

    private static void SaveEpisode(SqliteConnection connection, SqliteTransaction transaction, long titleId, int season, int episode, ServerItem item)
    {
        using var command = Command(connection, transaction, """
            INSERT OR REPLACE INTO library_episode_name (title_id, season, episode, name, overview, runtime_minutes)
            VALUES ($id, $season, $episode, $name, $overview, $runtime);
            """, ("$id", titleId), ("$season", season), ("$episode", episode), ("$name", item.Name),
            ("$overview", item.Overview), ("$runtime", RuntimeMinutes(item.RunTimeTicks)));
        command.ExecuteNonQuery();
    }

    private static string KindText(MediaKind kind) => kind == MediaKind.Tv ? "tv" : "movie";
    private static TimeSpan? Duration(long? ticks) => ticks is > 0 ? TimeSpan.FromTicks(ticks.Value) : null;
    private static int? RuntimeMinutes(long? ticks) => (int?)Duration(ticks)?.TotalMinutes;
    private static string? NullableString(SqliteDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
    private static DateTimeOffset? NullableUtc(SqliteDataReader reader, int index) => reader.IsDBNull(index) ? null : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(index));

    private static MediaServerInfo ReadServer(SqliteDataReader r) => new(r.GetInt64(0),
        r.GetString(1) == "emby" ? ServerKind.Emby : ServerKind.Jellyfin, r.GetString(2), r.GetString(3), r.GetString(4),
        r.GetString(5), r.GetString(6), DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(7)))
    {
        LastSyncUtc = NullableUtc(r, 8),
        State = Enum.Parse<ServerState>(r.GetString(9), ignoreCase: true),
        StateUtc = NullableUtc(r, 10),
        ItemCount = r.GetInt32(11),
        SelectedLibraryCount = r.GetInt32(12)
    };

    private void Execute(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, null, sql, parameters);
        command.ExecuteNonQuery();
    }

    private object? Scalar(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, null, sql, parameters);
        return command.ExecuteScalar();
    }

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql,
        params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    private static IReadOnlyList<T> ReadRows<T>(SqliteCommand command, Func<SqliteDataReader, T> read)
    {
        var result = new List<T>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            result.Add(read(reader));
        return result;
    }
}
