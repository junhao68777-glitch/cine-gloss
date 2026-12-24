using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;

namespace CineGloss.Core.Abstractions;

public enum SubtitleTextSize { Small, Medium, Large, ExtraLarge }

public enum SubtitleBottomOffset { Standard, Higher, Highest }

public enum GamepadCursorSpeed { Slow, Medium, Fast }

/// <summary>How line translations appear in original mode: blurred until pointed at, or only on demand.</summary>
public enum OriginalModeTranslation { Blur, OnDemand }

public enum CueStripPlacement { WithControls, Always }

public enum DoubleTapSides { Cue, Seek }

public sealed record AppearanceSettings
{
    public bool ReduceMotion { get; init; }
}

public sealed record GamepadSettings
{
    public GamepadCursorSpeed CursorSpeed { get; init; } = GamepadCursorSpeed.Medium;
}

public sealed record AppSettings
{
    public AppearanceSettings Appearance { get; init; } = new();
    public PlaybackSettings Playback { get; init; } = new();
    public SubtitleSettings Subtitle { get; init; } = new();
    public LookupSettings Lookup { get; init; } = new();
    public GamepadSettings Gamepad { get; init; } = new();
    public TranslationSettings Translation { get; init; } = new();
    public UpdateSettings Update { get; init; } = new();
    public MediaServerSettings MediaServer { get; init; } = new();
}

public sealed record MediaServerSettings
{
    public string? DeviceId { get; init; }
    public bool AskBeforeMeteredPlayback { get; init; } = true;
}

public sealed record UpdateSettings
{
    public bool AutoDownload { get; init; } = true;
}

public sealed record TranslationSettings
{
    public ChatProvider Provider { get; init; } = ChatProvider.DeepSeek;
    public string BaseUrl { get; init; } = "https://api.deepseek.com";
    public string Model { get; init; } = "deepseek-flash";
    public int ContextTokens { get; init; } = 1_000_000;
    public int MaxOutputTokens { get; init; } = 393_216;
    public string? ReasoningEffort { get; init; } = "none";
    public int FirstBatchSize { get; init; } = 40;
    public int BatchSize { get; init; } = 150;
    public int ContextCues { get; init; } = 10;
    public bool WebSearch { get; init; }
    public bool WebSearchConsented { get; init; }
    public bool WifiOnly { get; init; }
}

public sealed record LookupSettings
{
    public bool MarkKaoyan { get; init; } = true;
    public bool MarkCet6 { get; init; } = true;
    public bool AutoPause { get; init; } = true;
}

public sealed record PlaybackSettings
{
    public int WatchedThresholdPercent { get; init; } = 3;
    public DoubleTapSides DoubleTapSides { get; init; } = DoubleTapSides.Cue;
    public bool SwipeAdjustsLevels { get; init; } = true;

    /// <summary>Android tablets: whether the landscape subtitle panel was left open.</summary>
    public bool KeepSidePanelOpen { get; init; }
    public string AudioDevice { get; init; } = "auto";
    public bool AudioPassthrough { get; init; }

    /// <summary>Screen id (see <see cref="ConnectedDisplay.Id"/>) to its kind; screens not listed are monitors.</summary>
    public IReadOnlyDictionary<string, DisplayKind> DisplayKinds { get; init; } = new Dictionary<string, DisplayKind>();

    public DisplayKind DisplayKindOf(string? displayId) =>
        displayId is not null && DisplayKinds.TryGetValue(displayId, out var kind) ? kind : DisplayKind.Monitor;
}

public sealed record SubtitleSettings
{
    public SubtitleDisplayMode DisplayMode { get; init; } = SubtitleDisplayMode.Original;
    public SubtitleTextSize OriginalSize { get; init; } = SubtitleTextSize.Medium;
    public SubtitleTextSize TranslationSize { get; init; } = SubtitleTextSize.Medium;
    public SubtitleBottomOffset BottomOffset { get; init; } = SubtitleBottomOffset.Standard;
    public bool ShowOnPortraitVideo { get; init; } = true;
    public bool ShowTranslationOnManualPause { get; init; }
    public OriginalModeTranslation OriginalModeTranslation { get; init; } = OriginalModeTranslation.Blur;
    public bool ShowCueStrip { get; init; } = true;
    public CueStripPlacement CueStripPlacement { get; init; } = CueStripPlacement.WithControls;
}
