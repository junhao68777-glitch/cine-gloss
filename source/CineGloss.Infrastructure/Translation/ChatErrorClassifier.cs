using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using CineGloss.Core.Translation.Chat;

namespace CineGloss.Infrastructure.Translation;

internal static class ChatErrorClassifier
{
    private static readonly string[] ParameterKeywords =
    [
        "reasoning_effort",
        "max_completion_tokens",
        "max_tokens",
        "response_format",
        "stream_options"
    ];

    public static ChatTransportException FromResponse(
        HttpStatusCode status,
        HttpResponseHeaders headers,
        string bodyPrefix)
    {
        var code = (int)status;
        var retryAfter = code is 429 or 503 ? ParseRetryAfter(headers) : null;
        return ClassifyStatus(code, bodyPrefix, retryAfter);
    }

    public static ChatTransportException FromMidstreamError(JsonElement errorElement)
    {
        int? code = null;
        if (errorElement.ValueKind == JsonValueKind.Object)
        {
            code = TryGetHttpCode(errorElement, "code") ?? TryGetHttpCode(errorElement, "status");
        }

        if (code is >= 400 and <= 599)
        {
            var message = errorElement.ValueKind == JsonValueKind.Object &&
                          errorElement.TryGetProperty("message", out var msg) &&
                          msg.ValueKind == JsonValueKind.String
                ? msg.GetString() ?? string.Empty
                : string.Empty;
            return ClassifyStatus(code.Value, message, null);
        }

        return new ChatTransportException(ChatErrorKind.ServerError, code, null);
    }

    private static ChatTransportException ClassifyStatus(int code, string body, TimeSpan? retryAfter)
    {
        var kind = code switch
        {
            401 => ChatErrorKind.Unauthorized,
            402 => ChatErrorKind.InsufficientBalance,
            403 => ChatErrorKind.Forbidden,
            404 => ChatErrorKind.ModelNotFound,
            408 => ChatErrorKind.Timeout,
            429 => ChatErrorKind.RateLimited,
            400 or 422 => ClassifyBadRequest(body),
            >= 500 and <= 599 => ChatErrorKind.ServerError,
            _ => ChatErrorKind.BadRequest
        };
        return new ChatTransportException(kind, code, retryAfter);
    }

    private static ChatErrorKind ClassifyBadRequest(string body)
    {
        if (!string.IsNullOrEmpty(body))
        {
            foreach (var keyword in ParameterKeywords)
            {
                if (body.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                    return ChatErrorKind.UnsupportedParameter;
            }

            if (body.Contains("model", StringComparison.OrdinalIgnoreCase))
                return ChatErrorKind.ModelNotFound;
        }

        return ChatErrorKind.BadRequest;
    }

    private static int? TryGetHttpCode(JsonElement obj, string property)
    {
        if (!obj.TryGetProperty(property, out var val))
            return null;
        if (val.ValueKind == JsonValueKind.Number && val.TryGetInt32(out var n))
            return n;
        if (val.ValueKind == JsonValueKind.String &&
            int.TryParse(val.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return null;
    }

    private static TimeSpan? ParseRetryAfter(HttpResponseHeaders headers)
    {
        if (headers.TryGetValues("retry-after-ms", out var msValues))
        {
            foreach (var raw in msValues)
            {
                if (double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var ms) && ms >= 0)
                    return TimeSpan.FromMilliseconds(ms);
            }
        }

        if (headers.RetryAfter is { } ra)
        {
            if (ra.Delta is { } delta)
                return delta < TimeSpan.Zero ? TimeSpan.Zero : delta;
            if (ra.Date is { } date)
            {
                var diff = date - DateTimeOffset.UtcNow;
                return diff < TimeSpan.Zero ? TimeSpan.Zero : diff;
            }
        }

        if (headers.TryGetValues("Retry-After", out var secValues))
        {
            foreach (var raw in secValues)
            {
                var trimmed = raw.Trim();
                if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds >= 0)
                    return TimeSpan.FromSeconds(seconds);
                if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
                {
                    var diff = date - DateTimeOffset.UtcNow;
                    return diff < TimeSpan.Zero ? TimeSpan.Zero : diff;
                }
            }
        }

        return null;
    }
}
