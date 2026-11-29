namespace CineGloss.Core.Library;

public enum VideoDynamicRange { Sdr, Hdr10, Hlg, DolbyVision }

public sealed record MediaTechInfo(
    int? Width,
    int? Height,
    VideoDynamicRange DynamicRange,
    string? AudioCodec,
    int? AudioChannels,
    int EnglishSubtitleTracks,
    TimeSpan? Duration);

public sealed record MediaProbeResult(MediaTechInfo Tech, bool FrameWritten);

public sealed record ProbeTarget(string MediaId, string Path);

public interface IMediaProber
{
    int Version { get; }
    Task<MediaProbeResult?> ProbeAsync(string path, string frameFile, CancellationToken ct);
}
