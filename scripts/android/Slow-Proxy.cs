#:property TargetFramework=net10.0
#:property Nullable=enable
#:property ImplicitUsings=enable
#:property PublishAot=false

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

string? controlPath = null;
var listenPort = 8097;
var targetPort = 8096;

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--control" when i + 1 < args.Length:
            controlPath = Path.GetFullPath(args[++i]);
            break;
        case "--listen" when i + 1 < args.Length && int.TryParse(args[++i], out var lp):
            listenPort = lp;
            break;
        case "--target" when i + 1 < args.Length && int.TryParse(args[++i], out var tp):
            targetPort = tp;
            break;
    }
}

var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
ControlState ReadControl()
{
    if (string.IsNullOrEmpty(controlPath) || !File.Exists(controlPath))
        return ControlState.Default;
    try
    {
        using var fs = new FileStream(controlPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return JsonSerializer.Deserialize<ControlState>(fs, jsonOptions) ?? ControlState.Default;
    }
    catch
    {
        return ControlState.Default;
    }
}

var boundedRangeRegex = new Regex(@"^bytes=\d+-\d+$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
var activeRequests = new ConcurrentDictionary<long, CancellationTokenSource>();
long nextId = 0;

using var handler = new SocketsHttpHandler
{
    AllowAutoRedirect = false,
    AutomaticDecompression = DecompressionMethods.None,
    UseCookies = false,
    PooledConnectionLifetime = TimeSpan.FromMinutes(2)
};
using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
using var listener = new HttpListener();
listener.Prefixes.Add($"http://127.0.0.1:{listenPort}/");
listener.Start();
Console.WriteLine($"proxy listening 127.0.0.1:{listenPort} -> 127.0.0.1:{targetPort}");

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    shutdown.Cancel();
    listener.Stop();
};

var watcher = Task.Run(async () =>
{
    while (!shutdown.IsCancellationRequested)
    {
        var ctl = ReadControl();
        if (ctl.Offline)
        {
            foreach (var pair in activeRequests)
                pair.Value.Cancel();
        }
        try { await Task.Delay(200, shutdown.Token); }
        catch (OperationCanceledException) { break; }
    }
});

while (!shutdown.IsCancellationRequested)
{
    HttpListenerContext ctx;
    try
    {
        ctx = await listener.GetContextAsync();
    }
    catch (HttpListenerException) { break; }
    catch (ObjectDisposedException) { break; }

    var id = Interlocked.Increment(ref nextId);
    _ = Task.Run(() => HandleAsync(ctx, id));
}

await watcher;
return 0;

async Task HandleAsync(HttpListenerContext ctx, long id)
{
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
    activeRequests[id] = cts;
    var req = ctx.Request;
    var res = ctx.Response;
    long sent = 0;
    var statusCode = 0;

    try
    {
        var control = ReadControl();
        var rangeHeader = req.Headers["Range"];
        var isBoundedRange = !string.IsNullOrEmpty(rangeHeader) && boundedRangeRegex.IsMatch(rangeHeader.Trim());

        if (control.Offline || (control.FailBoundedRange && isBoundedRange))
        {
            res.Abort();
            Console.WriteLine($"aborted bounded={isBoundedRange} offline={control.Offline}");
            return;
        }

        if (control.DelaySeconds > 0)
            await Task.Delay(TimeSpan.FromSeconds(control.DelaySeconds), cts.Token);

        control = ReadControl();
        if (control.Offline || (control.FailBoundedRange && isBoundedRange))
        {
            res.Abort();
            Console.WriteLine($"aborted bounded={isBoundedRange} offline={control.Offline}");
            return;
        }

        var targetUri = new Uri($"http://127.0.0.1:{targetPort}{req.RawUrl}");
        using var upstream = new HttpRequestMessage(new HttpMethod(req.HttpMethod), targetUri);

        foreach (string? key in req.Headers.AllKeys)
        {
            if (key is null) continue;
            if (key.Equals("Host", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("Connection", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("Keep-Alive", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
                continue;
            if (req.Headers.GetValues(key) is { } vals)
                upstream.Headers.TryAddWithoutValidation(key, vals);
        }

        if (req.HasEntityBody)
        {
            var body = new MemoryStream();
            await req.InputStream.CopyToAsync(body, cts.Token);
            body.Position = 0;
            upstream.Content = new StreamContent(body);
            if (!string.IsNullOrEmpty(req.ContentType))
                upstream.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(req.ContentType);
        }

        using var upstreamRes = await client.SendAsync(upstream, HttpCompletionOption.ResponseHeadersRead, cts.Token);
        statusCode = (int)upstreamRes.StatusCode;
        res.StatusCode = statusCode;

        foreach (var header in upstreamRes.Headers)
        {
            if (header.Key.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Connection", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Keep-Alive", StringComparison.OrdinalIgnoreCase))
                continue;
            foreach (var value in header.Value)
                res.Headers.Add(header.Key, value);
        }
        foreach (var header in upstreamRes.Content.Headers)
        {
            if (header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                continue;
            if (header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
            {
                res.ContentType = string.Join(", ", header.Value);
                continue;
            }
            foreach (var value in header.Value)
                res.Headers.Add(header.Key, value);
        }

        if (upstreamRes.Content.Headers.ContentLength is { } contentLength)
            res.ContentLength64 = contentLength;
        else if (req.HttpMethod != "HEAD")
            res.SendChunked = true;

        if (req.HttpMethod != "HEAD")
        {
            await using var inStream = await upstreamRes.Content.ReadAsStreamAsync(cts.Token);
            var buffer = new byte[64 * 1024];
            var rateWatch = Stopwatch.StartNew();
            while (true)
            {
                control = ReadControl();
                if (control.Offline || (control.FailBoundedRange && isBoundedRange))
                {
                    res.Abort();
                    Console.WriteLine($"status={statusCode} aborted bytes={sent}");
                    return;
                }

                var read = await inStream.ReadAsync(buffer, cts.Token);
                if (read == 0)
                    break;

                await res.OutputStream.WriteAsync(buffer.AsMemory(0, read), cts.Token);
                sent += read;

                if (isBoundedRange && control.BoundedRangeKbps > 0)
                {
                    var bytesPerSec = control.BoundedRangeKbps * 1000.0 / 8.0;
                    var expectedMs = sent / bytesPerSec * 1000.0;
                    var delayMs = expectedMs - rateWatch.Elapsed.TotalMilliseconds;
                    if (delayMs > 5)
                        await Task.Delay(TimeSpan.FromMilliseconds(delayMs), cts.Token);
                }
            }
        }

        res.OutputStream.Close();
        Console.WriteLine($"status={statusCode} bytes={sent} bounded={isBoundedRange}");
    }
    catch (OperationCanceledException)
    {
        try { res.Abort(); } catch { }
        Console.WriteLine($"status={statusCode} canceled bytes={sent}");
    }
    catch (Exception ex)
    {
        try { res.Abort(); } catch { }
        Console.WriteLine($"status={statusCode} error={ex.GetType().Name} bytes={sent}");
    }
    finally
    {
        activeRequests.TryRemove(id, out _);
    }
}

sealed record ControlState(double DelaySeconds, bool Offline, bool FailBoundedRange, double BoundedRangeKbps)
{
    public static readonly ControlState Default = new(0, false, false, 0);
}
