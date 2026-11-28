using CineGloss.Core.Abstractions;

namespace CineGloss.Core.Translation;

public enum ChatProvider
{
    DeepSeek,
    OpenAiCompatible
}

public static class TranslationSecrets
{
    public const string ApiKey = "CineGloss/ai/default";
}

public sealed record ModelProfile(
    ChatProvider Provider,
    Uri BaseUrl,
    string Model,
    int ContextTokens,
    int MaxOutputTokens,
    string? ReasoningEffort)
{
    public static ModelProfile? TryCreate(TranslationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var rawUrl = (settings.BaseUrl ?? string.Empty).Trim();
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        var model = (settings.Model ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(model))
            return null;

        var provider = Enum.IsDefined(settings.Provider) ? settings.Provider : ChatProvider.DeepSeek;
        var effort = settings.ReasoningEffort is not null &&
                     ReasoningEfforts.For(provider).Contains(settings.ReasoningEffort, StringComparer.Ordinal)
            ? settings.ReasoningEffort
            : null;
        var contextTokens = Math.Max(4096, settings.ContextTokens);
        var maxOutputTokens = Math.Clamp(settings.MaxOutputTokens, 256, contextTokens);

        return new ModelProfile(provider, uri, model, contextTokens, maxOutputTokens, effort);
    }

    public static TranslationSettings DeepSeekPreset(TranslationSettings current)
    {
        ArgumentNullException.ThrowIfNull(current);
        return current with
        {
            Provider = ChatProvider.DeepSeek,
            BaseUrl = "https://api.deepseek.com",
            Model = "deepseek-flash",
            ContextTokens = 1_000_000,
            MaxOutputTokens = 393_216,
            ReasoningEffort = "none"
        };
    }
}

public static class ReasoningEfforts
{
    private static readonly string[] DeepSeekValues = ["none", "low", "high", "max"];
    private static readonly string[] OpenAiCompatibleValues = ["none", "low", "medium", "high"];

    public static IReadOnlyList<string> For(ChatProvider provider) => provider switch
    {
        ChatProvider.DeepSeek => DeepSeekValues,
        ChatProvider.OpenAiCompatible => OpenAiCompatibleValues,
        _ => DeepSeekValues
    };

    public static int ReserveTokens(string? effort) => effort switch
    {
        "none" => 0,
        "low" => 17_408,
        "medium" => 21_504,
        "high" => 21_504,
        "max" => 43_008,
        _ => 21_504
    };
}
