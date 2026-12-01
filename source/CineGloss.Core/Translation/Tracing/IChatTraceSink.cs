namespace CineGloss.Core.Translation.Tracing;

public interface IChatTraceSink
{
    void RequestSent(string method, string url, IReadOnlyList<TraceHeader> headers, string body);
    void ResponseStarted(int statusCode, IReadOnlyList<TraceHeader> headers);
    void ErrorBody(string prefix);
    void StreamEvent(string data);
}
