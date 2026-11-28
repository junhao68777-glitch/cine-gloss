using CineGloss.Core.Abstractions;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteSubtitleChoiceRepository(SqliteDatabase database) : ISubtitleChoiceRepository
{
    public SubtitleChoice? Find(string mediaId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT track_id, use_original_ass_style FROM media_subtitle_choice WHERE media_id = $id;";
        command.Parameters.AddWithValue("$id", mediaId);
        using var reader = command.ExecuteReader();
        return reader.Read() ? new SubtitleChoice(mediaId, reader.GetString(0), reader.GetInt64(1) != 0) : null;
    }

    public void Save(SubtitleChoice choice)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO media_subtitle_choice (media_id, track_id, use_original_ass_style)
            VALUES ($id, $trackId, $originalAss)
            ON CONFLICT (media_id) DO UPDATE SET
                track_id = excluded.track_id,
                use_original_ass_style = excluded.use_original_ass_style;
            """;
        command.Parameters.AddWithValue("$id", choice.MediaId);
        command.Parameters.AddWithValue("$trackId", choice.TrackId);
        command.Parameters.AddWithValue("$originalAss", choice.UseOriginalAssStyle ? 1 : 0);
        command.ExecuteNonQuery();
    }
}
