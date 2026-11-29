using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using CineGloss.Core.Library;
using CineGloss.Core.Subtitles;

namespace CineGloss.Infrastructure.Mpv;

public sealed class MpvMediaProber : IMediaProber
{
    public const string SdrFilter = "scale=640:-2";
    public const string HdrZscaleFilter = "lavfi=[zscale=t=linear:npl=203,format=gbrpf32le,zscale=p=bt709,tonemap=tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,format=yuv420p,scale=640:-2]";
    public const string HdrPlaceboFilter = "lavfi=[libplacebo=w=640:h=-2:colorspace=bt709:color_primaries=bt709:color_trc=bt709:tonemapping=bt.2390:format=yuv420p]";

    private static readonly TimeSpan StageTimeout = TimeSpan.FromSeconds(30);
    private readonly string hdrFilter;

    public MpvMediaProber() : this(SdrFilter)
    {
    }

    internal MpvMediaProber(string hdrFilter)
    {
        this.hdrFilter = hdrFilter;
    }

    public int Version => 1;

    public Task<MediaProbeResult?> ProbeAsync(string path, string frameFile, CancellationToken ct) =>
        Task.Run(() => ProbeSync(path, frameFile, ct), ct);

    private MediaProbeResult? ProbeSync(string path, string frameFile, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        var tech = ProbeMetadata(path, ct);
        if (tech is null)
            return null;

        ct.ThrowIfCancellationRequested();
        var filter = tech.DynamicRange == VideoDynamicRange.Sdr ? SdrFilter : hdrFilter;
        var frameWritten = CaptureFrame(path, frameFile, filter, ct);
        return new MediaProbeResult(tech, frameWritten);
    }

    private static unsafe MediaTechInfo? ProbeMetadata(string path, CancellationToken ct)
    {
        var handle = MpvNative.Create();
        if (handle == 0)
            return null;

        try
        {
            SetOption(handle, "vo", "null");
            SetOption(handle, "ao", "null");
            SetOption(handle, "pause", "yes");
            SetOption(handle, "start", "10%");
            SetOption(handle, "aid", "no");
            SetOption(handle, "sid", "no");
            SetOption(handle, "sub-auto", "no");
            SetOption(handle, "load-scripts", "no");
            SetOption(handle, "ytdl", "no");
            SetOption(handle, "terminal", "no");
            SetOption(handle, "osc", "no");
            SetOption(handle, "config", "no");
            if (MpvNative.Initialize(handle) < 0)
                return null;

            if (MpvNative.Command(handle, ["loadfile", path, "replace", null]) < 0)
                return null;

            var watch = Stopwatch.StartNew();
            var reconfigured = false;
            while (watch.Elapsed < StageTimeout)
            {
                ct.ThrowIfCancellationRequested();
                var ev = MpvNative.WaitEvent(handle, 0.2);
                if (ev == null)
                    continue;

                if (ev->Id == MpvEventId.VideoReconfig)
                {
                    reconfigured = true;
                    break;
                }

                if (ev->Id == MpvEventId.EndFile)
                {
                    var end = Marshal.PtrToStructure<MpvEventEndFile>(ev->Data);
                    if (end.Error < 0 || !reconfigured)
                        return null;
                    break;
                }

                if (ev->Id == MpvEventId.Shutdown)
                    return null;
            }

            if (!reconfigured)
                return null;

            var width = ReadIntProperty(handle, "video-params/w");
            var height = ReadIntProperty(handle, "video-params/h");
            var gamma = ReadStringProperty(handle, "video-params/gamma");
            var durationSeconds = ReadDoubleProperty(handle, "duration");
            var trackListJson = ReadStringProperty(handle, "track-list");

            var (hasDolbyVision, audioCodec, audioChannels, englishSubs) = ParseTrackInfo(trackListJson);
            var dynamicRange = ResolveDynamicRange(hasDolbyVision, gamma);
            TimeSpan? duration = durationSeconds is > 0 ? TimeSpan.FromSeconds(durationSeconds.Value) : null;

            return new MediaTechInfo(width, height, dynamicRange, audioCodec, audioChannels, englishSubs, duration);
        }
        finally
        {
            MpvNative.TerminateDestroy(handle);
        }
    }

