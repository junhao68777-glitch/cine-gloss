using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;

namespace CineGloss.Infrastructure.Translation;

public sealed class DeepSeekSearchProvider(HttpMessageHandler handler, ISecretStore secrets, HttpChatTransportOptions options)
    : ISearchProvider, IDisposable
{
    private const int MaxResponseBytes = 1024 * 1024;
    private readonly HttpClient client = new(handler) { Timeout = Timeout.InfiniteTimeSpan };

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(string query, int maxResults, CancellationToken ct)
    {
        var key = secrets.Read(TranslationSecrets.ApiKey);
        if (string.IsNullOrWhiteSpace(key))
            throw new ChatTransportException(ChatErrorKind.MissingKey, null, null);

        query = string.Concat(query.EnumerateRunes().Take(128));
        if (string.IsNullOrWhiteSpace(query))
            throw new ArgumentException("A search query is required.", nameof(query));
        maxResults = Math.Clamp(maxResults, 1, 5);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.deepseek.com/v1/tools/search")
        {
            Content = JsonContent.Create(new { query, count = maxResults, need_content = false })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Headers.TryAddWithoutValidation("User-Agent", options.UserAgent);
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
        idle.CancelAfter(options.IdleTimeout);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, idle.Token).ConfigureAwait(false);
            idle.CancelAfter(options.IdleTimeout);
            if (!response.IsSuccessStatusCode)
            {
                await using var errorStream = await response.Content.ReadAsStreamAsync(idle.Token).ConfigureAwait(false);
                var prefix = new byte[4096];
                var length = await errorStream.ReadAtLeastAsync(prefix, prefix.Length, false, idle.Token).ConfigureAwait(false);
                throw ChatErrorClassifier.FromResponse(response.StatusCode, response.Headers, Encoding.UTF8.GetString(prefix, 0, length));
            }
            await using var stream = await response.Content.ReadAsStreamAsync(idle.Token).ConfigureAwait(false);
            using var payload = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(buffer, idle.Token).ConfigureAwait(false)) != 0)
            {
                if (payload.Length + read > MaxResponseBytes)
                    throw new ChatTransportException(ChatErrorKind.ResponseTooLarge, (int)response.StatusCode, null);
                payload.Write(buffer, 0, read);
                idle.CancelAfter(options.IdleTimeout);
            }
            using var doc = JsonDocument.Parse(payload.GetBuffer().AsMemory(0, (int)payload.Length));
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("results", out var results))
                throw new ChatTransportException(ChatErrorKind.InvalidStream, (int)response.StatusCode, null);
            if (results.ValueKind == JsonValueKind.Null)
                return [];
            if (results.ValueKind != JsonValueKind.Array)
                throw new ChatTransportException(ChatErrorKind.InvalidStream, (int)response.StatusCode, null);
            return results.EnumerateArray().Where(result => result.ValueKind == JsonValueKind.Object).Take(maxResults)
                .Select(result => new SearchHit(Field(result, "title"), Field(result, "url"), Field(result, "summary"))).ToArray();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && idle.IsCancellationRequested)
        {
            throw new ChatTransportException(ChatErrorKind.Timeout, null, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException && !ct.IsCancellationRequested)
        {
            throw new ChatTransportException(ChatErrorKind.Network, null, null);
        }
        catch (JsonException)
        {
            throw new ChatTransportException(ChatErrorKind.InvalidStream, null, null);
        }
    }

    private static string Field(JsonElement value, string name) =>
        value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.String ? field.GetString()! : "";

    public void Dispose() => client.Dispose();
}
