using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteMediaItemRepository(SqliteDatabase database) : IMediaItemRepository
{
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

        command.CommandText = "SELECT id, path, size, last_write_utc, title FROM media_item WHERE path = $path";
        var item = ReadItem(command) ?? throw new InvalidOperationException("The media item was not saved.");
        transaction.Commit();
        return item;
    }

    public MediaItem? Find(string id)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, path, size, last_write_utc, title FROM media_item WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        return ReadItem(command);
    }

    private static MediaItem? ReadItem(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new MediaItem(reader.GetString(0), reader.GetString(1), reader.GetInt64(2),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3)), reader.GetString(4))
            : null;
    }
}
