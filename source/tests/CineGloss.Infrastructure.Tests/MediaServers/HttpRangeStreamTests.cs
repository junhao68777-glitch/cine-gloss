using System.Net;
using System.Net.Http.Headers;
using CineGloss.Core.MediaServers;
using CineGloss.Infrastructure.MediaServers;
using Xunit;

namespace CineGloss.Infrastructure.Tests.MediaServers;

public sealed class HttpRangeStreamTests
{
    [Fact]
    public async Task Reads_across_block_boundaries_and_reuses_cache()
    {
        byte[] data = [0, 1, 2, 3, 4, 5, 6, 7];
        var handler = new RangeHandler(data);
        using var http = new HttpMessageInvoker(handler);
        using var stream = new HttpRangeStream(http, new Uri("http://nas.invalid/stream"), [], data.Length, 4);
        stream.Position = 2;
        var bytes = new byte[5];
        Assert.Equal(5, await stream.ReadAsync(bytes, TestContext.Current.CancellationToken));
        Assert.Equal(data[2..7], bytes);
        stream.Position = 1;
        Assert.Equal(1, stream.ReadByte());
        Assert.Equal(2, handler.Requests);
        stream.Position = 12;
        Assert.Equal(0, stream.Read(bytes));
    }

    [Fact]
    public void Rejects_full_response_to_range_request()
    {
        using var http = new HttpMessageInvoker(new RangeHandler([0], HttpStatusCode.OK));
        using var stream = new HttpRangeStream(http, new Uri("http://nas.invalid/stream"), [], 1);
        Assert.Throws<IOException>(() => stream.ReadByte());
    }

    [Fact]
    public void Maps_401_to_unauthorized()
    {
        using var http = new HttpMessageInvoker(new RangeHandler([0], HttpStatusCode.Unauthorized));
        using var stream = new HttpRangeStream(http, new Uri("http://nas.invalid/stream"), [], 1);
        Assert.Equal(MediaServerError.Unauthorized, Assert.Throws<MediaServerException>(() => stream.ReadByte()).Error);
    }

    [Fact]
    public async Task Prefetch_small_blocks_deduplicates_short_reads_and_misses_use_small_block()
    {
        var ct = TestContext.Current.CancellationToken;
        var data = Enumerable.Range(0, 64).Select(i => (byte)i).ToArray();
        var handler = new RangeHandler(data);
        using var http = new HttpMessageInvoker(handler);
        using var stream = new HttpRangeStream(http, new Uri("http://nas.invalid/stream"), [], data.Length, blockSize: 16);

        await stream.PrefetchSmallBlocksAsync([1, 3, 18, 63, 100], prefetchBlockSize: 4, maxConcurrency: 4, ct);
        Assert.Equal(3, handler.Requests);
        Assert.Equal(12, handler.Bytes);

        // Hit returns the prefetched 4-byte block immediately.
        stream.Position = 0;
        var head = new byte[4];
        Assert.Equal(4, stream.Read(head));
        Assert.Equal(data[0..4], head);
        Assert.Equal(3, handler.Requests);

        // Crossing block boundary returns a short read instead of pulling a full 16-byte block.
        stream.Position = 17;
        var span = new byte[6];
        Assert.Equal(3, stream.Read(span));
        Assert.Equal(data[17..20], span[..3]);
        Assert.Equal(3, handler.Requests);

        // Miss while prefetch is active fetches a 4-byte small block, not the 16-byte blockSize.
        var tail = new byte[6];
        Assert.Equal(4, stream.Read(tail));
        Assert.Equal(data[20..24], tail[..4]);
        Assert.Equal(4, handler.Requests);
        Assert.Equal(16, handler.Bytes);

        // Async path follows the same short-read and small-block miss contract.
        stream.Position = 24;
        var asyncBuf = new byte[6];
        Assert.Equal(4, await stream.ReadAsync(asyncBuf, ct));
        Assert.Equal(data[24..28], asyncBuf[..4]);
        Assert.Equal(5, handler.Requests);
        Assert.Equal(20, handler.Bytes);

        // After clearing prefetch, normal 16-byte block caching resumes.
        stream.ClearPrefetchedBlocks();
        stream.Position = 2;
        Assert.Equal(2, stream.ReadByte());
        Assert.Equal(6, handler.Requests);
        Assert.Equal(36, handler.Bytes);
    }

    internal sealed class RangeHandler(byte[] data, HttpStatusCode status = HttpStatusCode.PartialContent) : HttpMessageHandler
    {
        private int requests;
        private long bytes;
        public int Requests => requests;
        public long Bytes => bytes;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var range = Assert.Single(request.Headers.Range!.Ranges);
            var start = (int)range.From!.Value;
            var end = (int)range.To!.Value;
            var length = end - start + 1;
            Interlocked.Increment(ref requests);
            Interlocked.Add(ref bytes, length);
            var content = new ByteArrayContent(data[start..(end + 1)]);
            content.Headers.ContentRange = new ContentRangeHeaderValue(start, end, data.Length);
            return Task.FromResult(new HttpResponseMessage(status) { Content = content });
        }
    }
}
