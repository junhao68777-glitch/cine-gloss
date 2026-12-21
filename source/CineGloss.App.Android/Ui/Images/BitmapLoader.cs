using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;

namespace CineGloss.App.Android.Ui.Images;

internal sealed class BitmapLoader(Context context)
{
    private readonly BitmapCache cache = new(EstimateCacheSize(context));
    private readonly SemaphoreSlim decoders = new(2);

    public async Task BindAsync(string? path, int width, int height, Action<Drawable?> setImage, CancellationToken token)
    {
        if (string.IsNullOrEmpty(path) || width <= 0 || height <= 0 || token.IsCancellationRequested)
            return;

        try
        {
            var bitmap = await GetAsync(path, width, height, token);
            if (!token.IsCancellationRequested && bitmap is not null)
                setImage(new BitmapDrawable(context.Resources, bitmap));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Java.Lang.OutOfMemoryError)
        {
            // Keep the placeholder when the cached image cannot be decoded.
        }
    }

    private async Task<Bitmap?> GetAsync(string path, int width, int height, CancellationToken token)
    {
        using var key = new Java.Lang.String($"{path}|{File.GetLastWriteTimeUtc(path).Ticks}|{width}|{height}");
        if (cache.Get(key) is Bitmap existing)
            return existing;

        await decoders.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (cache.Get(key) is Bitmap cached)
                return cached;
            var bitmap = await Task.Run(() => Decode(path, width, height), token).ConfigureAwait(false);
            if (bitmap is not null)
                cache.Put(key, bitmap);
            return bitmap;
        }
        finally
        {
            decoders.Release();
        }
    }

    private static Bitmap? Decode(string path, int width, int height)
    {
        using var bounds = new BitmapFactory.Options { InJustDecodeBounds = true };
        BitmapFactory.DecodeFile(path, bounds)?.Dispose();
        var sample = 1;
        while (bounds.OutWidth / (sample * 2) >= width && bounds.OutHeight / (sample * 2) >= height)
            sample *= 2;
        using var options = new BitmapFactory.Options { InSampleSize = sample };
        return BitmapFactory.DecodeFile(path, options);
    }

    private static int EstimateCacheSize(Context context)
    {
        using var manager = context.GetSystemService(Context.ActivityService) as ActivityManager;
        return Math.Max(1, (manager?.MemoryClass ?? 128) * 1024 / 8);
    }

    private sealed class BitmapCache(int kilobytes) : LruCache(kilobytes)
    {
        protected override int SizeOf(Java.Lang.Object? key, Java.Lang.Object? value) =>
            value is Bitmap bitmap ? Math.Max(1, (bitmap.ByteCount + 1023) / 1024) : 1;
    }
}
