using System.Diagnostics;
using CineGloss.Core.Translation.Chat;

namespace CineGloss.Core.Translation.Tracing;

public sealed class TraceRecorder(DateTimeOffset sentUtc) : IChatTraceSink
{
    private readonly object gate = new();
    private readonly Stopwatch stopwatch = Stopwatch.StartNew();
    private readonly List<TraceEvent> events = [];
    private TraceHttpRequest? request;
    private int? status;
    private IReadOnlyList<TraceHeader> errorHeaders = [];
    private string? errorBodyPrefix;
    private long? firstDataMs;

    public DateTimeOffset SentUtc { get; } = sentUtc;

    public TraceHttpRequest? Request
    {
        get
        {
            lock (gate)
                return request;
        }
    }

    public void RequestSent(string method, string url, IReadOnlyList<TraceHeader> headers, string body)
    {
        try
        {
            var safeUrl = TraceRedaction.Url(url);
            var safeHeaders = TraceRedaction.Headers(headers);
            var recorded = new TraceHttpRequest(method, safeUrl, safeHeaders, body);
            lock (gate)
                request = recorded;
        }
        catch
        {
            // Never throw from trace sink.
        }
    }

    public void ResponseStarted(int statusCode, IReadOnlyList<TraceHeader> headers)
    {
        try
        {
            var copied = headers.Count == 0 ? Array.Empty<TraceHeader>() : headers.ToArray();
            lock (gate)
            {
                status = statusCode;
                errorHeaders = copied;
            }
        }
        catch
        {
            // Never throw from trace sink.
        }
    }

    public void ErrorBody(string prefix)
    {
        try
        {
            lock (gate)
                errorBodyPrefix = prefix;
        }
        catch
        {
            // Never throw from trace sink.
        }
    }

    public void StreamEvent(string data)
    {
        try
        {
            var ms = stopwatch.ElapsedMilliseconds;
            lock (gate)
            {
                firstDataMs ??= ms;
                events.Add(new TraceEvent(ms, data));
            }
        }
        catch
        {
            // Never throw from trace sink.
        }
    }

    public TraceHttpResponse BuildResponse(string content, ChatStreamUpdate.Completed? completed)
    {
        lock (gate)
        {
            return new TraceHttpResponse(
                status,
                errorHeaders,
                errorBodyPrefix,
                events.Count == 0 ? [] : events.ToArray(),
                firstDataMs,
                content,
                completed?.RawFinishReason,
                completed?.Usage,
                stopwatch.ElapsedMilliseconds);
        }
    }
}
