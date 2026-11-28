using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Abstractions;

public enum SubtitleTextSize { Small, Medium, Large, ExtraLarge }

public enum SubtitleBottomOffset { Standard, Higher, Highest }

public sealed record AppSettings
{
    public PlaybackSettings Playback { get; init; } = new();
    public SubtitleSettings Subtitle { get; init; } = new();
    public LookupSettings Lookup { get; init; } = new();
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
    public string AudioDevice { get; init; } = "auto";
    public bool AudioPassthrough { get; init; }
}

public sealed record SubtitleSettings
{
    public SubtitleDisplayMode DisplayMode { get; init; } = SubtitleDisplayMode.Original;
    public SubtitleTextSize OriginalSize { get; init; } = SubtitleTextSize.Medium;
    public SubtitleTextSize TranslationSize { get; init; } = SubtitleTextSize.Medium;
    public SubtitleBottomOffset BottomOffset { get; init; } = SubtitleBottomOffset.Standard;
}
