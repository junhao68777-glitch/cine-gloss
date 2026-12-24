using Android.App;
using Android.Content;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Infrastructure.Library;
using CineGloss.Infrastructure.Subtitles;
using CineGloss.Presentation.Player.Subtitles;
using Uri = Android.Net.Uri;

namespace CineGloss.App.Android.LocalFiles;

internal sealed class LocalMediaActions(
    Context context,
    LocalFileOpener opener,
    ILocalGrantStore grants,
    IWatchHistoryRepository history,
    AddedSubtitles addedSubtitles,
    IAppLog log)
{
    private const int PersistableGrantSoftLimit = 480;

    public async Task OpenFileAsync(
        Activity activity,
        Uri uri,
        AppServices services,
        Action<string> showMessage,
        Action? openLibrarySettings = null)
    {
        var candidate = await Task.Run(() => DocumentPicks.ReadFile(context, uri)).ConfigureAwait(false);
        if (candidate is null || !LibraryScanner.IsSupportedVideo(Path.GetExtension(candidate.FileName)))
        {
            activity.RunOnUiThread(() =>
            {
                if (!activity.IsFinishing && !activity.IsDestroyed)
                    showMessage("只支持 mkv 和 mp4 文件");
            });
            return;
        }

        string fixedPath;
        try
        {
            fixedPath = await Task.Run(() =>
            {
                TrimSingleFileGrantsIfNeeded();
                DocumentPicks.TryTakePersistablePermission(context, uri);
                return opener.Resolve(candidate);
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            log.Write("local.open_file", $"failed={ex.GetType().Name}");
            activity.RunOnUiThread(() =>
            {
                if (!activity.IsFinishing && !activity.IsDestroyed)
                    showMessage("这个文件打不开");
            });
            return;
        }

        activity.RunOnUiThread(() =>
        {
            if (!activity.IsFinishing && !activity.IsDestroyed)
                _ = services.OpenPlaybackAsync(activity, fixedPath, fromStart: false, showMessage, openLibrarySettings);
        });
    }

    public async Task AddSubtitleAsync(
        Activity activity,
        string mediaId,
        Uri uri,
        PlayerSubtitles subtitles,
        Action<string> showMessage)
    {
        string? trackId;
        try
        {
            trackId = await Task.Run(async () =>
            {
                var candidate = DocumentPicks.ReadFile(context, uri);
                if (candidate is null)
                    return null;
                var ext = Path.GetExtension(candidate.FileName);
                if (!ext.Equals(".srt", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".ass", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                using var stream = context.ContentResolver?.OpenInputStream(uri);
                if (stream is null)
                    return null;

                return await addedSubtitles.AddAsync(mediaId, candidate.FileName, stream, CancellationToken.None)
                    .ConfigureAwait(false);
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            log.Write("local.add_subtitle", $"media={mediaId} failed={ex.GetType().Name}");
            trackId = null;
        }

        activity.RunOnUiThread(() =>
        {
            if (activity.IsFinishing || activity.IsDestroyed)
                return;
            if (string.IsNullOrEmpty(trackId))
            {
                showMessage("这个字幕文件读不出来");
                return;
            }
            subtitles.ReloadAndSelect(trackId);
        });
    }

    public void TrimSingleFileGrantsIfNeeded()
    {
        var all = grants.List();
        var persistedCount = all.Count(g => !string.IsNullOrEmpty(g.SystemUri));
        if (persistedCount < PersistableGrantSoftLimit)
            return;

        var watchedByGrant = new Dictionary<long, DateTimeOffset>();
        foreach (var entry in history.List())
        {
            if (LocalFilePath.TryParse(entry.Item.Path, out var grantId, out _))
            {
                if (!watchedByGrant.TryGetValue(grantId, out var existing) || entry.Record.LastWatchedUtc > existing)
                    watchedByGrant[grantId] = entry.Record.LastWatchedUtc;
            }
        }

        var singleFiles = all
            .Where(g => g.Kind == LocalGrantKind.File && !string.IsNullOrEmpty(g.SystemUri))
            .OrderBy(g => watchedByGrant.TryGetValue(g.Id, out var lastWatched) ? lastWatched : g.AddedUtc)
            .ThenBy(g => g.Id)
            .ToArray();

        var toRelease = persistedCount - PersistableGrantSoftLimit + 1;
        for (var i = 0; i < singleFiles.Length && i < toRelease; i++)
        {
            var victim = singleFiles[i];
            DocumentPicks.TryReleasePersistablePermission(context, victim.SystemUri);
            grants.Update(victim.Id, null, victim.DocumentKey, victim.DisplayName);
            log.Write("local.grant_trim", $"grant={victim.Id}");
        }
    }
}
