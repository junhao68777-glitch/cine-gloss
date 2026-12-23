using System.Text.Json;
using System.Text.Json.Serialization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;

namespace CineGloss.Infrastructure.Storage;

public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly object gate = new();
    private readonly string file;
    private AppSettings current;

    public JsonSettingsStore(string settingsFile)
    {
        file = Path.GetFullPath(settingsFile);
        current = Load();
    }

    public AppSettings Current
    {
        get { lock (gate) return current; }
    }

    public event EventHandler? Changed;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        lock (gate)
        {
            var next = Normalize(change(current));
            var temporaryFile = file + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(temporaryFile, JsonSerializer.Serialize(next, Options));
            File.Move(temporaryFile, file, overwrite: true);
            current = next;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private AppSettings Load()
    {
        if (!File.Exists(file))
            return new AppSettings();

        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file), Options)
                ?? throw new JsonException("Settings must be a JSON object.");
            return Normalize(settings);
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            File.Copy(file, file + ".bad", overwrite: true);
            return new AppSettings();
        }
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        var appearance = settings.Appearance ?? new AppearanceSettings();

        var playback = settings.Playback ?? new PlaybackSettings();
        if (playback.WatchedThresholdPercent is not (3 or 5 or 10))
            playback = playback with { WatchedThresholdPercent = 3 };
        if (!Enum.IsDefined(playback.DoubleTapSides))
            playback = playback with { DoubleTapSides = DoubleTapSides.Cue };
        // Monitor is the default and is not stored; unknown kinds from a newer or edited file are dropped.
        playback = playback with
        {
            DisplayKinds = (playback.DisplayKinds ?? new Dictionary<string, DisplayKind>())
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Key) && entry.Value != DisplayKind.Monitor && Enum.IsDefined(entry.Value))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal)
        };

        var subtitle = settings.Subtitle ?? new SubtitleSettings();
        if (!Enum.IsDefined(subtitle.DisplayMode))
            subtitle = subtitle with { DisplayMode = SubtitleDisplayMode.Original };
        if (!Enum.IsDefined(subtitle.OriginalSize))
            subtitle = subtitle with { OriginalSize = SubtitleTextSize.Medium };
        if (!Enum.IsDefined(subtitle.TranslationSize))
            subtitle = subtitle with { TranslationSize = SubtitleTextSize.Medium };
        if (!Enum.IsDefined(subtitle.BottomOffset))
            subtitle = subtitle with { BottomOffset = SubtitleBottomOffset.Standard };
        if (!Enum.IsDefined(subtitle.OriginalModeTranslation))
            subtitle = subtitle with { OriginalModeTranslation = OriginalModeTranslation.Blur };
        if (!Enum.IsDefined(subtitle.CueStripPlacement))
            subtitle = subtitle with { CueStripPlacement = CueStripPlacement.WithControls };

        var lookup = settings.Lookup ?? new LookupSettings();
        var gamepad = settings.Gamepad ?? new GamepadSettings();
        if (!Enum.IsDefined(gamepad.CursorSpeed))
            gamepad = gamepad with { CursorSpeed = GamepadCursorSpeed.Medium };

        var translation = settings.Translation ?? new TranslationSettings();
        var provider = Enum.IsDefined(translation.Provider) ? translation.Provider : ChatProvider.DeepSeek;
        var effort = translation.ReasoningEffort is not null &&
                     ReasoningEfforts.For(provider).Contains(translation.ReasoningEffort, StringComparer.Ordinal)
            ? translation.ReasoningEffort
            : null;
        var contextTokens = Math.Max(4096, translation.ContextTokens);
        var maxOutputTokens = Math.Clamp(translation.MaxOutputTokens, 256, contextTokens);
        translation = translation with
        {
            Provider = provider,
            BaseUrl = (translation.BaseUrl ?? string.Empty).Trim(),
            Model = (translation.Model ?? string.Empty).Trim(),
            ContextTokens = contextTokens,
            MaxOutputTokens = maxOutputTokens,
            ReasoningEffort = effort,
            FirstBatchSize = Math.Clamp(translation.FirstBatchSize, 10, 150),
            BatchSize = Math.Clamp(translation.BatchSize, 20, 400),
            ContextCues = Math.Clamp(translation.ContextCues, 0, 30)
        };

        return settings with
        {
            Appearance = appearance, Playback = playback, Subtitle = subtitle, Lookup = lookup,
            Gamepad = gamepad, Translation = translation, Update = settings.Update ?? new UpdateSettings()
        };
    }

}
