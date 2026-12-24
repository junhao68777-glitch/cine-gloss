using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteSubtitleTrackCache(SqliteDatabase database) : ISubtitleTrackCache
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public CachedSubtitleTrack? Find(string mediaId, string trackId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT extractor_version, source_size, source_last_write_utc, source_hash, cues
            FROM subtitle_track_cache
            WHERE media_id = $mediaId AND track_id = $trackId;
            """;
        command.Parameters.AddWithValue("$mediaId", mediaId);
        command.Parameters.AddWithValue("$trackId", trackId);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;

        var version = reader.GetString(0);
        var size = reader.GetInt64(1);
        var lastWrite = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(2));
        var hash = reader.GetString(3);
        var blob = (byte[])reader.GetValue(4);
        var cues = DecompressCues(blob);
        return new CachedSubtitleTrack(mediaId, trackId, version, size, lastWrite, hash, cues);
    }

    public void Save(CachedSubtitleTrack track)
    {
        var blob = CompressCues(track.Cues);
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO subtitle_track_cache
                (media_id, track_id, extractor_version, source_size, source_last_write_utc, source_hash, cue_count, cues)
            VALUES ($mediaId, $trackId, $version, $size, $lastWrite, $hash, $count, $cues)
            ON CONFLICT (media_id, track_id) DO UPDATE SET
                extractor_version = excluded.extractor_version,
                source_size = excluded.source_size,
                source_last_write_utc = excluded.source_last_write_utc,
                source_hash = excluded.source_hash,
                cue_count = excluded.cue_count,
                cues = excluded.cues;
            """;
        command.Parameters.AddWithValue("$mediaId", track.MediaId);
        command.Parameters.AddWithValue("$trackId", track.TrackId);
        command.Parameters.AddWithValue("$version", track.ExtractorVersion);
        command.Parameters.AddWithValue("$size", track.SourceSize);
        command.Parameters.AddWithValue("$lastWrite", track.SourceLastWriteUtc.ToUnixTimeMilliseconds());
        command.Parameters.AddWithValue("$hash", track.SourceHash);
        command.Parameters.AddWithValue("$count", track.Cues.Count);
        command.Parameters.AddWithValue("$cues", blob);
        command.ExecuteNonQuery();
    }

    public void Delete(string mediaId, string trackId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM subtitle_track_cache WHERE media_id = $mediaId AND track_id = $trackId;";
        command.Parameters.AddWithValue("$mediaId", mediaId);
        command.Parameters.AddWithValue("$trackId", trackId);
        command.ExecuteNonQuery();
    }

    private static byte[] CompressCues(IReadOnlyList<Cue> cues)
    {
        var dto = new CueDto[cues.Count];
        for (var i = 0; i < cues.Count; i++)
            dto[i] = new CueDto(cues[i].Start.Ticks, cues[i].End.Ticks, cues[i].Text, cues[i].RawAss);

        using var ms = new MemoryStream();
        using (var gzip = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
            JsonSerializer.Serialize(gzip, dto, JsonOptions);
        return ms.ToArray();
    }

    private static IReadOnlyList<Cue> DecompressCues(byte[] blob)
    {
        using var ms = new MemoryStream(blob, writable: false);
        using var gzip = new GZipStream(ms, CompressionMode.Decompress);
        var dto = JsonSerializer.Deserialize<CueDto[]>(gzip, JsonOptions) ?? [];
        var cues = new Cue[dto.Length];
        for (var i = 0; i < dto.Length; i++)
            cues[i] = new Cue(i, TimeSpan.FromTicks(dto[i].S), TimeSpan.FromTicks(dto[i].E), dto[i].T, dto[i].A);
        return cues;
    }

    private sealed record CueDto(
        [property: JsonPropertyName("s")] long S,
        [property: JsonPropertyName("e")] long E,
        [property: JsonPropertyName("t")] string T,
        [property: JsonPropertyName("a")] string? A);
}
