using System.Text;
using Android.App;
using Android.Content;
using Android.Provider;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation.Export;
using Uri = Android.Net.Uri;

namespace CineGloss.App.Android.Player.Translate;

internal sealed class SubtitleExport(Activity activity, IAppLog log, Action<string> toast)
{
    public const int RequestCode = 4201;
    private ExportFile? pending;

    public void Begin(ExportFile file)
    {
        pending = file;
        try
        {
            using var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("application/octet-stream");
            intent.PutExtra(Intent.ExtraTitle, file.SuggestedName);
#pragma warning disable CS0618
            activity.StartActivityForResult(intent, RequestCode);
#pragma warning restore CS0618
        }
        catch
        {
            pending = null;
            log.Write("subtitle.export", $"result=failed ext={file.Extension}");
            toast("导出失败，请换一个位置再试");
        }
    }

    public bool HandleResult(int requestCode, Result resultCode, Intent? data)
    {
        if (requestCode != RequestCode)
            return false;

        var file = pending;
        pending = null;
        if (file is null)
            return true;

        if (resultCode != Result.Ok || data?.Data is not { } uri)
        {
            log.Write("subtitle.export", $"result=cancelled ext={file.Extension}");
            return true;
        }

        _ = WriteAsync(uri, file);
        return true;
    }

    private async Task WriteAsync(Uri uri, ExportFile file)
    {
        var ok = false;
        try
        {
            var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            var preamble = encoding.GetPreamble();
            var contentBytes = encoding.GetBytes(file.Content);
            var bytes = new byte[preamble.Length + contentBytes.Length];
            Buffer.BlockCopy(preamble, 0, bytes, 0, preamble.Length);
            Buffer.BlockCopy(contentBytes, 0, bytes, preamble.Length, contentBytes.Length);
            await Task.Run(() =>
            {
                using var stream = activity.ContentResolver?.OpenOutputStream(uri, "wt")
                    ?? throw new IOException("OpenOutputStream returned null");
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush();
            }).ConfigureAwait(false);
            ok = true;
        }
        catch
        {
            try
            {
                if (activity.ContentResolver is { } resolver)
                    DocumentsContract.DeleteDocument(resolver, uri);
            }
            catch
            {
                // Best-effort cleanup of empty document.
            }
        }

        log.Write("subtitle.export", $"result={(ok ? "ok" : "failed")} ext={file.Extension}");
        activity.RunOnUiThread(() =>
        {
            if (!activity.IsFinishing && !activity.IsDestroyed)
                toast(ok ? "已导出" : "导出失败，请换一个位置再试");
        });
    }
}
