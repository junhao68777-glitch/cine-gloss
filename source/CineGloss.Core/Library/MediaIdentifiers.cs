namespace CineGloss.Core.Library;

public interface IMediaIdentifier
{
    int Version { get; }
    ValueTask<MediaIdentification?> IdentifyAsync(MediaFileInfo file, CancellationToken ct);
}

public sealed class FileNameMediaIdentifier : IMediaIdentifier
{
    public int Version => FileNameIdentifier.Version;

    public ValueTask<MediaIdentification?> IdentifyAsync(MediaFileInfo file, CancellationToken ct) =>
        ValueTask.FromResult(FileNameIdentifier.Identify(file.Path));
}

public sealed class MediaIdentifierChain(IReadOnlyList<IMediaIdentifier> identifiers) : IMediaIdentifier
{
    public int Version { get; } = identifiers.Sum(identifier => identifier.Version);

    public async ValueTask<MediaIdentification?> IdentifyAsync(MediaFileInfo file, CancellationToken ct)
    {
        foreach (var identifier in identifiers)
        {
            ct.ThrowIfCancellationRequested();
            var result = await identifier.IdentifyAsync(file, ct);
            if (result is not null)
                return result;
        }
        return null;
    }
}