    private static unsafe bool CaptureFrame(string path, string frameFile, string filter, CancellationToken ct)
    {
        var fullFrameFile = Path.GetFullPath(frameFile);
        var parentDir = Path.GetDirectoryName(fullFrameFile)!;
        Directory.CreateDirectory(parentDir);
        var tempDir = Path.Combine(parentDir, ".tmp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            var handle = MpvNative.Create();
            if (handle == 0)
                return false;

            try
            {
                SetOption(handle, "vo", "image");
                SetOption(handle, "ao", "null");
                SetOption(handle, "aid", "no");
                SetOption(handle, "sid", "no");
                SetOption(handle, "sub-auto", "no");
                SetOption(handle, "start", "10%");
                SetOption(handle, "frames", "1");
                SetOption(handle, "vo-image-format", "jpg");
                SetOption(handle, "vo-image-jpeg-quality", "85");
                SetOption(handle, "vo-image-outdir", tempDir);
                SetOption(handle, "vf", filter);
                SetOption(handle, "load-scripts", "no");
                SetOption(handle, "ytdl", "no");
                SetOption(handle, "terminal", "no");
                SetOption(handle, "osc", "no");
                SetOption(handle, "config", "no");
                if (MpvNative.Initialize(handle) < 0)
                    return false;

                if (MpvNative.Command(handle, ["loadfile", path, "replace", null]) < 0)
                    return false;

                var watch = Stopwatch.StartNew();
                while (watch.Elapsed < StageTimeout)
                {
                    ct.ThrowIfCancellationRequested();
                    var ev = MpvNative.WaitEvent(handle, 0.2);
                    if (ev == null)
                        continue;

                    if (ev->Id == MpvEventId.EndFile)
                    {
                        var end = Marshal.PtrToStructure<MpvEventEndFile>(ev->Data);
                        if (end.Error < 0)
                            return false;
                        break;
                    }

                    if (ev->Id == MpvEventId.Shutdown)
                        return false;
                }
            }
            finally
            {
                MpvNative.TerminateDestroy(handle);
            }

            var output = Directory.EnumerateFiles(tempDir, "*.jpg").FirstOrDefault();
            if (output is null)
                return false;

            File.Move(output, fullFrameFile, overwrite: true);
            return true;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private static (bool HasDolbyVision, string? AudioCodec, int? AudioChannels, int EnglishSubs) ParseTrackInfo(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return (false, null, null, 0);

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            return (false, null, null, 0);

        var hasDolbyVision = false;
        string? audioCodec = null;
        int? audioChannels = null;
        var englishSubs = 0;

        foreach (var item in doc.RootElement.EnumerateArray())
        {
            var type = MpvTrackListParser.ReadString(item, "type");
            if (type == "video")
            {
                if (item.TryGetProperty("dolby-vision-profile", out var dv) &&
                    dv.ValueKind != JsonValueKind.Null &&
                    dv.ValueKind != JsonValueKind.Undefined &&
                    (dv.ValueKind != JsonValueKind.String || !string.IsNullOrWhiteSpace(dv.GetString())))
                {
                    hasDolbyVision = true;
                }
            }
            else if (type == "audio" && audioCodec is null)
            {
                audioCodec = MpvTrackListParser.ReadString(item, "codec");
                audioChannels = MpvTrackListParser.ReadInt(item, "demux-channel-count");
            }
            else if (type == "sub")
            {
                var lang = MpvTrackListParser.ReadString(item, "lang");
                if (SubtitleLanguage.IsEnglish(lang))
                    englishSubs++;
            }
        }

        return (hasDolbyVision, audioCodec, audioChannels, englishSubs);
    }

    private static VideoDynamicRange ResolveDynamicRange(bool hasDolbyVision, string? gamma)
    {
        if (hasDolbyVision)
            return VideoDynamicRange.DolbyVision;
        if (string.Equals(gamma, "pq", StringComparison.OrdinalIgnoreCase))
            return VideoDynamicRange.Hdr10;
        if (string.Equals(gamma, "hlg", StringComparison.OrdinalIgnoreCase))
            return VideoDynamicRange.Hlg;
        return VideoDynamicRange.Sdr;
    }

    private static void SetOption(nint handle, string name, string value) =>
        _ = MpvNative.SetOptionString(handle, name, value);

    private static string? ReadStringProperty(nint handle, string name)
    {
        var ptr = MpvNative.GetPropertyString(handle, name);
        if (ptr == 0)
            return null;
        try
        {
            return Marshal.PtrToStringUTF8(ptr);
        }
        finally
        {
            MpvNative.Free(ptr);
        }
    }

    private static int? ReadIntProperty(nint handle, string name)
    {
        var text = ReadStringProperty(handle, name);
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private static double? ReadDoubleProperty(nint handle, string name)
    {
        var text = ReadStringProperty(handle, name);
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? value
            : null;
    }
}
