namespace CineGloss.Core.Translation.Tracing;

public static class TraceRedaction
{
    private const string Mask = "\u2022\u2022\u2022\u2022";

    private static readonly HashSet<string> AllowedHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Content-Type",
        "Accept",
        "User-Agent"
    };

    private static readonly HashSet<string> SecretQueryKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "key",
        "api_key",
        "token",
        "access_token",
        "secret",
        "sig",
        "signature"
    };

    public static string Url(string url)
    {
        if (string.IsNullOrEmpty(url))
            return url;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return RedactQueryInRawString(url);

        var basePart = uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);
        var query = uri.Query;
        var fragment = uri.Fragment;

        if (string.IsNullOrEmpty(query) && string.IsNullOrEmpty(uri.UserInfo))
            return url;

        if (string.IsNullOrEmpty(query))
            return basePart + fragment;

        var redactedQuery = RedactQuery(query[1..]);
        return $"{basePart}?{redactedQuery}{fragment}";
    }

    public static IReadOnlyList<TraceHeader> Headers(IEnumerable<TraceHeader> headers)
    {
        var result = new List<TraceHeader>();
        foreach (var header in headers)
        {
            if (AllowedHeaders.Contains(header.Name))
                result.Add(header);
        }
        return result;
    }

    private static string RedactQueryInRawString(string url)
    {
        var qIndex = url.IndexOf('?');
        if (qIndex < 0)
            return url;

        var hashIndex = url.IndexOf('#', qIndex + 1);
        var query = hashIndex < 0 ? url[(qIndex + 1)..] : url[(qIndex + 1)..hashIndex];
        var fragment = hashIndex < 0 ? string.Empty : url[hashIndex..];
        return $"{url[..qIndex]}?{RedactQuery(query)}{fragment}";
    }

    private static string RedactQuery(string query)
    {
        var parts = query.Split('&');
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            var eq = part.IndexOf('=');
            if (eq <= 0)
                continue;

            var name = part[..eq];
            string decodedName;
            try
            {
                decodedName = Uri.UnescapeDataString(name);
            }
            catch (UriFormatException)
            {
                decodedName = name;
            }

            if (SecretQueryKeys.Contains(decodedName))
                parts[i] = $"{name}={Mask}";
        }
        return string.Join('&', parts);
    }
}
