using CineGloss.Core.Abstractions;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteReferenceChoiceRepository(SqliteDatabase database) : IReferenceChoiceRepository
{
    public ReferenceChoice? Find(string mediaId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT mode, track_id FROM media_reference_choice WHERE media_id = $id;";
        command.Parameters.AddWithValue("$id", mediaId);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new ReferenceChoice(mediaId, reader.GetString(0) == "track" ? ReferenceChoiceMode.Track : ReferenceChoiceMode.None,
                reader.GetString(1))
            : null;
    }

    public void Save(ReferenceChoice choice)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO media_reference_choice (media_id, mode, track_id)
            VALUES ($id, $mode, $trackId)
            ON CONFLICT (media_id) DO UPDATE SET
                mode = excluded.mode,
                track_id = excluded.track_id;
            """;
        var usesTrack = choice.Mode == ReferenceChoiceMode.Track;
        command.Parameters.AddWithValue("$id", choice.MediaId);
        command.Parameters.AddWithValue("$mode", usesTrack ? "track" : "none");
        command.Parameters.AddWithValue("$trackId", usesTrack ? choice.TrackId : "");
        command.ExecuteNonQuery();
    }
}
