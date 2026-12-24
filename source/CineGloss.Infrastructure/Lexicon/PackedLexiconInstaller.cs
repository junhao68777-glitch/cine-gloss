using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;

namespace CineGloss.Infrastructure.Lexicon;

public sealed record PackedLexiconInfo(long Bytes, string Sha256)
{
    public static PackedLexiconInfo Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var parts = text.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 ||
            !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var bytes) ||
            bytes <= 0 ||
            parts[1].Length != 64 ||
            !parts[1].All(Uri.IsHexDigit))
            throw new FormatException("Invalid packed lexicon info.");

        return new PackedLexiconInfo(bytes, parts[1].ToLowerInvariant());
    }

    public string FileName => $"dict-{Sha256[..8].ToLowerInvariant()}.db";
}

public enum PackedLexiconResult { AlreadyInstalled, Installed, NotEnoughSpace, Corrupt }

public static class PackedLexiconInstaller
{
    public const long FreeSpaceMarginBytes = 16L * 1024 * 1024;
    private const int BufferSize = 64 * 1024;

    public static async Task<PackedLexiconResult> InstallAsync(
        PackedLexiconInfo info,
        Func<Stream> openCompressed,
        string directory,
        Func<long> availableBytes,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(openCompressed);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(availableBytes);

        var finalPath = Path.Combine(directory, info.FileName);
        if (File.Exists(finalPath) && new FileInfo(finalPath).Length == info.Bytes)
            return PackedLexiconResult.AlreadyInstalled;

        Directory.CreateDirectory(directory);
        DeleteStaleFiles(directory, info.FileName);

        var required = checked(info.Bytes + FreeSpaceMarginBytes);
        if (availableBytes() < required)
            return PackedLexiconResult.NotEnoughSpace;

        var expectedHash = info.Sha256.ToLowerInvariant();
        var partPath = finalPath + ".part";
        try
        {
            var totalBytes = 0L;
            string actualHash;
            using (var compressed = openCompressed())
            using (var gzip = new GZipStream(compressed, CompressionMode.Decompress))
            using (var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            using (var output = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, FileOptions.SequentialScan))
            {
                var buffer = new byte[BufferSize];
                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    int read;
                    try
                    {
                        read = await gzip.ReadAsync(buffer, ct).ConfigureAwait(false);
                    }
                    catch (InvalidDataException)
                    {
                        output.Dispose();
                        TryDelete(partPath);
                        return PackedLexiconResult.Corrupt;
                    }

                    if (read == 0)
                        break;

                    totalBytes += read;
                    if (totalBytes > info.Bytes)
                    {
                        output.Dispose();
                        TryDelete(partPath);
                        return PackedLexiconResult.Corrupt;
                    }

                    hasher.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                }

                if (totalBytes != info.Bytes)
                {
                    output.Dispose();
                    TryDelete(partPath);
                    return PackedLexiconResult.Corrupt;
                }

                actualHash = Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
                if (!string.Equals(actualHash, expectedHash, StringComparison.Ordinal))
                {
                    output.Dispose();
                    TryDelete(partPath);
                    return PackedLexiconResult.Corrupt;
                }

                await output.FlushAsync(ct).ConfigureAwait(false);
                output.Flush(flushToDisk: true);
            }

            File.Move(partPath, finalPath, overwrite: true);
            return PackedLexiconResult.Installed;
        }
        catch
        {
            TryDelete(partPath);
            throw;
        }
    }

    private static void DeleteStaleFiles(string directory, string currentFileName)
    {
        foreach (var path in Directory.EnumerateFiles(directory, "dict-*.db"))
        {
            if (!string.Equals(Path.GetFileName(path), currentFileName, StringComparison.Ordinal))
                TryDelete(path);
        }

        foreach (var path in Directory.EnumerateFiles(directory, "*.part"))
            TryDelete(path);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best-effort cleanup of temp/stale files.
        }
    }
}
