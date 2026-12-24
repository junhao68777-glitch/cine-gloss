using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Storage;
using CineGloss.Infrastructure.Subtitles.Text;

namespace CineGloss.Infrastructure.Subtitles;

public sealed record AddedSubtitle(string FileName, string FullPath);

public sealed class AddedSubtitles(
    SqliteDatabase database,
    string directory,
    ISubtitleTrackCache cache,
    IClock clock)
{
    public IReadOnlyList<AddedSubtitle> List(string mediaId)
    {
        if (string.IsNullOrEmpty(mediaId))
            return [];

        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT file_name, stored_name
            FROM media_subtitle_file
            WHERE media_id = $mediaId
            ORDER BY file_name COLLATE NOCASE ASC;
            """;
        command.Parameters.AddWithValue("$mediaId", mediaId);
        var list = new List<AddedSubtitle>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var fileName = reader.GetString(0);
            var storedName = reader.GetString(1);
            list.Add(new AddedSubtitle(fileName, Path.Combine(directory, mediaId, storedName)));
        }
        return list;
    }

    public async Task<string?> AddAsync(string mediaId, string fileName, Stream content, CancellationToken ct)
    {
        var ext = Path.GetExtension(fileName);
        var isAss = ext.Equals(".ass", StringComparison.OrdinalIgnoreCase);
        var isSrt = ext.Equals(".srt", StringComparison.OrdinalIgnoreCase);
        if (!isSrt && !isAss)
            return null;

        byte[] bytes;
        using (var buffer = new MemoryStream())
        {
            await content.CopyToAsync(buffer, ct).ConfigureAwait(false);
            bytes = buffer.ToArray();
        }

        IReadOnlyList<Cue> cues;
        try
        {
            var text = SubtitleFileDecoder.Decode(bytes);
            cues = Cues.Build(isAss ? AssFileParser.Parse(text) : SrtParser.Parse(text));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }

        if (cues.Count == 0)
            return null;

        var mediaDir = Path.Combine(directory, mediaId);
        Directory.CreateDirectory(mediaDir);
        var storedName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(mediaDir, storedName);
        await File.WriteAllBytesAsync(fullPath, bytes, ct).ConfigureAwait(false);

        string? previousStored = null;
        var trackId = $"file:{fileName}";
        using (var connection = database.OpenConnection())
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            using (var find = connection.CreateCommand())
            {
                find.Transaction = transaction;
                find.CommandText = "SELECT stored_name FROM media_subtitle_file WHERE media_id = $mediaId AND file_name = $fileName;";
                find.Parameters.AddWithValue("$mediaId", mediaId);
                find.Parameters.AddWithValue("$fileName", fileName);
                previousStored = find.ExecuteScalar() as string;
            }

            using (var upsert = connection.CreateCommand())
            {
                upsert.Transaction = transaction;
                upsert.CommandText = """
                    INSERT INTO media_subtitle_file (media_id, file_name, stored_name, added_utc)
                    VALUES ($mediaId, $fileName, $storedName, $addedUtc)
                    ON CONFLICT (media_id, file_name) DO UPDATE SET
                        stored_name = excluded.stored_name,
                        added_utc = excluded.added_utc;
                    """;
                upsert.Parameters.AddWithValue("$mediaId", mediaId);
                upsert.Parameters.AddWithValue("$fileName", fileName);
                upsert.Parameters.AddWithValue("$storedName", storedName);
                upsert.Parameters.AddWithValue("$addedUtc", clock.UtcNow.ToUnixTimeMilliseconds());
                upsert.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        if (!string.IsNullOrEmpty(previousStored) && !string.Equals(previousStored, storedName, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var oldPath = Path.Combine(mediaDir, previousStored);
                if (File.Exists(oldPath))
                    File.Delete(oldPath);
            }
            catch
            {
                // Best-effort cleanup of replaced subtitle file.
            }
            cache.Delete(mediaId, trackId);
        }

        return trackId;
    }
}
