using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.Subtitles;

namespace CineGloss.Infrastructure.MediaServers;

public sealed class HttpRangeStream : Stream, IRangePrefetch
{
    private readonly HttpMessageInvoker http;
    private readonly Uri uri;
    private readonly IReadOnlyList<KeyValuePair<string, string>> headers;
    private readonly long length;
    private readonly int blockSize;
    private readonly int cachedBlocks;
    private readonly CancellationToken lifetime;
    private readonly Dictionary<long, LinkedListNode<Block>> cache = [];
    private readonly LinkedList<Block> recent = [];
    private ConcurrentDictionary<long, byte[]>? smallBlocks;
    private int smallBlockSize;
    private long position;
    private bool disposed;

    public HttpRangeStream(HttpMessageInvoker http, Uri uri, IReadOnlyList<KeyValuePair<string, string>> headers,
        long length, int blockSize = 1 << 20, int cachedBlocks = 16, CancellationToken lifetime = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(blockSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cachedBlocks);
        this.http = http;
        this.uri = uri;
        this.headers = headers;
        this.length = length;
        this.blockSize = blockSize;
        this.cachedBlocks = cachedBlocks;
        this.lifetime = lifetime;
    }

    public override bool CanRead => !disposed;
    public override bool CanSeek => !disposed;
    public override bool CanWrite => false;
    public override long Length => length;
    public override long Position { get => position; set => Seek(value, SeekOrigin.Begin); }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (buffer.IsEmpty || position >= length)
            return 0;
        lifetime.ThrowIfCancellationRequested();
        if (smallBlocks is { } blocks && smallBlockSize > 0)
        {
            var smallStart = position / smallBlockSize * smallBlockSize;
            var smallBytes = blocks.TryGetValue(smallStart, out var existing)
                ? existing
                : blocks.GetOrAdd(smallStart, FetchSmallBlock(smallStart, smallBlockSize, lifetime));
            return Copy(smallBytes, smallStart, buffer);
        }
        var total = 0;
        while (total < buffer.Length && position < length)
        {
            lifetime.ThrowIfCancellationRequested();
            var start = position / blockSize * blockSize;
            var data = FindBlock(start) ?? FetchAsync(start, lifetime).GetAwaiter().GetResult();
            total += Copy(data, start, buffer[total..]);
        }
        return total;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (buffer.IsEmpty || position >= length)
            return 0;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime, cancellationToken);
        linked.Token.ThrowIfCancellationRequested();
        if (smallBlocks is { } blocks && smallBlockSize > 0)
        {
            var smallStart = position / smallBlockSize * smallBlockSize;
            if (!blocks.TryGetValue(smallStart, out var smallBytes))
            {
                var count = (int)Math.Min(smallBlockSize, length - smallStart);
                smallBytes = await DownloadRangeAsync(smallStart, count, linked.Token).ConfigureAwait(false);
                blocks[smallStart] = smallBytes;
            }
            return Copy(smallBytes, smallStart, buffer.Span);
        }
        var total = 0;
        while (total < buffer.Length && position < length)
        {
            linked.Token.ThrowIfCancellationRequested();
            var start = position / blockSize * blockSize;
            var data = FindBlock(start) ?? await FetchAsync(start, linked.Token).ConfigureAwait(false);
            total += Copy(data, start, buffer.Span[total..]);
        }
        return total;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    private int Copy(byte[] bytes, long start, Span<byte> destination)
    {
        var offset = (int)(position - start);
        var count = Math.Min(destination.Length, bytes.Length - offset);
        bytes.AsSpan(offset, count).CopyTo(destination);
        position += count;
        return count;
    }

    private byte[]? FindBlock(long start)
    {
        if (!cache.TryGetValue(start, out var node))
            return null;
        recent.Remove(node);
        recent.AddFirst(node);
        return node.Value.Bytes;
    }

    private byte[] FetchSmallBlock(long start, int size, CancellationToken ct)
    {
        var count = (int)Math.Min(size, length - start);
        return DownloadRangeAsync(start, count, ct).GetAwaiter().GetResult();
    }

    public async Task PrefetchSmallBlocksAsync(IReadOnlyList<long> offsets, int prefetchBlockSize, int maxConcurrency,
        CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prefetchBlockSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConcurrency);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime, ct);

        var targets = new HashSet<long>();
        foreach (var offset in offsets)
        {
            if (offset >= 0 && offset < length)
                targets.Add(offset / prefetchBlockSize * prefetchBlockSize);
        }
        if (targets.Count == 0)
        {
            smallBlocks = null;
            smallBlockSize = 0;
            return;
        }

        var fetched = new ConcurrentDictionary<long, byte[]>();
        var previous = smallBlocks;
        var previousSize = smallBlockSize;
        var missing = new List<long>(targets.Count);
        foreach (var start in targets)
        {
            if (previous is not null && previousSize == prefetchBlockSize && previous.TryGetValue(start, out var existing))
                fetched[start] = existing;
            else
                missing.Add(start);
        }

        if (missing.Count > 0)
        {
            await Parallel.ForEachAsync(missing,
                new ParallelOptions { MaxDegreeOfParallelism = maxConcurrency, CancellationToken = linked.Token },
                async (start, token) =>
                {
                    var count = (int)Math.Min(prefetchBlockSize, length - start);
                    fetched[start] = await DownloadRangeAsync(start, count, token).ConfigureAwait(false);
                }).ConfigureAwait(false);
        }

        smallBlockSize = prefetchBlockSize;
        smallBlocks = fetched;
    }

    public void ClearPrefetchedBlocks()
    {
        smallBlocks = null;
        smallBlockSize = 0;
    }

    private async Task<byte[]> FetchAsync(long start, CancellationToken ct)
    {
        var count = (int)Math.Min(blockSize, length - start);
        var bytes = await DownloadRangeAsync(start, count, ct).ConfigureAwait(false);
        cache.Add(start, recent.AddFirst(new Block(start, bytes)));
        if (cache.Count > cachedBlocks && recent.Last is { } last)
        {
            cache.Remove(last.Value.Start);
            recent.RemoveLast();
        }
        return bytes;
    }

    private async Task<byte[]> DownloadRangeAsync(long start, int count, CancellationToken ct)
    {
        var end = start + count - 1;
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Range = new RangeHeaderValue(start, end);
        foreach (var (key, value) in headers)
            request.Headers.TryAddWithoutValidation(key, value);
        using var response = http is HttpClient client
            ? await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false)
            : await http.SendAsync(request, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new MediaServerException(MediaServerError.Unauthorized);
        var range = response.Content.Headers.ContentRange;
        if (response.StatusCode != HttpStatusCode.PartialContent || range?.From != start || range.To != end)
            throw new IOException("Range request not honoured.");

        using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        readTimeout.CancelAfter(TimeSpan.FromSeconds(30));
        await using var stream = await response.Content.ReadAsStreamAsync(readTimeout.Token).ConfigureAwait(false);
        var bytes = new byte[count];
        await stream.ReadExactlyAsync(bytes, readTimeout.Token).ConfigureAwait(false);
        return bytes;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var next = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked(position + offset),
            SeekOrigin.End => checked(length + offset),
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        if (next < 0)
            throw new IOException("Cannot seek before the start of the stream.");
        return position = next;
    }

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    protected override void Dispose(bool disposing)
    {
        disposed = true;
        smallBlocks = null;
        smallBlockSize = 0;
        cache.Clear();
        recent.Clear();
        base.Dispose(disposing);
    }

    private sealed record Block(long Start, byte[] Bytes);
}
