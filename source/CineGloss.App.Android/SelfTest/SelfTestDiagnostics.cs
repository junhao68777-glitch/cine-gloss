using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Android.Util;
using CineGloss.App.Android.Diagnostics;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Infrastructure.Storage;

namespace CineGloss.App.Android.SelfTest;

internal static class SelfTestDiagnostics
{
    private const string Tag = "CGSELFTEST";

    [DllImport("libc.so", EntryPoint = "abort")]
    public static extern void CrashNative();

    public static void ReportCrashes(AppServices services)
    {
        var directory = services.Get<AppDataPaths>().LogsDirectory;
        var date = services.Get<IClock>().UtcNow.ToLocalTime();
        var path = Path.Combine(directory, FormattableString.Invariant($"cinegloss-{date:yyyyMMdd}.log"));
        using var reader = new StreamReader(OpenFile(path));
        var managed = 0;
        var native = 0;
        while (reader.ReadLine() is { } line)
        {
            var eventText = line.AsSpan(line.IndexOf(' ') + 1);
            if (eventText.StartsWith("app.crash ", StringComparison.Ordinal))
                managed++;
            if (eventText.StartsWith("app.native_crash ", StringComparison.Ordinal) ||
                eventText.StartsWith("app.exit reason=crash_native ", StringComparison.Ordinal))
                native++;
        }
        Log.Info(Tag, $"crashes managed={managed} native={native}");
    }

    public static void CheckPrivacy(AppServices services)
    {
        var paths = services.Get<AppDataPaths>();
        var secrets = services.Get<ISecretStore>();
        var tokens = services.Get<IMediaServerRepository>().List()
            .Select(server => secrets.Read(MediaServerSecrets.TokenKey(server.ServerId)))
            .Append(secrets.Read(TranslationSecrets.ApiKey))
            .Append(secrets.Read(MetadataSecrets.TmdbKey))
            .OfType<string>()
            .Where(token => token.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Select(token => Encoding.UTF8.GetBytes(token))
            .ToArray();
        var archiveDirectory = Path.Combine(paths.Root, $"privacy-{Guid.NewGuid():N}");
        var privateCounts = new MatchCounts();
        var archiveCounts = new MatchCounts();
        var secretFile = Path.Combine(paths.Root, "secrets.json");
        var logsPrefix = paths.LogsDirectory + Path.DirectorySeparatorChar;
        try
        {
            foreach (var path in Directory.EnumerateFiles(paths.Root, "*", SearchOption.AllDirectories))
            {
                if (path == secretFile)
                    continue;
                using var file = OpenFile(path);
                privateCounts += Inspect(file, tokens, checkAddress: path.StartsWith(logsPrefix, StringComparison.Ordinal));
            }

            var pathToZip = LogSharing.CreateZip(paths.LogsDirectory, archiveDirectory);
            using var zip = ZipFile.OpenRead(pathToZip);
            foreach (var entry in zip.Entries)
            {
                using var entryStream = entry.Open();
                archiveCounts += Inspect(entryStream, tokens, checkAddress: true);
            }

            Log.Info(Tag, $"privacy private_token={privateCounts.Token} log_address={privateCounts.Address} " +
                $"zip_token={archiveCounts.Token} zip_address={archiveCounts.Address} tested_tokens={tokens.Length}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Warn(Tag, $"privacy=failed type={exception.GetType().Name}");
        }
        finally
        {
            if (Directory.Exists(archiveDirectory))
                Directory.Delete(archiveDirectory, recursive: true);
        }
    }

    private static FileStream OpenFile(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private static MatchCounts Inspect(Stream stream, byte[][] tokens, bool checkAddress)
    {
        ReadOnlySpan<byte> port = "8096"u8;
        var overlap = Math.Max(port.Length, tokens.Select(token => token.Length).DefaultIfEmpty().Max()) - 1;
        var buffer = new byte[32 * 1024 + overlap];
        var counts = new MatchCounts();
        var carry = 0;
        int read;
        while ((read = stream.Read(buffer.AsSpan(carry))) > 0)
        {
            var bytes = buffer.AsSpan(0, carry + read);
            // The port also covers occurrences of the full localhost:8096 marker.
            if (checkAddress)
                counts.Address += CountNewMatches(bytes, port, carry);
            foreach (var token in tokens)
                counts.Token += CountNewMatches(bytes, token, carry);
            carry = Math.Min(overlap, bytes.Length);
            bytes[^carry..].CopyTo(buffer);
        }
        return counts;
    }

    private static long CountNewMatches(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> marker, int previousBytes)
    {
        bytes = bytes[Math.Max(0, previousBytes - marker.Length + 1)..];
        var count = 0L;
        while (bytes.IndexOf(marker) is var offset && offset >= 0)
        {
            count++;
            bytes = bytes[(offset + 1)..];
        }
        return count;
    }

    private record struct MatchCounts(long Token, long Address)
    {
        public static MatchCounts operator +(MatchCounts left, MatchCounts right) =>
            new(left.Token + right.Token, left.Address + right.Address);
    }
}
