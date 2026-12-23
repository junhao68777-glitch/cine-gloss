using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Storage;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Storage;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string directory = TestPaths.NewTempDirectory();
    private string SettingsFile => Path.Combine(directory, "settings.json");

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"gamepad\":{\"cursorSpeed\":9}}")]
    [InlineData("{\"gamepad\":null}")]
    public void Missing_or_unknown_speed_defaults_to_medium(string json)
    {
        File.WriteAllText(SettingsFile, json);
        Assert.Equal(GamepadCursorSpeed.Medium, new JsonSettingsStore(SettingsFile).Current.Gamepad.CursorSpeed);
    }

    [Fact]
    public void Cursor_speed_round_trips()
    {
        var store = new JsonSettingsStore(SettingsFile);
        store.Update(s => s with { Gamepad = new() { CursorSpeed = GamepadCursorSpeed.Fast } });
        Assert.Equal(GamepadCursorSpeed.Fast, new JsonSettingsStore(SettingsFile).Current.Gamepad.CursorSpeed);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"update\":{}}")]
    [InlineData("{\"update\":null}")]
    public void Missing_update_preference_defaults_on_and_can_be_disabled(string json)
    {
        File.WriteAllText(SettingsFile, json);
        var store = new JsonSettingsStore(SettingsFile);
        Assert.True(store.Current.Update.AutoDownload);

        store.Update(settings => settings with { Update = new() { AutoDownload = false } });

        Assert.False(new JsonSettingsStore(SettingsFile).Current.Update.AutoDownload);
    }

    [Fact]
    public void Missing_file_gives_defaults() =>
        Assert.Equal(3, new JsonSettingsStore(SettingsFile).Current.Playback.WatchedThresholdPercent);

    [Fact]
    public void Update_persists_and_raises_changed()
    {
        var store = new JsonSettingsStore(SettingsFile);
        var notifications = 0;
        store.Changed += (_, _) => notifications++;
        store.Update(settings => settings with { Playback = settings.Playback with { WatchedThresholdPercent = 5 } });
        Assert.Equal(1, notifications);
        Assert.Equal(5, new JsonSettingsStore(SettingsFile).Current.Playback.WatchedThresholdPercent);
        Assert.False(File.Exists(SettingsFile + ".tmp"));
    }

    [Fact]
    public void Corrupt_file_is_backed_up_and_defaults_are_used()
    {
        const string original = "{not json";
        File.WriteAllText(SettingsFile, original);
        Assert.Equal(3, new JsonSettingsStore(SettingsFile).Current.Playback.WatchedThresholdPercent);
        Assert.Equal(original, File.ReadAllText(SettingsFile + ".bad"));
    }

    [Fact]
    public void Invalid_threshold_falls_back_to_three()
    {
        File.WriteAllText(SettingsFile, """{"playback":{"watchedThresholdPercent":7}}""");
        Assert.Equal(3, new JsonSettingsStore(SettingsFile).Current.Playback.WatchedThresholdPercent);
    }

    [Fact]
    public void Unknown_properties_are_ignored()
    {
        File.WriteAllText(SettingsFile, """{"extra":true,"playback":{"watchedThresholdPercent":10,"future":1}}""");
        Assert.Equal(10, new JsonSettingsStore(SettingsFile).Current.Playback.WatchedThresholdPercent);
    }

    [Fact]
    public void Old_file_without_audio_fields_reads_defaults()
    {
        File.WriteAllText(SettingsFile, """{"playback":{"watchedThresholdPercent":5}}""");
        var appSettings = new JsonSettingsStore(SettingsFile).Current;
        Assert.True(appSettings.MediaServer.AskBeforeMeteredPlayback);
        var settings = appSettings.Playback;
        Assert.Equal("auto", settings.AudioDevice);
        Assert.False(settings.AudioPassthrough);
        Assert.Equal(5, settings.WatchedThresholdPercent);
    }

    [Fact]
    public void Subtitle_settings_round_trip_as_strings()
    {
        var store = new JsonSettingsStore(SettingsFile);
        store.Update(s => s with
        {
            Subtitle = new SubtitleSettings
            {
                DisplayMode = SubtitleDisplayMode.Bilingual,
                OriginalSize = SubtitleTextSize.ExtraLarge,
                TranslationSize = SubtitleTextSize.Small,
                BottomOffset = SubtitleBottomOffset.Highest
            }
        });
        var json = File.ReadAllText(SettingsFile);
        Assert.Contains("\"displayMode\": \"bilingual\"", json);
        var reloaded = new JsonSettingsStore(SettingsFile).Current.Subtitle;
        Assert.Equal(SubtitleDisplayMode.Bilingual, reloaded.DisplayMode);
        Assert.Equal(SubtitleTextSize.ExtraLarge, reloaded.OriginalSize);
        Assert.Equal(SubtitleTextSize.Small, reloaded.TranslationSize);
        Assert.Equal(SubtitleBottomOffset.Highest, reloaded.BottomOffset);
    }

    [Fact]
    public void Undefined_subtitle_enum_falls_back()
    {
        File.WriteAllText(SettingsFile, """{"subtitle":{"originalSize":7,"bottomOffset":9}}""");
        var subtitle = new JsonSettingsStore(SettingsFile).Current.Subtitle;
        Assert.Equal(SubtitleTextSize.Medium, subtitle.OriginalSize);
        Assert.Equal(SubtitleBottomOffset.Standard, subtitle.BottomOffset);
    }

    [Fact]
    public void Lookup_settings_default_when_missing()
    {
        File.WriteAllText(SettingsFile, """{"playback":{"watchedThresholdPercent":5}}""");
        var lookup = new JsonSettingsStore(SettingsFile).Current.Lookup;
        Assert.True(lookup.MarkKaoyan);
        Assert.True(lookup.MarkCet6);
        Assert.True(lookup.AutoPause);
    }

    [Fact]
    public void Lookup_settings_round_trip()
    {
        var store = new JsonSettingsStore(SettingsFile);
        store.Update(s => s with { Lookup = s.Lookup with { AutoPause = false } });
        var json = File.ReadAllText(SettingsFile);
        Assert.Contains("\"autoPause\": false", json);
        Assert.False(new JsonSettingsStore(SettingsFile).Current.Lookup.AutoPause);
    }

    [Fact]
    public void Translation_defaults_when_missing()
    {
        File.WriteAllText(SettingsFile, """{"playback":{"watchedThresholdPercent":5}}""");
        var t = new JsonSettingsStore(SettingsFile).Current.Translation;
        Assert.Equal(CineGloss.Core.Translation.ChatProvider.DeepSeek, t.Provider);
        Assert.Equal("https://api.deepseek.com", t.BaseUrl);
        Assert.Equal("deepseek-flash", t.Model);
        Assert.Equal(1_000_000, t.ContextTokens);
        Assert.Equal(393_216, t.MaxOutputTokens);
        Assert.Equal("none", t.ReasoningEffort);
        Assert.Equal(40, t.FirstBatchSize);
        Assert.Equal(150, t.BatchSize);
        Assert.Equal(10, t.ContextCues);
        Assert.False(t.WebSearch);
        Assert.False(t.WebSearchConsented);
    }

    [Fact]
    public void Translation_effort_not_offered_by_provider_becomes_null()
    {
        File.WriteAllText(SettingsFile, """{"translation":{"provider":"openAiCompatible","reasoningEffort":"max"}}""");
        Assert.Null(new JsonSettingsStore(SettingsFile).Current.Translation.ReasoningEffort);

        File.WriteAllText(SettingsFile, """{"translation":{"provider":"deepSeek","reasoningEffort":"medium"}}""");
        Assert.Null(new JsonSettingsStore(SettingsFile).Current.Translation.ReasoningEffort);
    }

    [Fact]
    public void Translation_ranges_are_clamped()
    {
        File.WriteAllText(SettingsFile, """{"translation":{"baseUrl":"  https://api.deepseek.com  ","firstBatchSize":5,"batchSize":999,"contextCues":-1,"contextTokens":100,"maxOutputTokens":1}}""");
        var t = new JsonSettingsStore(SettingsFile).Current.Translation;
        Assert.Equal("https://api.deepseek.com", t.BaseUrl);
        Assert.Equal(10, t.FirstBatchSize);
        Assert.Equal(400, t.BatchSize);
        Assert.Equal(0, t.ContextCues);
        Assert.Equal(4096, t.ContextTokens);
        Assert.Equal(256, t.MaxOutputTokens);
    }

    [Fact]
    public void Reads_settings_without_appearance_as_defaults()
    {
        File.WriteAllText(SettingsFile, """{"playback":{"watchedThresholdPercent":5}}""");
        var appearance = new JsonSettingsStore(SettingsFile).Current.Appearance;
        Assert.False(appearance.ReduceMotion);
    }

    [Fact]
    public void Ignores_removed_theme_field()
    {
        File.WriteAllText(SettingsFile, """{"appearance":{"theme":"sepia","reduceMotion":true}}""");
        var appearance = new JsonSettingsStore(SettingsFile).Current.Appearance;
        Assert.True(appearance.ReduceMotion);
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);

    [Fact]
    public void Original_mode_translation_defaults_to_blur_and_round_trips()
    {
        Assert.Equal(OriginalModeTranslation.Blur, new JsonSettingsStore(SettingsFile).Current.Subtitle.OriginalModeTranslation);

        var store = new JsonSettingsStore(SettingsFile);
        store.Update(s => s with { Subtitle = s.Subtitle with { OriginalModeTranslation = OriginalModeTranslation.OnDemand } });
        Assert.Equal(OriginalModeTranslation.OnDemand, new JsonSettingsStore(SettingsFile).Current.Subtitle.OriginalModeTranslation);

        File.WriteAllText(SettingsFile, """{"subtitle":{"originalModeTranslation":9}}""");
        Assert.Equal(OriginalModeTranslation.Blur, new JsonSettingsStore(SettingsFile).Current.Subtitle.OriginalModeTranslation);
    }

    [Fact]
    public void Cue_strip_settings_default_and_fallback()
    {
        var defaults = new JsonSettingsStore(SettingsFile).Current.Subtitle;
        Assert.True(defaults.ShowCueStrip);
        Assert.Equal(CueStripPlacement.WithControls, defaults.CueStripPlacement);

        File.WriteAllText(SettingsFile, """{"subtitle":{"showCueStrip":false,"cueStripPlacement":9}}""");
        var subtitle = new JsonSettingsStore(SettingsFile).Current.Subtitle;
        Assert.False(subtitle.ShowCueStrip);
        Assert.Equal(CueStripPlacement.WithControls, subtitle.CueStripPlacement);
    }

    [Fact]
    public void Display_kinds_round_trip_and_keep_ids_as_written()
    {
        var store = new JsonSettingsStore(SettingsFile);
        store.Update(s => s with
        {
            Playback = s.Playback with { DisplayKinds = new Dictionary<string, DisplayKind> { ["HEC0089"] = DisplayKind.TvBt2020 } }
        });

        Assert.Contains("\"HEC0089\": \"tvBt2020\"", File.ReadAllText(SettingsFile));
        var playback = new JsonSettingsStore(SettingsFile).Current.Playback;
        Assert.Equal(DisplayKind.TvBt2020, playback.DisplayKindOf("HEC0089"));
        Assert.Equal(DisplayKind.Monitor, playback.DisplayKindOf("SDC4188"));
        Assert.Equal(DisplayKind.Monitor, playback.DisplayKindOf(null));
    }

    [Theory]
    [InlineData("""{"playback":{}}""")]
    [InlineData("""{"playback":{"displayKinds":null}}""")]
    [InlineData("""{"playback":{"displayKinds":{"HEC0089":9,"SDC4188":"monitor","":"tvBt709"}}}""")]
    public void Missing_or_unknown_display_kinds_are_dropped(string json)
    {
        File.WriteAllText(SettingsFile, json);
        Assert.Empty(new JsonSettingsStore(SettingsFile).Current.Playback.DisplayKinds);
    }
}
