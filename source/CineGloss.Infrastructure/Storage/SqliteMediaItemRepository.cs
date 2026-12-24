using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteMediaItemRepository(SqliteDatabase database) : IMediaItemRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private const string ItemSelect = """
        SELECT m.id, m.path, m.size, m.last_write_utc, m.title,
               m.kind, m.identified_title, m.year, m.season, m.episode, m.series_key, m.identify_version,
               t.id, t.kind, t.tmdb_id, COALESCE(t.display_title, t.title), t.original_title, t.overview, t.characters,
               m.server_id, m.server_item_id, m.frame_file
        FROM media_item m
        LEFT JOIN library_title t ON t.id = m.title_id
        """;

    public MediaItem GetOrAdd(VideoIdentity identity)
    {
        if (ServerItemPath.TryParse(identity.Path, out _, out _))
        {
            using var serverConnection = database.OpenConnection();
            using var lookup = serverConnection.CreateCommand();
            lookup.CommandText = $"{ItemSelect} WHERE m.path = $path AND m.server_id IS NOT NULL";
            lookup.Parameters.AddWithValue("$path", identity.Path);
            return ReadItem(lookup) ?? throw new InvalidOperationException("The server media item was not found.");
        }

        var path = LocalFilePath.Normalize(identity.Path);
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO media_item (id, path, size, last_write_utc, title, created_utc)
            VALUES ($id, $path, $size, $lastWrite, $title, $created)
            ON CONFLICT (path) DO UPDATE SET size = excluded.size, last_write_utc = excluded.last_write_utc
            WHERE size != excluded.size OR last_write_utc != excluded.last_write_utc;
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("$path", path);
        command.Parameters.AddWithValue("$size", identity.Size);
        command.Parameters.AddWithValue("$lastWrite", identity.LastWriteTimeUtc.ToUnixTimeMilliseconds());
        command.Parameters.AddWithValue("$title", Path.GetFileNameWithoutExtension(path));
        command.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        command.ExecuteNonQuery();

        command.CommandText = $"{ItemSelect} WHERE m.path = $path";
        var item = ReadItem(command) ?? throw new InvalidOperationException("The media item was not saved.");
        transaction.Commit();
        return item;
    }

    public MediaItem? Find(string id)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"{ItemSelect} WHERE m.id = $id";
        command.Parameters.AddWithValue("$id", id);
        return ReadItem(command);
    }

    public MediaItem? FindByPath(string path)
    {
        var normalized = LocalFilePath.Normalize(path);
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"{ItemSelect} WHERE m.path = $path";
        command.Parameters.AddWithValue("$path", normalized);
        return ReadItem(command);
    }

    public IReadOnlyList<MediaItem> ListLocal(string fileName, long size)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            {ItemSelect}
            WHERE m.size = $size AND m.path LIKE 'cinegloss-local://%'
            ORDER BY m.created_utc ASC, m.id ASC;
            """;
        command.Parameters.AddWithValue("$size", size);
        var items = new List<MediaItem>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var path = reader.GetString(1);
            if (!string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase))
                continue;
            items.Add(ReadCurrentRow(reader));
        }
        return items;
    }

    public void MoveTo(string mediaId, string path)
    {
        var normalized = LocalFilePath.Normalize(path);
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE media_item
            SET path = $path,
                root_id = NULL,
                is_missing = 0
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", mediaId);
        command.Parameters.AddWithValue("$path", normalized);
        command.ExecuteNonQuery();
    }

    private static MediaItem ReadCurrentRow(SqliteDataReader reader)
    {
        TitleBinding? binding = null;
        if (!reader.IsDBNull(12))
        {
            var charactersJson = reader.IsDBNull(18) ? null : reader.GetString(18);
            var characters = string.IsNullOrWhiteSpace(charactersJson)
                ? []
                : JsonSerializer.Deserialize<string[]>(charactersJson, JsonOptions) ?? [];
            binding = new TitleBinding(
                reader.GetInt64(12),
                reader.GetString(13) == "tv" ? MediaKind.Tv : MediaKind.Movie,
                reader.IsDBNull(14) ? null : reader.GetInt32(14),
                reader.IsDBNull(15) ? null : reader.GetString(15),
                reader.IsDBNull(16) ? null : reader.GetString(16),
                reader.IsDBNull(17) ? null : reader.GetString(17),
                characters);
        }

        var item = new MediaItem(reader.GetString(0), reader.GetString(1), reader.GetInt64(2),
            DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3)), reader.GetString(4))
        {
            Binding = binding,
            ServerId = reader.IsDBNull(19) ? null : reader.GetInt64(19),
            FrameFile = reader.IsDBNull(21) ? null : reader.GetString(21)
        };

        int? Number(int column) => reader.IsDBNull(column) ? null : reader.GetInt32(column);
        return reader.IsDBNull(5) ? item : item with
        {
            Identification = new(reader.GetString(5) == "tv" ? MediaKind.Tv : MediaKind.Movie,
                reader.GetString(6), Number(7), Number(8), Number(9), reader.GetString(10))
        };
    }

    private static MediaItem? ReadItem(SqliteCommand command)
    {
        MediaItem item;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read())
                return null;
            TitleBinding? binding = null;
            if (!reader.IsDBNull(12))
            {
                var charactersJson = reader.IsDBNull(18) ? null : reader.GetString(18);
                var characters = string.IsNullOrWhiteSpace(charactersJson)
                    ? []
                    : JsonSerializer.Deserialize<string[]>(charactersJson, JsonOptions) ?? [];
                binding = new TitleBinding(
                    reader.GetInt64(12),
                    reader.GetString(13) == "tv" ? MediaKind.Tv : MediaKind.Movie,
                    reader.IsDBNull(14) ? null : reader.GetInt32(14),
                    reader.IsDBNull(15) ? null : reader.GetString(15),
                    reader.IsDBNull(16) ? null : reader.GetString(16),
                    reader.IsDBNull(17) ? null : reader.GetString(17),
                    characters);
            }

            item = new(reader.GetString(0), reader.GetString(1), reader.GetInt64(2),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3)), reader.GetString(4))
            {
                Binding = binding,
                ServerId = reader.IsDBNull(19) ? null : reader.GetInt64(19),
                FrameFile = reader.IsDBNull(21) ? null : reader.GetString(21)
            };

            if (!reader.IsDBNull(20) || (!reader.IsDBNull(11) && reader.GetInt32(11) >= FileNameIdentifier.Version))
            {
                int? Number(int column) => reader.IsDBNull(column) ? null : reader.GetInt32(column);
                return reader.IsDBNull(5) ? item : item with
                {
                    Identification = new(reader.GetString(5) == "tv" ? MediaKind.Tv : MediaKind.Movie,
                        reader.GetString(6), Number(7), Number(8), Number(9), reader.GetString(10))
                };
            }
        }

        var identification = FileNameIdentifier.Identify(item.Path);
        command.Parameters.Clear();
        command.CommandText = """
            UPDATE media_item SET kind = $kind, identified_title = $title, year = $year,
              season = $season, episode = $episode, series_key = $seriesKey, identify_version = $version
            WHERE id = $id AND (identify_version IS NULL OR identify_version < $version)
            """;
        command.Parameters.AddWithValue("$kind", identification is null ? DBNull.Value : identification.Kind == MediaKind.Tv ? "tv" : "movie");
        command.Parameters.AddWithValue("$title", (object?)identification?.Title ?? DBNull.Value);
        command.Parameters.AddWithValue("$year", (object?)identification?.Year ?? DBNull.Value);
        command.Parameters.AddWithValue("$season", (object?)identification?.Season ?? DBNull.Value);
        command.Parameters.AddWithValue("$episode", (object?)identification?.Episode ?? DBNull.Value);
        command.Parameters.AddWithValue("$seriesKey", (object?)identification?.SeriesKey ?? DBNull.Value);
        command.Parameters.AddWithValue("$version", FileNameIdentifier.Version);
        command.Parameters.AddWithValue("$id", item.Id);
        command.ExecuteNonQuery();
        return item with { Identification = identification };
    }
}
