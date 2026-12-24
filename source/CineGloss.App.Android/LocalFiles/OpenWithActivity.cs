using Android.App;
using Android.Content;
using Android.OS;
using Android.Systems;
using Android.Widget;
using CineGloss.App.Android.Playback;
using CineGloss.App.Android.Player;
using CineGloss.Core.Abstractions;
using CineGloss.Infrastructure.Library;
using CineGloss.Presentation.Playback;
using Uri = Android.Net.Uri;

namespace CineGloss.App.Android.LocalFiles;

[Activity(
    Name = "com.cinegloss.app.OpenWithActivity",
    Exported = true,
    TaskAffinity = "",
    ExcludeFromRecents = true,
    Theme = "@android:style/Theme.Translucent.NoTitleBar")]
[IntentFilter(
    [Intent.ActionView],
    Categories = [Intent.CategoryDefault],
    DataScheme = "content",
    DataMimeType = "video/mp4")]
[IntentFilter(
    [Intent.ActionView],
    Categories = [Intent.CategoryDefault],
    DataScheme = "content",
    DataMimeType = "video/x-matroska")]
[IntentFilter(
    [Intent.ActionView],
    Categories = [Intent.CategoryDefault],
    DataScheme = "content",
    DataMimeType = "video/matroska")]
[IntentFilter(
    [Intent.ActionView],
    Categories = [Intent.CategoryDefault],
    DataScheme = "content",
    DataMimeType = "application/x-matroska")]
public sealed class OpenWithActivity : Activity
{
    private const string CannotOpenMessage = "这个文件打不开，请在应用里用“打开文件”选择它";

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        var intent = Intent;
        var uri = intent?.Data;
        if (intent?.Action != global::Android.Content.Intent.ActionView || uri is null ||
            !string.Equals(uri.Scheme, "content", StringComparison.OrdinalIgnoreCase))
        {
            ShowErrorAndFinish();
            return;
        }

        var canPersist = (intent.Flags & ActivityFlags.GrantPersistableUriPermission) != 0;
        var services = MainApplication.Services;
        var host = services.Get<PlayerHost>();
        if (host.Current is not null)
        {
            using var forward = new Intent(this, typeof(PlayerActivity));
            forward.SetData(uri);
            forward.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.SingleTop | ActivityFlags.NewTask);
            forward.PutExtra("switch_open_with", true);
            try
            {
                StartActivity(forward);
            }
            catch (Exception ex)
            {
                services.Get<IAppLog>().Write("local.open_with", $"forward_failed={ex.GetType().Name}");
                ShowErrorAndFinish();
                return;
            }
            Finish();
            return;
        }

        _ = OpenAsync(uri, canPersist, services);
    }

    private async Task OpenAsync(Uri uri, bool canPersist, AppServices services)
    {
        var log = services.Get<IAppLog>();
        LocalFileCandidate? candidate;
        bool seekable;
        try
        {
            (candidate, seekable) = await Task.Run(() => InspectUri(uri)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            log.Write("local.open_with", $"inspect_failed={ex.GetType().Name}");
            RunOnUiThread(ShowErrorAndFinish);
            return;
        }

        if (candidate is null || !seekable || !LibraryScanner.IsSupportedVideo(Path.GetExtension(candidate.FileName)))
        {
            log.Write("local.open_with", $"rejected seekable={seekable} has_candidate={candidate is not null}");
            RunOnUiThread(ShowErrorAndFinish);
            return;
        }

        string fixedPath;
        try
        {
            fixedPath = await Task.Run(() =>
            {
                var actions = services.Get<LocalMediaActions>();
                actions.TrimSingleFileGrantsIfNeeded();
                if (canPersist)
                    DocumentPicks.TryTakePersistablePermission(this, uri);
                return services.Get<LocalFileOpener>().Resolve(candidate);
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            log.Write("local.open_with", $"resolve_failed={ex.GetType().Name}");
            RunOnUiThread(ShowErrorAndFinish);
            return;
        }

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RunOnUiThread(async () =>
        {
            try
            {
                if (IsFinishing || IsDestroyed)
                {
                    tcs.TrySetResult();
                    return;
                }

                await services.Get<LocalGrantStates>().VerifyAsync(fixedPath);
                if (IsFinishing || IsDestroyed)
                {
                    tcs.TrySetResult();
                    return;
                }

                var launch = services.Get<PlaybackLauncher>().Prepare(fixedPath, fromStart: false);
                if (launch is not LaunchResult.Ready ready)
                {
                    log.Write("local.open_with", $"launch={launch.GetType().Name}");
                    ShowErrorAndFinish();
                    tcs.TrySetResult();
                    return;
                }

                var host = services.Get<PlayerHost>();
                await host.BeginAsync(ready.Session);
                if (IsFinishing || IsDestroyed)
                {
                    await host.CloseAsync();
                    tcs.TrySetResult();
                    return;
                }

                using var playerIntent = new Intent(this, typeof(PlayerActivity));
                playerIntent.SetData(uri);
                playerIntent.AddFlags(ActivityFlags.GrantReadUriPermission);
                playerIntent.PutExtra("media_path", fixedPath);
                playerIntent.PutExtra("from_start", false);
                playerIntent.PutExtra("from_open_with", true);
                StartActivity(playerIntent);
                Finish();
                tcs.TrySetResult();
            }
            catch (Exception ex)
            {
                log.Write("local.open_with", $"open_failed={ex.GetType().Name}");
                ShowErrorAndFinish();
                tcs.TrySetResult();
            }
        });
        await tcs.Task.ConfigureAwait(false);
    }

    private (LocalFileCandidate? Candidate, bool Seekable) InspectUri(Uri uri)
    {
        var candidate = DocumentPicks.ReadFile(this, uri);
        if (candidate is null)
            return (null, false);

        using var pfd = ContentResolver?.OpenFileDescriptor(uri, "r");
        if (pfd?.FileDescriptor is not { } fd)
            return (candidate, false);

        var seekable = false;
        try
        {
            var end = Os.Lseek(fd, 0, OsConstants.SeekEnd);
            seekable = end > 0;
            if (seekable)
                Os.Lseek(fd, 0, OsConstants.SeekSet);
        }
        catch (ErrnoException)
        {
            seekable = false;
        }
        catch (Java.Lang.Exception)
        {
            seekable = false;
        }

        if (candidate.LastWriteUtc is null)
        {
            try
            {
                var stat = Os.Fstat(fd);
                if (stat is not null && stat.StMtime > 0)
                    candidate = candidate with { LastWriteUtc = DateTimeOffset.FromUnixTimeSeconds(stat.StMtime) };
            }
            catch (Java.Lang.Exception)
            {
                // Keep null when fstat does not supply a valid mtime.
            }
        }

        return (candidate, seekable);
    }

    private void ShowErrorAndFinish()
    {
        Toast.MakeText(ApplicationContext ?? this, CannotOpenMessage, ToastLength.Long)?.Show();
        Finish();
    }
}
