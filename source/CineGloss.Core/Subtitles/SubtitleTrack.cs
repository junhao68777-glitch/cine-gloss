namespace CineGloss.Core.Subtitles;

public enum SubtitleFormat { Srt, Ass, Ssa, MovText, Graphic }

public sealed record SubtitleTrack(string Id, string? Language, string? Title, bool IsForced, SubtitleFormat Format)
{
    public bool IsExternal { get; init; }
    public bool IsServerFile { get; init; }
    public int? ContainerTrackNumber { get; init; }
    public string? ExternalPath { get; init; }
    public string ExternalSuffix { get; init; } = "";
    public string ExtractorVersion { get; init; } = "";
}
