using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.Storage;

namespace CineGloss.Infrastructure.MediaServers;

public sealed class ServerImageCache(string postersDirectory, string framesDirectory, IMediaServerRepository repository)
{
    public async Task SaveAsync(IMediaServerClient client, ServerConnection connection, string serverId,
        IReadOnlyList<ServerTitleImages> titles, CancellationToken ct)
    {
        if (titles.Count == 0)
            return;
        Directory.CreateDirectory(postersDirectory);
        await Parallel.ForEachAsync(titles, DownloadOptions(ct), async (title, cancellation) =>
        {
            var poster = await DownloadTitleAsync(title, "poster", "Primary", title.Tags.Primary, 342, cancellation).ConfigureAwait(false);
            var backdrop = await DownloadTitleAsync(title, "backdrop", "Backdrop", title.Tags.Backdrop, 1280, cancellation).ConfigureAwait(false);
            var logo = await DownloadTitleAsync(title, "logo", "Logo", title.Tags.Logo, 800, cancellation).ConfigureAwait(false);
            repository.SaveTitleImages(title.TitleId, poster, backdrop, logo, SqliteMediaServerRepository.ImageSignature(title.Tags));
        }).ConfigureAwait(false);

        async Task<string?> DownloadTitleAsync(ServerTitleImages title, string label, string imageType, string? tag,
            int width, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(tag))
                return null;
            var name = ServerImageNames.Title(serverId, title.ItemId, label, tag);
            await DownloadAsync(client, connection, title.ItemId, imageType, tag, width,
                Path.Combine(postersDirectory, name), cancellation).ConfigureAwait(false);
            return name;
        }
    }

    public async Task SaveFramesAsync(IMediaServerClient client, ServerConnection connection, string serverId,
        IReadOnlyList<ServerFrameImage> frames, CancellationToken ct)
    {
        if (frames.Count == 0)
            return;
        await Parallel.ForEachAsync(frames, DownloadOptions(ct), async (frame, cancellation) =>
        {
            var name = ServerImageNames.Frame(serverId, frame.ItemId, frame.Tag);
            try
            {
                Directory.CreateDirectory(framesDirectory);
                await DownloadAsync(client, connection, frame.ItemId, frame.ImageType, frame.Tag, 480,
                    Path.Combine(framesDirectory, name), cancellation).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is MediaServerException or IOException)
            {
                return;
            }
            repository.SaveMediaFrame(frame.MediaId, name);
        }).ConfigureAwait(false);
    }

    private static ParallelOptions DownloadOptions(CancellationToken ct) =>
        new() { MaxDegreeOfParallelism = 4, CancellationToken = ct };

    private static async Task DownloadAsync(IMediaServerClient client, ServerConnection connection, string itemId,
        string imageType, string tag, int width, string path, CancellationToken ct)
    {
        if (File.Exists(path))
            return;
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var uri = client.ImageUri(connection, itemId, imageType, tag, width);
            await using var source = await client.DownloadAsync(connection, uri, ct).ConfigureAwait(false);
            await using (var destination = File.Create(temporary))
                await source.CopyToAsync(destination, ct).ConfigureAwait(false);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
