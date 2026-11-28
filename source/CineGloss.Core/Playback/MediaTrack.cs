namespace CineGloss.Core.Playback;

public enum MediaTrackKind { Video, Audio, Subtitle }

public sealed record MediaTrack(string Id, MediaTrackKind Kind, string? Title, string? Language,
    string? Codec, string? CodecProfile, int? ChannelCount, bool IsDefault, bool IsForced, bool IsExternal, bool IsSelected)
{
    public int? SourceId { get; init; }
    public string? ExternalFileName { get; init; }
}
