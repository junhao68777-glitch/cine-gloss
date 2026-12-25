using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;
using CineGloss.Infrastructure.Metadata;

namespace CineGloss.App.Android.Ui.Images;

internal sealed class RemoteThumbnails : IDisposable
{
    private const int MaxBytes = 1024 * 1024;
    private const int MaxCacheKb = 4 * 1024;

    private readonly Context context;
    private readonly HttpClient client;
    private readonly SemaphoreSlim concurrency = new(4, 4);
    private readonly BitmapCache cache = new(MaxCacheKb);

    public RemoteThumbnails(Context context, HttpMessageHandler? handler = null)
    {
        this.context = context;
        client = new HttpClient(handler ?? TmdbMetadataProvider.CreateHandler(), disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
    }

    public async Task BindAsync(string? url, Action<Drawable?> apply, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url) || ct.IsCancellationRequested)
            return;

        try
        {
            var bitmap = await LoadAsync(url, ct).ConfigureAwait(false);
            if (bitmap is null || ct.IsCancellationRequested)
                return;
            var drawable = new BitmapDrawable(context.Resources, bitmap);
            apply(drawable);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            // Keep placeholder when thumbnail fails to fetch or decode.
        }
    }

    private async Task<Bitmap?> LoadAsync(string url, CancellationToken ct)
    {
        using var key = new Java.Lang.String(url);
        if (cache.Get(key) is Bitmap cached && !cached.IsRecycled)
            return cached;

        await concurrency.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (cache.Get(key) is Bitmap existing && !existing.IsRecycled)
                return existing;

            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return null;
            if (response.Content.Headers.ContentLength is > MaxBytes)
                return null;

            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var bytes = await ReadLimitedAsync(stream, MaxBytes, ct).ConfigureAwait(false);
            if (bytes is null || bytes.Length == 0)
                return null;

            var bitmap = await Task.Run(() => BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length), ct).ConfigureAwait(false);
            if (bitmap is not null)
                cache.Put(key, bitmap);
            return bitmap;
        }
        finally
        {
            concurrency.Release();
        }
    }

    private static async Task<byte[]?> ReadLimitedAsync(Stream stream, int maxBytes, CancellationToken ct)
    {
        using var memory = new MemoryStream();
        var buffer = new byte[16 * 1024];
        var total = 0;
        while (true)
        {
            var read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false);
            if (read <= 0)
                return memory.ToArray();
            total += read;
            if (total > maxBytes)
                return null;
            memory.Write(buffer, 0, read);
        }
    }

    public void Dispose()
    {
        client.Dispose();
        concurrency.Dispose();
        cache.EvictAll();
    }

    private sealed class BitmapCache(int kilobytes) : LruCache(kilobytes)
    {
        protected override int SizeOf(Java.Lang.Object? key, Java.Lang.Object? value) =>
            value is Bitmap bitmap ? Math.Max(1, (bitmap.ByteCount + 1023) / 1024) : 1;
    }
}
