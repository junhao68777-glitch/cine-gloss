namespace CineGloss.Core.Playback;

public sealed record AudioOutputInfo(string? CodecName, string? Format, int ChannelCount, string? Channels)
{
    public bool IsPassthrough => Format?.StartsWith("spdif-", StringComparison.Ordinal) == true;
}
