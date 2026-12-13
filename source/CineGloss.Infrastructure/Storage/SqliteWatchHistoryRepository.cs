using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteWatchHistoryRepository(SqliteDatabase database) : IWatchHistoryRepository
{
    public void Save(WatchRecord record) => Save(record, fromOtherDevice: false);

    internal void Save(WatchRecord record, bool fromOtherDevice)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO watch_history (media_id, last_watched_utc, position_ms, duration_ms, is_completed, from_other_device)
            VALUES ($id, $watched, $position, $duration, $completed, $fromOtherDevice)
            ON CONFLICT (media_id) DO UPDATE SET last_watched_utc = excluded.last_watched_utc,
                position_ms = excluded.position_ms, duration_ms = excluded.duration_ms, is_completed = excluded.is_completed,
                from_other_device = excluded.from_other_device
            WHERE NOT excluded.from_other_device OR excluded.last_watched_utc > watch_history.last_watched_utc;
            """;
        command.Parameters.AddWithValue("$id", record.MediaId);
        command.Parameters.AddWithValue("$watched", record.LastWatchedUtc.ToUnixTimeMilliseconds());
        command.Parameters.AddWithValue("$position", record.Position.Ticks / TimeSpan.TicksPerMillisecond);
        command.Parameters.AddWithValue("$duration", (object?)(record.Duration?.Ticks / TimeSpan.TicksPerMillisecond) ?? DBNull.Value);
        command.Parameters.AddWithValue("$completed", record.IsCompleted);
        command.Parameters.AddWithValue("$fromOtherDevice", fromOtherDevice);
        command.ExecuteNonQuery();
    }

    public WatchRecord? Find(string mediaId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT media_id, last_watched_utc, position_ms, duration_ms, is_completed FROM watch_history WHERE media_id = $id";
        command.Parameters.AddWithValue("$id", mediaId);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadRecord(reader) : null;
    }

    public IReadOnlyList<WatchHistoryEntry> List()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT h.media_id, h.last_watched_utc, h.position_ms, h.duration_ms, h.is_completed,
                m.path, m.size, m.last_write_utc, m.title, m.server_id, h.from_other_device
            FROM watch_history h JOIN media_item m ON m.id = h.media_id
            ORDER BY h.last_watched_utc DESC, h.media_id;
            """;
        using var reader = command.ExecuteReader();
        var entries = new List<WatchHistoryEntry>();
        while (reader.Read())
        {
            var record = ReadRecord(reader);
            var item = new MediaItem(record.MediaId, reader.GetString(5), reader.GetInt64(6),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(7)), reader.GetString(8))
            {
                ServerId = reader.IsDBNull(9) ? null : reader.GetInt64(9)
            };
            entries.Add(new(item, record) { FromOtherDevice = reader.GetBoolean(10) });
        }
        return entries;
    }

    public void Delete(string mediaId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM watch_history WHERE media_id = $id";
        command.Parameters.AddWithValue("$id", mediaId);
        command.ExecuteNonQuery();
    }

    public void Clear()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM watch_history";
        command.ExecuteNonQuery();
    }

    private static WatchRecord ReadRecord(SqliteDataReader reader) => new(reader.GetString(0),
        DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(1)), TimeSpan.FromMilliseconds(reader.GetInt64(2)),
        reader.IsDBNull(3) ? null : TimeSpan.FromMilliseconds(reader.GetInt64(3)), reader.GetBoolean(4));
}
