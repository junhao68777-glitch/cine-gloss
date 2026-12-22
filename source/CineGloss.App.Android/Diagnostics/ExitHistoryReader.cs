using System.Globalization;
using System.Text.Json;
using Android.App;
using Android.Content;
using CineGloss.Core.Abstractions;

namespace CineGloss.App.Android.Diagnostics;

internal sealed class ExitHistoryReader
{
    private readonly Context context;
    private readonly IAppLog log;
    private readonly string handledTimestampPath;

    public ExitHistoryReader(Context context, IAppLog log, ISettingsStore settings)
    {
        this.context = context;
        this.log = log;
        handledTimestampPath = Path.Combine(context.FilesDir!.AbsolutePath, "exit-history.txt");
    }

    public Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var activityManager = context.GetSystemService(Context.ActivityService) as ActivityManager;
            if (activityManager is null)
                return Task.CompletedTask;

            var lastHandledTimestamp = ReadLastHandledTimestamp();
            var exits = activityManager.GetHistoricalProcessExitReasons(context.PackageName, 0, 5)
                ?.Where(exit => exit.Timestamp > lastHandledTimestamp)
                .OrderBy(exit => exit.Timestamp)
                .ToArray() ?? [];
            var latestTimestamp = lastHandledTimestamp;
            foreach (var exit in exits)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WriteExit(exit);
                latestTimestamp = Math.Max(latestTimestamp, exit.Timestamp);
            }

            if (latestTimestamp > lastHandledTimestamp)
                WriteLastHandledTimestamp(latestTimestamp);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            log.Write("app.exit_history_failed", $"type={exception.GetType().Name}");
        }

        return Task.CompletedTask;
    }

    private void WriteExit(ApplicationExitInfo exit)
    {
        if (exit.Reason == (int)ApplicationExitInfoReason.CrashNative)
        {
            var summary = ReadTombstone(exit.TraceInputStream);
            if (summary is null)
            {
                log.Write("app.exit", $"reason=crash_native status={exit.Status} time={exit.Timestamp}");
                return;
            }

            var message = JsonSerializer.Serialize(LogRedaction.Redact(summary.AbortMessage ?? string.Empty));
            var thread = JsonSerializer.Serialize(LogRedaction.Redact(summary.ThreadName ?? string.Empty));
            var frames = JsonSerializer.Serialize(summary.Frames.Select(LogRedaction.Redact).ToArray());
            log.Write("app.native_crash",
                $"signal={summary.Signal} signal_name={summary.SignalName ?? "unknown"} abort_message={message} thread={thread} frames={frames}");
            return;
        }

        if (exit.Reason == (int)ApplicationExitInfoReason.Anr)
        {
            var trace = ReadMainThreadTrace(exit.TraceInputStream);
            var text = JsonSerializer.Serialize(LogRedaction.Redact(string.Join('\n', trace)));
            log.Write("app.anr", $"lines={trace.Count} time={exit.Timestamp} trace={text}");
            return;
        }

        log.Write("app.exit", $"reason={exit.Reason} status={exit.Status} time={exit.Timestamp}");
    }

    private static TombstoneSummary? ReadTombstone(Stream? stream)
    {
        if (stream is null)
            return null;
        using (stream)
        using (var buffer = new MemoryStream())
        {
            stream.CopyTo(buffer);
            return TombstoneSummary.TryParse(buffer.ToArray());
        }
    }

    private static IReadOnlyList<string> ReadMainThreadTrace(Stream? stream)
    {
        if (stream is null)
            return [];
        using (stream)
        using (var reader = new StreamReader(stream))
        {
            var lines = new List<string>(200);
            var inMainThread = false;
            while (lines.Count < 200 && reader.ReadLine() is { } line)
            {
                if (!inMainThread)
                {
                    if (line.TrimStart().StartsWith("\"main\"", StringComparison.Ordinal))
                    {
                        inMainThread = true;
                        lines.Add(line);
                    }
                    continue;
                }

                if (string.IsNullOrWhiteSpace(line))
                    break;
                lines.Add(line);
            }

            return lines;
        }
    }

    private long ReadLastHandledTimestamp()
    {
        if (!File.Exists(handledTimestampPath))
            return 0;
        return long.TryParse(File.ReadAllText(handledTimestampPath), NumberStyles.None, CultureInfo.InvariantCulture,
            out var timestamp) ? timestamp : 0;
    }

    private void WriteLastHandledTimestamp(long timestamp)
    {
        var temporaryPath = handledTimestampPath + ".tmp";
        File.WriteAllText(temporaryPath, timestamp.ToString(CultureInfo.InvariantCulture));
        File.Move(temporaryPath, handledTimestampPath, overwrite: true);
    }
}
