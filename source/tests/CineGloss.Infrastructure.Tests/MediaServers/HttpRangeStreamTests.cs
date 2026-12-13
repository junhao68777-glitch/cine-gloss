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

    internal sealed class RangeHandler(byte[] data, HttpStatusCode status = HttpStatusCode.PartialContent) : HttpMessageHandler
    {
        public int Requests { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            var range = Assert.Single(request.Headers.Range!.Ranges);
            var start = (int)range.From!.Value;
            var end = (int)range.To!.Value;
            var content = new ByteArrayContent(data[start..(end + 1)]);
            content.Headers.ContentRange = new ContentRangeHeaderValue(start, end, data.Length);
            return Task.FromResult(new HttpResponseMessage(status) { Content = content });
        }
    }
}
