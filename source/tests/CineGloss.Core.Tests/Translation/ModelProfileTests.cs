using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class ModelProfileTests
{
    [Fact]
    public void TryCreate_rejects_relative_url_and_blank_model()
    {
        Assert.Null(ModelProfile.TryCreate(new TranslationSettings { BaseUrl = "api.deepseek.com" }));
        Assert.Null(ModelProfile.TryCreate(new TranslationSettings { Model = " " }));
        Assert.Equal("https://api.deepseek.com/", ModelProfile.TryCreate(new TranslationSettings())!.BaseUrl.ToString());
    }

    [Fact]
    public void Efforts_are_service_specific()
    {
        Assert.Equal(["none", "low", "high", "max"], ReasoningEfforts.For(ChatProvider.DeepSeek));
        Assert.Equal(["none", "low", "medium", "high"], ReasoningEfforts.For(ChatProvider.OpenAiCompatible));
    }

    [Theory]
    [InlineData(null, 21504)]
    [InlineData("none", 0)]
    [InlineData("low", 17408)]
    [InlineData("medium", 21504)]
    [InlineData("high", 21504)]
    [InlineData("max", 43008)]
    public void Reserve_tokens(string? effort, int expected) =>
        Assert.Equal(expected, ReasoningEfforts.ReserveTokens(effort));

    [Fact]
    public void DeepSeek_preset_fills_service_fields()
    {
        var preset = ModelProfile.DeepSeekPreset(new TranslationSettings
        {
            Provider = ChatProvider.OpenAiCompatible,
            BaseUrl = "http://x",
            Model = "m",
            ReasoningEffort = null,
            BatchSize = 99
        });
        Assert.Equal(
            (ChatProvider.DeepSeek, "https://api.deepseek.com", "deepseek-flash", 1_000_000, 393_216, "none", 99),
            (preset.Provider, preset.BaseUrl, preset.Model, preset.ContextTokens, preset.MaxOutputTokens, preset.ReasoningEffort, preset.BatchSize));
    }
}
