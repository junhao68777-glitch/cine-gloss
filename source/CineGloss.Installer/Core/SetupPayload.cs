using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace CineGloss.Installer.Core;

public sealed record PayloadManifest(int SchemaVersion, string Version, long InstalledBytes);

/// <summary>
/// The Velopack Setup.exe and a JSON manifest appended to the installer exe, followed by a 24-byte trailer:
/// ASCII "CGSETUP1", int64 LE setup length, int64 LE manifest length.
/// </summary>
public sealed class SetupPayload
{
    public const int TrailerLength = 24;
    private const int MaxManifestLength = 64 * 1024;
    private static readonly byte[] Magic = "CGSETUP1"u8.ToArray();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private SetupPayload(string sourcePath, long setupOffset, long setupLength, PayloadManifest manifest)
    {
        SourcePath = sourcePath;
        SetupOffset = setupOffset;
        SetupLength = setupLength;
        Manifest = manifest;
    }

    public string SourcePath { get; }
    public long SetupOffset { get; }
    public long SetupLength { get; }
    public PayloadManifest Manifest { get; }

    /// <summary>Returns null when the file has no valid payload.</summary>
    public static SetupPayload? Read(string path)
    {
        try
        {
            using var stream = OpenShared(path);
            if (stream.Length < TrailerLength)
                return null;
            var trailer = new byte[TrailerLength];
            stream.Seek(-TrailerLength, SeekOrigin.End);
            stream.ReadExactly(trailer);
            if (!trailer.AsSpan(0, Magic.Length).SequenceEqual(Magic))
                return null;
            var setupLength = BinaryPrimitives.ReadInt64LittleEndian(trailer.AsSpan(8));
            var manifestLength = BinaryPrimitives.ReadInt64LittleEndian(trailer.AsSpan(16));
            if (setupLength <= 0 || manifestLength <= 0 || manifestLength > MaxManifestLength ||
                setupLength > stream.Length - TrailerLength - manifestLength)
                return null;

            var manifestOffset = stream.Length - TrailerLength - manifestLength;
            var manifestBytes = new byte[manifestLength];
            stream.Seek(manifestOffset, SeekOrigin.Begin);
            stream.ReadExactly(manifestBytes);
            var manifest = JsonSerializer.Deserialize<PayloadManifest>(Encoding.UTF8.GetString(manifestBytes), JsonOptions);
            if (manifest is null || manifest.SchemaVersion != 1 || string.IsNullOrWhiteSpace(manifest.Version) ||
                manifest.InstalledBytes < 0)
                return null;
            return new SetupPayload(path, manifestOffset - setupLength, setupLength, manifest);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public async Task ExtractSetupAsync(string destinationFile, CancellationToken ct)
    {
        await using var source = OpenShared(SourcePath);
        source.Seek(SetupOffset, SeekOrigin.Begin);
        await using var target = new FileStream(destinationFile, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            1 << 20, FileOptions.Asynchronous);
        var buffer = new byte[1 << 20];
        for (var remaining = SetupLength; remaining > 0;)
        {
            var read = await source.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, remaining)), ct);
            if (read == 0)
                throw new EndOfStreamException("The installer file ended before the embedded setup.");
            await target.WriteAsync(buffer.AsMemory(0, read), ct);
            remaining -= read;
        }
    }

    private static FileStream OpenShared(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.Asynchronous);
}
