using System.IO.Compression;
using Android.Content;
using AndroidX.Core.Content;

namespace CineGloss.App.Android.Diagnostics;

internal static class LogSharing
{
    public static Intent CreateShareIntent(Context context, string logsDirectory)
    {
        var outputDirectory = Path.Combine(context.CacheDir!.AbsolutePath, "share");
        var archive = CreateZip(logsDirectory, outputDirectory);
        using var file = new Java.IO.File(archive);
        var uri = FileProvider.GetUriForFile(context, "com.cinegloss.app.files", file);
        var send = new Intent(Intent.ActionSend);
        send.SetType("application/zip");
        send.PutExtra(Intent.ExtraStream, uri);
        send.ClipData = ClipData.NewRawUri("CineGloss logs", uri);
        send.AddFlags(ActivityFlags.GrantReadUriPermission);
        var chooser = Intent.CreateChooser(send, "分享日志") ?? send;
        chooser.AddFlags(ActivityFlags.GrantReadUriPermission);
        return chooser;
    }

    public static string CreateZip(string logsDirectory, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        foreach (var oldArchive in Directory.EnumerateFiles(outputDirectory, "*.zip"))
            File.Delete(oldArchive);

        var archive = Path.Combine(outputDirectory, $"cinegloss-logs-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        using var output = new FileStream(archive, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var zip = new ZipArchive(output, ZipArchiveMode.Create);
        foreach (var path in Directory.EnumerateFiles(logsDirectory, "*.log"))
        {
            var entry = zip.CreateEntry(Path.GetFileName(path));
            using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var destination = entry.Open();
            source.CopyTo(destination);
        }

        return archive;
    }
}
