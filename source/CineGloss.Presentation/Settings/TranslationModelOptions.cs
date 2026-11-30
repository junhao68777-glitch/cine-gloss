using CineGloss.Core.Translation;

namespace CineGloss.Presentation.Settings;

/// <summary>Model-name suggestions and reasoning-effort choices shared by the settings page and the translation panel.</summary>
public static class TranslationModelOptions
{
    private static readonly string[] DeepSeekSuggestions = ["deepseek-flash", "deepseek-v4-pro"];
    private static readonly string[] EmptySuggestions = [];

    public static IReadOnlyList<string> Suggestions(ChatProvider provider) =>
        provider == ChatProvider.DeepSeek ? DeepSeekSuggestions : EmptySuggestions;

    public static IReadOnlyList<SettingOption<string?>> Efforts(ChatProvider provider)
    {
        var allowed = ReasoningEfforts.For(provider);
        var list = new List<SettingOption<string?>>(allowed.Count + 1)
        {
            new(null, "跟随服务默认")
        };
        foreach (var effort in allowed)
            list.Add(new(effort, effort));
        return list;
    }

    public static string? NormalizeEffort(ChatProvider provider, string? value) =>
        value is not null && ReasoningEfforts.For(provider).Contains(value, StringComparer.Ordinal) ? value : null;
}
