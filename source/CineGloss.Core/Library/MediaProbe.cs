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

/// <summary>The file cannot be opened now; the probe is not recorded and is tried again later.</summary>
public sealed class MediaUnavailableException : Exception
{
    public MediaUnavailableException()
    {
    }

    public MediaUnavailableException(string message) : base(message)
    {
    }

    public MediaUnavailableException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

public interface IMediaProber
{
    int Version { get; }
    Task<MediaProbeResult?> ProbeAsync(string path, string frameFile, CancellationToken ct);
}
