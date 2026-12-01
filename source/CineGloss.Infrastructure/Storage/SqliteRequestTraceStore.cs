using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation.Tracing;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteRequestTraceStore : IRequestTraceStore, IDisposable
{
    private readonly SqliteDatabase database;
    private readonly IAppLog log;
    private readonly Channel<WorkItem> channel = Channel.CreateUnbounded<WorkItem>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = false
    });
    private readonly CancellationTokenSource disposeCts = new();
    private readonly Task workerTask;
    private int disposed;

    public SqliteRequestTraceStore(SqliteDatabase database, string rootDirectory, IAppLog log)
    {
        this.database = database ?? throw new ArgumentNullException(nameof(database));
        RootDirectory = Path.GetFullPath(rootDirectory ?? throw new ArgumentNullException(nameof(rootDirectory)));
        this.log = log ?? throw new ArgumentNullException(nameof(log));

        channel.Writer.TryWrite(new CleanupWork());
        workerTask = Task.Run(ProcessQueueAsync);
    }

    public string RootDirectory { get; }

    public void Save(TraceRecord record, Action<long>? onSaved = null)
    {
        if (record is null || Volatile.Read(ref disposed) != 0)
            return;
        channel.Writer.TryWrite(new SaveWork(record, onSaved));
    }

    public void PruneAfterPromote(long revisionId)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;
        channel.Writer.TryWrite(new PruneWork(revisionId));
    }

    public bool Flush(TimeSpan timeout)
    {
        if (Volatile.Read(ref disposed) != 0)
        {
            try { return workerTask.Wait(timeout); }
            catch { return true; }
        }

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!channel.Writer.TryWrite(new FlushWork(tcs)))
        {
            try { return workerTask.Wait(timeout); }
            catch { return true; }
        }

        try { return tcs.Task.Wait(timeout); }
        catch { return false; }
    }

    public IReadOnlyList<TraceBatchGroup> RecordedBatches(long revisionId, int firstCue, int lastCue)
    {
        using var conn = database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, batch_key, batch_label, first_cue, last_cue, attempt, outcome
            FROM request_trace
            WHERE kind = 'batch'
              AND revision_id = $rev
              AND last_cue >= $first
              AND first_cue <= $last
            ORDER BY first_cue ASC, attempt ASC, id ASC;
            """;
        cmd.Parameters.AddWithValue("$rev", revisionId);
        cmd.Parameters.AddWithValue("$first", firstCue);
        cmd.Parameters.AddWithValue("$last", lastCue);

        var groups = new Dictionary<string, BatchGroupBuilder>(StringComparer.Ordinal);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetInt64(0);
            var batchKey = reader.IsDBNull(1) ? id.ToString(CultureInfo.InvariantCulture) : reader.GetString(1);
            var batchLabel = reader.IsDBNull(2) ? "" : reader.GetString(2);
            var rowFirst = reader.GetInt32(3);
            var rowLast = reader.GetInt32(4);
            var attempt = reader.GetInt32(5);
            var outcome = reader.GetString(6);

            if (!groups.TryGetValue(batchKey, out var builder))
            {
                builder = new BatchGroupBuilder(batchLabel, rowFirst, rowLast);
                groups[batchKey] = builder;
            }
            builder.Attempts.Add((attempt, id));
            if (string.Equals(outcome, "succeeded", StringComparison.Ordinal))
            {
                builder.HasSucceeded = true;
                builder.HasAcceptedCues = true;
            }
            else if (string.Equals(outcome, "repair_next", StringComparison.Ordinal))
            {
                builder.HasAcceptedCues = true;
            }
        }

        return groups.Values
            .Where(g => g.HasAcceptedCues)
            .GroupBy(g => (g.FirstCue, g.LastCue))
            .Select(range =>
            {
                var succeeded = range.Where(g => g.HasSucceeded).ToArray();
                var chosen = succeeded.Length > 0
                    ? succeeded.OrderByDescending(g => g.Attempts.Max(a => a.Id)).First()
                    : range.OrderBy(g => g.Attempts.Min(a => a.Id)).First();
                var ids = chosen.Attempts.OrderBy(a => a.Attempt).ThenBy(a => a.Id).Select(a => a.Id).ToArray();
                return new TraceBatchGroup(chosen.Label, chosen.FirstCue, chosen.LastCue, ids);
            })
            .OrderBy(g => g.FirstCue)
            .ThenBy(g => g.AttemptIds.Count > 0 ? g.AttemptIds[0] : long.MaxValue)
            .ToArray();
    }

    public long? LatestSeries(string seriesKey)
    {
        if (string.IsNullOrEmpty(seriesKey))
            return null;

        using var conn = database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id
            FROM request_trace
            WHERE kind = 'series' AND series_key = $key
            ORDER BY id DESC
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$key", seriesKey);
        var scalar = cmd.ExecuteScalar();
        return scalar is null or DBNull ? null : Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
    }

    public string? FilePath(long id)
    {
        using var conn = database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT kind, revision_id, series_key FROM request_trace WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;

        var kind = reader.GetString(0);
        if (string.Equals(kind, "batch", StringComparison.Ordinal))
        {
            if (reader.IsDBNull(1))
                return null;
            return BatchFilePath(reader.GetInt64(1), id);
        }

        if (reader.IsDBNull(2))
            return null;
        return SeriesFilePath(reader.GetString(2), id);
    }

    public Task<TraceRecord?> ReadAsync(long id, CancellationToken ct) =>
        Task.Run(() => ReadCore(id, ct), ct);

    public long TotalBytes()
    {
        using var conn = database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(SUM(bytes), 0) FROM request_trace;";
        return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public void DeleteRevisionFolders(IEnumerable<long> revisionIds)
    {
        foreach (var revId in revisionIds)
            TryDeleteDirectory(BatchDirectory(revId));
    }

    public void DeleteSeriesFolder(string seriesKey)
    {
        if (!string.IsNullOrEmpty(seriesKey))
            TryDeleteDirectory(SeriesDirectory(seriesKey));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        channel.Writer.TryComplete();
        disposeCts.CancelAfter(TimeSpan.FromSeconds(2));
        try { workerTask.Wait(TimeSpan.FromSeconds(2)); }
        catch { }
        disposeCts.Dispose();
    }

    private TraceRecord? ReadCore(long id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            var path = FilePath(id);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return null;

            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var gz = new GZipStream(fs, CompressionMode.Decompress);
            return JsonSerializer.Deserialize<TraceRecord>(gz, TraceJson.Options);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogError(ex);
            return null;
        }
    }

    private async Task ProcessQueueAsync()
    {
        try
        {
            await foreach (var item in channel.Reader.ReadAllAsync(disposeCts.Token).ConfigureAwait(false))
            {
                if (disposeCts.IsCancellationRequested)
                    break;

                switch (item)
                {
                    case SaveWork save:
                        ExecuteSave(save);
                        break;
                    case PruneWork prune:
                        ExecutePrune(prune.RevisionId);
                        break;
                    case CleanupWork:
                        ExecuteCleanup();
                        break;
                    case FlushWork flush:
                        flush.Done.TrySetResult();
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Dispose timeout reached; discard remaining work.
        }
        finally
        {
            while (channel.Reader.TryRead(out var remaining))
            {
                if (remaining is FlushWork flush)
                    flush.Done.TrySetResult();
            }
        }
    }

    private void ExecuteSave(SaveWork work)
    {
        var record = work.Record;
        string? tmpPath = null;
        long savedId = 0;
        List<string> oldSeriesFilesToDelete = [];

        try
        {
            string targetDir;
            string kindStr;
            if (record.Kind == TraceKind.Batch)
            {
                if (!record.RevisionId.HasValue)
                    return;
                targetDir = BatchDirectory(record.RevisionId.Value);
                kindStr = "batch";
            }
            else
            {
                var seriesKey = record.Series?.SeriesKey;
                if (string.IsNullOrEmpty(seriesKey))
                    return;
                targetDir = SeriesDirectory(seriesKey);
                kindStr = "series";
            }

            Directory.CreateDirectory(targetDir);
            tmpPath = Path.Combine(targetDir, $"{Guid.NewGuid():N}.tmp");

            using (var fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var gz = new GZipStream(fs, CompressionLevel.Optimal))
            {
                JsonSerializer.Serialize(gz, record, TraceJson.Options);
            }

            var bytes = new FileInfo(tmpPath).Length;
            var outcomeStr = FormatOutcome(record.Result.Outcome);
            var createdUtc = record.SentUtc.ToUnixTimeMilliseconds();

            using (var conn = database.OpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = """
                        INSERT INTO request_trace(
                            kind, revision_id, series_key, batch_key, batch_label,
                            first_cue, last_cue, attempt, is_repair, outcome, bytes, created_utc)
                        VALUES (
                            $kind, $revId, $seriesKey, $batchKey, $batchLabel,
                            $firstCue, $lastCue, $attempt, $isRepair, $outcome, $bytes, $createdUtc);
                        SELECT last_insert_rowid();
                        """;
                    cmd.Parameters.AddWithValue("$kind", kindStr);
                    cmd.Parameters.AddWithValue("$revId", (object?)record.RevisionId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("$seriesKey", (object?)record.Series?.SeriesKey ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("$batchKey", (object?)record.BatchKey ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("$batchLabel", (object?)record.BatchLabel ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("$firstCue", (object?)record.FirstCue ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("$lastCue", (object?)record.LastCue ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("$attempt", record.Attempt);
                    cmd.Parameters.AddWithValue("$isRepair", record.IsRepair ? 1 : 0);
                    cmd.Parameters.AddWithValue("$outcome", outcomeStr);
                    cmd.Parameters.AddWithValue("$bytes", bytes);
                    cmd.Parameters.AddWithValue("$createdUtc", createdUtc);
                    savedId = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                }

                var finalPath = Path.Combine(targetDir, $"{savedId}.json.gz");
                File.Move(tmpPath, finalPath, overwrite: true);
                tmpPath = null;

                if (record.Kind == TraceKind.Series && record.Series is { SeriesKey: { Length: > 0 } key })
                {
                    using (var oldCmd = conn.CreateCommand())
                    {
                        oldCmd.Transaction = tx;
                        oldCmd.CommandText = "SELECT id FROM request_trace WHERE kind = 'series' AND series_key = $key AND id < $id;";
                        oldCmd.Parameters.AddWithValue("$key", key);
                        oldCmd.Parameters.AddWithValue("$id", savedId);
                        using var reader = oldCmd.ExecuteReader();
                        while (reader.Read())
                            oldSeriesFilesToDelete.Add(SeriesFilePath(key, reader.GetInt64(0)));
                    }

                    if (oldSeriesFilesToDelete.Count > 0)
                    {
                        using var delCmd = conn.CreateCommand();
                        delCmd.Transaction = tx;
                        delCmd.CommandText = "DELETE FROM request_trace WHERE kind = 'series' AND series_key = $key AND id < $id;";
                        delCmd.Parameters.AddWithValue("$key", key);
                        delCmd.Parameters.AddWithValue("$id", savedId);
                        delCmd.ExecuteNonQuery();
                    }
                }

                tx.Commit();
            }

            foreach (var oldFile in oldSeriesFilesToDelete)
                TryDeleteFile(oldFile);

            try { work.OnSaved?.Invoke(savedId); }
            catch (Exception ex) { LogError(ex); }
        }
        catch (Exception ex)
        {
            if (tmpPath is not null)
                TryDeleteFile(tmpPath);
            LogError(ex);
        }
    }

    private void ExecutePrune(long revisionId)
    {
        try
        {
            var revIds = new List<long>();
            using (var conn = database.OpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                string? sourceHash;
                using (var findCmd = conn.CreateCommand())
                {
                    findCmd.Transaction = tx;
                    findCmd.CommandText = "SELECT source_hash FROM translation_revision WHERE id = $id;";
                    findCmd.Parameters.AddWithValue("$id", revisionId);
                    sourceHash = findCmd.ExecuteScalar() as string;
                }

                if (string.IsNullOrEmpty(sourceHash))
                {
                    tx.Commit();
                    return;
                }

                using (var selectCmd = conn.CreateCommand())
                {
                    selectCmd.Transaction = tx;
                    selectCmd.CommandText = """
                        SELECT id
                        FROM translation_revision
                        WHERE source_hash = $sourceHash
                          AND id <> $id
                          AND state IN ('ready', 'superseded');
                        """;
                    selectCmd.Parameters.AddWithValue("$sourceHash", sourceHash);
                    selectCmd.Parameters.AddWithValue("$id", revisionId);
                    using var reader = selectCmd.ExecuteReader();
                    while (reader.Read())
                        revIds.Add(reader.GetInt64(0));
                }

                if (revIds.Count > 0)
                {
                    using var delCmd = conn.CreateCommand();
                    delCmd.Transaction = tx;
                    delCmd.CommandText = "DELETE FROM request_trace WHERE kind = 'batch' AND revision_id = $revId;";
                    var param = delCmd.Parameters.Add("$revId", SqliteType.Integer);
                    foreach (var revId in revIds)
                    {
                        param.Value = revId;
                        delCmd.ExecuteNonQuery();
                    }
                }

                tx.Commit();
            }

            DeleteRevisionFolders(revIds);
        }
        catch (Exception ex)
        {
            LogError(ex);
        }
    }

    private void ExecuteCleanup()
    {
        try
        {
            if (Directory.Exists(RootDirectory))
            {
                foreach (var tmp in Directory.EnumerateFiles(RootDirectory, "*.tmp", SearchOption.AllDirectories))
                    TryDeleteFile(tmp);
            }

            var validRevisions = new HashSet<long>();
            var batchByRev = new Dictionary<long, HashSet<long>>();
            var seriesByHash = new Dictionary<string, HashSet<long>>(StringComparer.Ordinal);
            var rows = new List<(long Id, string Path)>();

            using (var conn = database.OpenConnection())
            {
                using (var revCmd = conn.CreateCommand())
                {
                    revCmd.CommandText = "SELECT id FROM translation_revision;";
                    using var reader = revCmd.ExecuteReader();
                    while (reader.Read())
                        validRevisions.Add(reader.GetInt64(0));
                }

                using (var traceCmd = conn.CreateCommand())
                {
                    traceCmd.CommandText = "SELECT id, kind, revision_id, series_key FROM request_trace;";
                    using var reader = traceCmd.ExecuteReader();
                    while (reader.Read())
                    {
                        var id = reader.GetInt64(0);
                        var kind = reader.GetString(1);
                        if (string.Equals(kind, "batch", StringComparison.Ordinal) && !reader.IsDBNull(2))
                        {
                            var revId = reader.GetInt64(2);
                            if (!batchByRev.TryGetValue(revId, out var set))
                            {
                                set = [];
                                batchByRev[revId] = set;
                            }
                            set.Add(id);
                            rows.Add((id, BatchFilePath(revId, id)));
                        }
                        else if (string.Equals(kind, "series", StringComparison.Ordinal) && !reader.IsDBNull(3))
                        {
                            var key = reader.GetString(3);
                            var hash = SeriesHash(key);
                            if (!seriesByHash.TryGetValue(hash, out var set))
                            {
                                set = [];
                                seriesByHash[hash] = set;
                            }
                            set.Add(id);
                            rows.Add((id, SeriesFilePath(key, id)));
                        }
                    }
                }
            }

            var batchesRoot = Path.Combine(RootDirectory, "batches");
            if (Directory.Exists(batchesRoot))
            {
                foreach (var dir in Directory.EnumerateDirectories(batchesRoot))
                {
                    var name = Path.GetFileName(dir);
                    if (!long.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var revId) ||
                        !validRevisions.Contains(revId))
                    {
                        TryDeleteDirectory(dir);
                        continue;
                    }

                    batchByRev.TryGetValue(revId, out var expectedIds);
                    foreach (var file in Directory.EnumerateFiles(dir, "*.json.gz"))
                    {
                        if (!TryParseTraceFileId(file, out var fileId) || expectedIds is null || !expectedIds.Contains(fileId))
                            TryDeleteFile(file);
                    }
                }
            }

            var seriesRoot = Path.Combine(RootDirectory, "series");
            if (Directory.Exists(seriesRoot))
            {
                foreach (var dir in Directory.EnumerateDirectories(seriesRoot))
                {
                    var hash = Path.GetFileName(dir);
                    seriesByHash.TryGetValue(hash, out var expectedIds);
                    foreach (var file in Directory.EnumerateFiles(dir, "*.json.gz"))
                    {
                        if (!TryParseTraceFileId(file, out var fileId) || expectedIds is null || !expectedIds.Contains(fileId))
                            TryDeleteFile(file);
                    }
                }
            }

            var missingIds = new List<long>();
            foreach (var (id, path) in rows)
            {
                if (!File.Exists(path))
                    missingIds.Add(id);
            }

            if (missingIds.Count > 0)
            {
                using var conn = database.OpenConnection();
                using var tx = conn.BeginTransaction();
                using var delCmd = conn.CreateCommand();
                delCmd.Transaction = tx;
                delCmd.CommandText = "DELETE FROM request_trace WHERE id = $id;";
                var param = delCmd.Parameters.Add("$id", SqliteType.Integer);
                foreach (var id in missingIds)
                {
                    param.Value = id;
                    delCmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }
        catch (Exception ex)
        {
            LogError(ex);
        }
    }

    private string BatchDirectory(long revisionId) =>
        Path.Combine(RootDirectory, "batches", revisionId.ToString(CultureInfo.InvariantCulture));

    private string BatchFilePath(long revisionId, long id) =>
        Path.Combine(BatchDirectory(revisionId), $"{id}.json.gz");

    private string SeriesDirectory(string seriesKey) =>
        Path.Combine(RootDirectory, "series", SeriesHash(seriesKey));

    private string SeriesFilePath(string seriesKey, long id) =>
        Path.Combine(SeriesDirectory(seriesKey), $"{id}.json.gz");

    internal static string SeriesHash(string seriesKey) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(seriesKey)))[..16];

    private static bool TryParseTraceFileId(string filePath, out long id)
    {
        var name = Path.GetFileName(filePath);
        const string suffix = ".json.gz";
        if (!name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
        {
            id = 0;
            return false;
        }
        return long.TryParse(name[..^suffix.Length], NumberStyles.None, CultureInfo.InvariantCulture, out id);
    }

    private static string FormatOutcome(TraceOutcome outcome) => outcome switch
    {
        TraceOutcome.Succeeded => "succeeded",
        TraceOutcome.RepairNext => "repair_next",
        TraceOutcome.RetryNext => "retry_next",
        TraceOutcome.Split => "split",
        TraceOutcome.Failed => "failed",
        TraceOutcome.Cancelled => "cancelled",
        _ => "failed"
    };

    private void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex)
        {
            LogError(ex);
        }
    }

    private void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch (Exception ex)
        {
            LogError(ex);
        }
    }

    private void LogError(Exception ex) =>
        log.Write("translation.trace", $"status=error kind={ex.GetType().Name}");

    private abstract record WorkItem;
    private sealed record SaveWork(TraceRecord Record, Action<long>? OnSaved) : WorkItem;
    private sealed record PruneWork(long RevisionId) : WorkItem;
    private sealed record CleanupWork : WorkItem;
    private sealed record FlushWork(TaskCompletionSource Done) : WorkItem;

    private sealed class BatchGroupBuilder(string label, int firstCue, int lastCue)
    {
        public string Label { get; } = label;
        public int FirstCue { get; } = firstCue;
        public int LastCue { get; } = lastCue;
        public List<(int Attempt, long Id)> Attempts { get; } = [];
        public bool HasSucceeded { get; set; }
        public bool HasAcceptedCues { get; set; }
    }
}
