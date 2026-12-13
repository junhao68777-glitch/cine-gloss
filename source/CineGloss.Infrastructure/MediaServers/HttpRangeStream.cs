using System.Net;
using System.Net.Http.Headers;
using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.MediaServers;

public sealed class HttpRangeStream : Stream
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
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime, cancellationToken);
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

    private async Task<byte[]> FetchAsync(long start, CancellationToken ct)
    {
        var count = (int)Math.Min(blockSize, length - start);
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
        cache.Add(start, recent.AddFirst(new Block(start, bytes)));
        if (cache.Count > cachedBlocks && recent.Last is { } last)
        {
            cache.Remove(last.Value.Start);
            recent.RemoveLast();
        }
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
        cache.Clear();
        recent.Clear();
        base.Dispose(disposing);
    }

    private sealed record Block(long Start, byte[] Bytes);
}
