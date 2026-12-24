#if CINEGLOSS_SELFTEST
using Android.Content;
using CineGloss.App.Android.Playback;
using CineGloss.App.Android.Playback.Probe;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace CineGloss.App.Android.SelfTest;

internal static class ProbeSelfTest
{
    public static Task RunAsync(Context context, AppServices services, string action, CancellationToken ct) =>
        Task.Run(() => RunCoreAsync(context, services, action, ct), ct);

    private static async Task RunCoreAsync(Context context, AppServices services, string action, CancellationToken ct)
    {
        var log = services.Get<IAppLog>();
        var items = FindCgA4bItems(services);
        if (items.Count == 0)
        {
            log.Write("probe.selftest", $"action={action} count=0");
            return;
        }

        if (string.Equals(action, "reset", StringComparison.OrdinalIgnoreCase))
        {
            var db = services.Get<SqliteDatabase>();
            var framesDir = services.Get<AppDataPaths>().FramesDirectory;
            using (var conn = db.OpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = "UPDATE media_item SET probe_version = NULL, probe = NULL, frame_file = NULL WHERE id = $id;";
                var idParam = cmd.Parameters.Add("$id", SqliteType.Text);
                foreach (var item in items)
                {
                    idParam.Value = item.MediaId;
                    cmd.ExecuteNonQuery();
                    var framePath = Path.Combine(framesDir, $"{item.MediaId}.jpg");
                    if (File.Exists(framePath))
                        File.Delete(framePath);
                }
                tx.Commit();
            }

            services.Get<MediaProbeWorker>().RetryUnavailable();
            log.Write("probe.selftest", FormattableString.Invariant($"action=reset count={items.Count}"));
            return;
        }

        if (string.Equals(action, "export", StringComparison.OrdinalIgnoreCase))
        {
            var exportRoot = context.GetExternalFilesDir(null)?.AbsolutePath;
            if (string.IsNullOrEmpty(exportRoot))
            {
                log.Write("probe.selftest", "action=export result=no_external_dir");
                return;
            }
            var exportDir = Path.Combine(exportRoot, "probe-export");
            Directory.CreateDirectory(exportDir);
            var framesDir = services.Get<AppDataPaths>().FramesDirectory;
            var copied = 0;
            foreach (var item in items)
            {
                var src = Path.Combine(framesDir, $"{item.MediaId}.jpg");
                if (!File.Exists(src))
                    continue;
                File.Copy(src, Path.Combine(exportDir, $"{item.MediaId}.jpg"), overwrite: true);
                copied++;
            }
            log.Write("probe.selftest", FormattableString.Invariant($"action=export copied={copied} total={items.Count}"));
            return;
        }

        if (string.Equals(action, "resume", StringComparison.OrdinalIgnoreCase))
        {
            var prober = services.Get<Media3MediaProber>();
            var tempDir = Path.Combine(services.Get<AppDataPaths>().Root, "probe-resume-tmp");
            Directory.CreateDirectory(tempDir);
            try
            {
                var reported = 0;
                foreach (var item in items)
                {
                    if (ct.IsCancellationRequested)
                        break;
                    var posMs = item.Tech?.Duration is { TotalMilliseconds: > 0 } d ? (long)(d.TotalMilliseconds * 0.1) : 0L;
                    var height = item.Tech?.Height is > 0 and < 540 ? item.Tech.Height.Value : 540;
                    var tempFile = Path.Combine(tempDir, $"{item.MediaId}.jpg");
                    try
                    {
                        var actualMs = await prober.CaptureFrameTimestampAsync(item.Path, tempFile, posMs, height, ct)
                            .ConfigureAwait(false);
                        if (actualMs is { } ms)
                        {
                            reported++;
                            log.Write("probe.selftest", FormattableString.Invariant($"action=resume media={item.MediaId} frame_ms={ms}"));
                        }
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        log.Write("probe.selftest", $"action=resume media={item.MediaId} failed={ex.GetType().Name}");
                    }
                }
                log.Write("probe.selftest", FormattableString.Invariant($"action=resume done={reported} total={items.Count}"));
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static List<LibraryFileEntry> FindCgA4bItems(AppServices services)
    {
        var grants = services.Get<ILocalGrantStore>().List()
            .Where(g => g.Kind == LocalGrantKind.Folder &&
                (string.Equals(g.DisplayName, "CgA4b", StringComparison.OrdinalIgnoreCase) ||
                 g.DocumentKey?.Contains("CgA4b", StringComparison.OrdinalIgnoreCase) == true))
            .Select(g => g.Id)
            .ToHashSet();

        if (grants.Count == 0)
            return [];

        var library = services.Get<ILibraryRepository>();
        var list = new List<LibraryFileEntry>();
        foreach (var kind in new[] { MediaKind.Movie, MediaKind.Tv })
        {
            foreach (var summary in library.ListTitles(kind))
            {
                var detail = library.GetTitle(summary.Id);
                if (detail is null)
                    continue;
                foreach (var file in detail.Files)
                {
                    if (!file.IsMissing &&
                        LocalFilePath.TryParse(file.Path, out var grantId, out _) &&
                        grants.Contains(grantId))
                    {
                        list.Add(file);
                    }
                }
            }
        }
        return list;
    }
}
#endif
