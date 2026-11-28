using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteMediaItemRepository(SqliteDatabase database) : IMediaItemRepository
{
    private const string ItemColumns = "id, path, size, last_write_utc, title, kind, identified_title, year, season, episode, series_key, identify_version";

    public MediaItem GetOrAdd(VideoIdentity identity)
    {
        var path = Path.GetFullPath(identity.Path);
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

        command.CommandText = $"SELECT {ItemColumns} FROM media_item WHERE path = $path";
        var item = ReadItem(command) ?? throw new InvalidOperationException("The media item was not saved.");
        transaction.Commit();
        return item;
    }

    public MediaItem? Find(string id)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {ItemColumns} FROM media_item WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        return ReadItem(command);
    }

    private static MediaItem? ReadItem(SqliteCommand command)
    {
        MediaItem item;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read())
                return null;
            item = new(reader.GetString(0), reader.GetString(1), reader.GetInt64(2),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3)), reader.GetString(4));
            if (!reader.IsDBNull(11) && reader.GetInt32(11) >= FileNameIdentifier.Version)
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
