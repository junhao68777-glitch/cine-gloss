using CineGloss.Core.Translation.Queue;

namespace CineGloss.Presentation.Library;

public sealed class TranslationStatusCache : IDisposable
{
    private readonly TranslationQueue queue;
    private readonly Func<string, VideoTranslationStatus> compute;
    private readonly object gate = new();
    private readonly Dictionary<string, VideoTranslationStatus> entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> itemVersions = new(StringComparer.Ordinal);
    private long globalVersion;
    private bool disposed;

    public TranslationStatusCache(TranslationQueue queue, Func<string, VideoTranslationStatus> compute)
    {
        this.queue = queue ?? throw new ArgumentNullException(nameof(queue));
        this.compute = compute ?? throw new ArgumentNullException(nameof(compute));
        queue.Changed += OnQueueChanged;
    }

    public VideoTranslationStatus Of(string mediaId)
    {
        ArgumentNullException.ThrowIfNull(mediaId);
        long startGlobal;
        long startItem;
        lock (gate)
        {
            if (entries.TryGetValue(mediaId, out var cached))
                return cached;
            startGlobal = globalVersion;
            itemVersions.TryGetValue(mediaId, out startItem);
        }

        var value = compute(mediaId);

        lock (gate)
        {
            if (globalVersion == startGlobal)
            {
                itemVersions.TryGetValue(mediaId, out var currentItem);
                if (currentItem == startItem)
                    entries[mediaId] = value;
            }
        }
        return value;
    }

    public void Clear()
    {
        lock (gate)
        {
            globalVersion++;
            entries.Clear();
            itemVersions.Clear();
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
        }
        queue.Changed -= OnQueueChanged;
    }

    private void OnQueueChanged(object? sender, TranslationChanged e)
    {
        lock (gate)
        {
            if (disposed)
                return;
            entries.Remove(e.MediaId);
            itemVersions.TryGetValue(e.MediaId, out var v);
            itemVersions[e.MediaId] = v + 1;
        }
    }
}
