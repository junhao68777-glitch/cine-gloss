using System.Security.Cryptography;
using System.Text;
using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.Storage;

namespace CineGloss.Infrastructure.MediaServers;

public sealed class ServerImageCache(string postersDirectory, IMediaServerRepository repository)
{
    public async Task SaveAsync(IMediaServerClient client, ServerConnection connection, string serverId,
        IReadOnlyList<ServerTitleImages> titles, CancellationToken ct)
    {
        if (titles.Count == 0)
            return;
        Directory.CreateDirectory(postersDirectory);
        await Parallel.ForEachAsync(titles, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct },
            async (title, cancellation) =>
            {
                var poster = await DownloadAsync(title, "poster", "Primary", title.Tags.Primary, 342, cancellation).ConfigureAwait(false);
                var backdrop = await DownloadAsync(title, "backdrop", "Backdrop", title.Tags.Backdrop, 1280, cancellation).ConfigureAwait(false);
                var logo = await DownloadAsync(title, "logo", "Logo", title.Tags.Logo, 800, cancellation).ConfigureAwait(false);
                repository.SaveTitleImages(title.TitleId, poster, backdrop, logo, SqliteMediaServerRepository.ImageSignature(title.Tags));
            }).ConfigureAwait(false);

        async Task<string?> DownloadAsync(ServerTitleImages title, string label, string imageType, string? tag, int width, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(tag))
                return null;
            var name = $"srv-{SafeSegment(serverId)}-{SafeSegment(title.ItemId)}-{label}-{SafeSegment(tag)}.jpg";
            var path = Path.Combine(postersDirectory, name);
            if (File.Exists(path))
                return name;
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var uri = client.ImageUri(connection, title.ItemId, imageType, tag, width);
                await using var source = await client.DownloadAsync(connection, uri, cancellation).ConfigureAwait(false);
                await using (var destination = File.Create(temporary))
                    await source.CopyToAsync(destination, cancellation).ConfigureAwait(false);
                File.Move(temporary, path, overwrite: true);
                return name;
            }
            finally
            {
                File.Delete(temporary);
            }
        }
    }

    private static string SafeSegment(string value) => value.Length is > 0 and <= 64 &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-')
        ? value : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
