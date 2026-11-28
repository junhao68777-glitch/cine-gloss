using System.Buffers.Binary;
using System.Text;
using CineGloss.Core.Subtitles;

namespace CineGloss.Infrastructure.Subtitles.Mp4;

public sealed class Mp4SubtitleReader
{
    public const string ExtractorVersion = "mp4-1";

    private readonly Stream _stream;
    private readonly bool _isFragmented;
    private readonly uint _movieTimescale;
    private readonly Dictionary<string, TrackData> _tracksById;

    private Mp4SubtitleReader(Stream stream, bool isFragmented, uint movieTimescale, List<TrackData> tracks)
    {
        _stream = stream;
        _isFragmented = isFragmented;
        _movieTimescale = movieTimescale;
        Tracks = tracks.Select(t => t.Track).ToArray();
        _tracksById = tracks.ToDictionary(t => t.Track.Id, StringComparer.Ordinal);
    }

    public IReadOnlyList<SubtitleTrack> Tracks { get; }

    public static Mp4SubtitleReader Open(Stream stream)
    {
        if (!stream.CanRead || !stream.CanSeek)
            throw new ArgumentException("Stream must be readable and seekable.", nameof(stream));

        stream.Position = 0;
        var length = stream.Length;
        var isFragmented = false;
        uint movieTimescale = 1000;
        var tracks = new List<TrackData>();

        foreach (var box in ReadBoxes(stream, 0, length))
        {
            if (box.Type != "moov")
                continue;

            foreach (var child in ReadBoxes(stream, box.DataStart, box.End))
            {
                switch (child.Type)
                {
                    case "mvhd":
                        movieTimescale = ParseMvhd(stream, child);
                        break;
                    case "mvex":
                        isFragmented = true;
                        break;
                    case "trak":
                        if (ParseTrak(stream, child) is { } track)
                            tracks.Add(track);
                        break;
                }
            }
            break;
        }

        return new Mp4SubtitleReader(stream, isFragmented, movieTimescale, tracks);
    }

    public SubtitleReadResult Read(IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var cues = new Dictionary<string, IReadOnlyList<Cue>>(StringComparer.Ordinal);
        var failures = new Dictionary<string, string>(StringComparer.Ordinal);

        var targets = new List<TrackData>();
        foreach (var id in trackIds)
        {
            if (!_tracksById.TryGetValue(id, out var data))
                continue;
            if (_isFragmented)
                failures[id] = "unsupported-fragmented";
            else
                targets.Add(data);
        }

        var totalSamples = targets.Sum(t => t.SampleSizes.Length);
        var processed = 0;

        foreach (var data in targets)
        {
            ct.ThrowIfCancellationRequested();
            var trackCues = ReadTrackCues(data, ref processed, totalSamples, progress, ct);
            cues[data.Track.Id] = trackCues;
        }

        progress?.Report(1.0);
        return new SubtitleReadResult(cues, failures, "mp4");
    }

    private IReadOnlyList<Cue> ReadTrackCues(
        TrackData data,
        ref int processed,
        int totalSamples,
        IProgress<double>? progress,
        CancellationToken ct)
    {
        var sampleCount = data.SampleSizes.Length;
        if (sampleCount == 0 || data.MediaTimescale == 0)
            return [];

        var offsets = BuildSampleOffsets(data, sampleCount);
        var durations = BuildSampleDurations(data, sampleCount);

        var drafts = new List<CueDraft>();
        long dts = 0;
        long emptyTicks = _movieTimescale > 0
            ? (long)((Int128)data.EmptyEditDuration * TimeSpan.TicksPerSecond / _movieTimescale)
            : 0;

        for (var i = 0; i < sampleCount; i++)
        {
            ct.ThrowIfCancellationRequested();
            var duration = durations[i];
            var size = data.SampleSizes[i];

            if (size >= 2)
            {
                _stream.Position = offsets[i];
                var buf = ReadExact(_stream, size);
                var textLen = BinaryPrimitives.ReadUInt16BigEndian(buf);
                if (textLen > 0 && 2 + textLen <= buf.Length)
                {
                    var textSpan = buf.AsSpan(2, textLen);
                    string text;
                    if (textSpan.Length >= 2 && textSpan[0] == 0xFE && textSpan[1] == 0xFF)
                        text = Encoding.BigEndianUnicode.GetString(textSpan[2..]);
                    else
                        text = Encoding.UTF8.GetString(textSpan);
                    text = text.ReplaceLineEndings("\n");

                    var startTicks = (long)((Int128)(dts - data.FirstEditMediaTime) * TimeSpan.TicksPerSecond / data.MediaTimescale) + emptyTicks;
                    var durTicks = (long)((Int128)duration * TimeSpan.TicksPerSecond / data.MediaTimescale);
                    var start = TimeSpan.FromTicks(Math.Max(0, startTicks));
                    var end = start + TimeSpan.FromTicks(Math.Max(0, durTicks));
                    drafts.Add(new CueDraft(start, end, text, null));
                }
            }

            dts += duration;
            processed++;
            if (progress is not null && totalSamples > 0 && (processed % 16 == 0 || processed == totalSamples))
                progress.Report((double)processed / totalSamples);
        }

        return Cues.Build(drafts);
    }

    private static long[] BuildSampleOffsets(TrackData data, int sampleCount)
    {
        var offsets = new long[sampleCount];
        var chunkCount = data.ChunkOffsets.Length;
        if (chunkCount == 0 || data.SampleToChunk.Length == 0)
            return offsets;

        var sampleIndex = 0;
        for (var stscIdx = 0; stscIdx < data.SampleToChunk.Length && sampleIndex < sampleCount; stscIdx++)
        {
            var entry = data.SampleToChunk[stscIdx];
            var firstChunk = (int)entry.FirstChunk - 1;
            var nextFirstChunk = stscIdx + 1 < data.SampleToChunk.Length
                ? (int)data.SampleToChunk[stscIdx + 1].FirstChunk - 1
                : chunkCount;
            var endChunk = Math.Min(chunkCount, nextFirstChunk);

            for (var chunk = firstChunk; chunk < endChunk && sampleIndex < sampleCount; chunk++)
            {
                var offset = data.ChunkOffsets[chunk];
                for (var s = 0; s < entry.SamplesPerChunk && sampleIndex < sampleCount; s++)
                {
                    offsets[sampleIndex] = offset;
                    offset += data.SampleSizes[sampleIndex];
                    sampleIndex++;
                }
            }
        }
        return offsets;
    }

    private static uint[] BuildSampleDurations(TrackData data, int sampleCount)
    {
        var durations = new uint[sampleCount];
        var idx = 0;
        foreach (var (count, delta) in data.TimeToSample)
        {
            for (var i = 0; i < count && idx < sampleCount; i++)
                durations[idx++] = delta;
        }
        return durations;
    }

    private static uint ParseMvhd(Stream stream, Box box)
    {
        var buf = ReadBoxData(stream, box);
        if (buf.Length < 16)
            return 1000;
        var version = buf[0];
        var offset = version == 1 ? 20 : 12;
        return buf.Length >= offset + 4 ? BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(offset, 4)) : 1000;
    }

    private static TrackData? ParseTrak(Stream stream, Box trak)
    {
        int trackId = 0;
        uint mediaTimescale = 0;
        string? language = null;
        string? handlerType = null;
        string? stsdCodec = null;
        long emptyEditDuration = 0;
        long firstEditMediaTime = 0;
        (uint Count, uint Delta)[] stts = [];
        int[] stsz = [];
        (uint FirstChunk, uint SamplesPerChunk)[] stsc = [];
        long[] chunkOffsets = [];

        foreach (var child in ReadBoxes(stream, trak.DataStart, trak.End))
        {
            switch (child.Type)
            {
                case "tkhd":
                    trackId = ParseTkhd(stream, child);
                    break;
                case "edts":
                    foreach (var edtsChild in ReadBoxes(stream, child.DataStart, child.End))
                    {
                        if (edtsChild.Type == "elst")
                            (emptyEditDuration, firstEditMediaTime) = ParseElst(stream, edtsChild);
                    }
                    break;
                case "mdia":
                    foreach (var mdiaChild in ReadBoxes(stream, child.DataStart, child.End))
                    {
                        switch (mdiaChild.Type)
                        {
                            case "mdhd":
                                (mediaTimescale, language) = ParseMdhd(stream, mdiaChild);
                                break;
                            case "hdlr":
                                handlerType = ParseHdlr(stream, mdiaChild);
                                break;
                            case "minf":
                                foreach (var minfChild in ReadBoxes(stream, mdiaChild.DataStart, mdiaChild.End))
                                {
                                    if (minfChild.Type != "stbl")
                                        continue;
                                    foreach (var stblChild in ReadBoxes(stream, minfChild.DataStart, minfChild.End))
                                    {
                                        switch (stblChild.Type)
                                        {
                                            case "stsd":
                                                stsdCodec = ParseStsdFirstCodec(stream, stblChild);
                                                break;
                                            case "stts":
                                                stts = ParseStts(stream, stblChild);
                                                break;
                                            case "stsz":
                                                stsz = ParseStsz(stream, stblChild);
                                                break;
                                            case "stsc":
                                                stsc = ParseStsc(stream, stblChild);
                                                break;
                                            case "stco":
                                                chunkOffsets = ParseStco(stream, stblChild);
                                                break;
                                            case "co64":
                                                chunkOffsets = ParseCo64(stream, stblChild);
                                                break;
                                        }
                                    }
                                }
                                break;
                        }
                    }
                    break;
            }
        }

        if (trackId <= 0 || handlerType is not ("sbtl" or "text") || stsdCodec != "tx3g")
            return null;

        var track = new SubtitleTrack($"mp4:{trackId}", language, null, false, SubtitleFormat.MovText)
        {
            ContainerTrackNumber = trackId,
            ExtractorVersion = ExtractorVersion
        };
        return new TrackData(track, mediaTimescale, emptyEditDuration, firstEditMediaTime, stts, stsz, stsc, chunkOffsets);
    }

    private static int ParseTkhd(Stream stream, Box box)
    {
        var buf = ReadBoxData(stream, box);
        if (buf.Length < 16)
            return 0;
        var version = buf[0];
        var offset = version == 1 ? 20 : 12;
        return buf.Length >= offset + 4 ? (int)BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(offset, 4)) : 0;
    }

    private static (long EmptyDuration, long FirstMediaTime) ParseElst(Stream stream, Box box)
    {
        var buf = ReadBoxData(stream, box);
        if (buf.Length < 8)
            return (0, 0);
        var version = buf[0];
        var count = BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(4, 4));
        var pos = 8;
        long empty = 0;
        for (uint i = 0; i < count; i++)
        {
            long segDur;
            long mediaTime;
            if (version == 1)
            {
                if (pos + 20 > buf.Length) break;
                segDur = (long)BinaryPrimitives.ReadUInt64BigEndian(buf.AsSpan(pos, 8));
                mediaTime = BinaryPrimitives.ReadInt64BigEndian(buf.AsSpan(pos + 8, 8));
                pos += 20;
            }
            else
            {
                if (pos + 12 > buf.Length) break;
                segDur = BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(pos, 4));
                mediaTime = BinaryPrimitives.ReadInt32BigEndian(buf.AsSpan(pos + 4, 4));
                pos += 12;
            }

            if (mediaTime == -1)
                empty += segDur;
            else
                return (empty, mediaTime);
        }
        return (empty, 0);
    }

    private static (uint Timescale, string? Language) ParseMdhd(Stream stream, Box box)
    {
        var buf = ReadBoxData(stream, box);
        if (buf.Length < 22)
            return (0, null);
        var version = buf[0];
        var tsOffset = version == 1 ? 20 : 12;
        var langOffset = version == 1 ? 32 : 20;
        if (buf.Length < langOffset + 2)
            return (0, null);
        var timescale = BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(tsOffset, 4));
        var packed = BinaryPrimitives.ReadUInt16BigEndian(buf.AsSpan(langOffset, 2));
        var c1 = (char)(((packed >> 10) & 0x1F) + 0x60);
        var c2 = (char)(((packed >> 5) & 0x1F) + 0x60);
        var c3 = (char)((packed & 0x1F) + 0x60);
        string? lang = (c1 is >= 'a' and <= 'z' && c2 is >= 'a' and <= 'z' && c3 is >= 'a' and <= 'z')
            ? new string([c1, c2, c3])
            : null;
        return (timescale, lang);
    }

    private static string? ParseHdlr(Stream stream, Box box)
    {
        var buf = ReadBoxData(stream, box);
        return buf.Length >= 12 ? Encoding.ASCII.GetString(buf, 8, 4) : null;
    }

    private static string? ParseStsdFirstCodec(Stream stream, Box box)
    {
        var buf = ReadBoxData(stream, box);
        return buf.Length >= 16 ? Encoding.ASCII.GetString(buf, 12, 4) : null;
    }

    private static (uint Count, uint Delta)[] ParseStts(Stream stream, Box box)
    {
        var buf = ReadBoxData(stream, box);
        if (buf.Length < 8) return [];
        var count = (int)BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(4, 4));
        var result = new (uint, uint)[count];
        for (var i = 0; i < count && 8 + (i + 1) * 8 <= buf.Length; i++)
        {
            var off = 8 + i * 8;
            result[i] = (BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(off, 4)),
                BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(off + 4, 4)));
        }
        return result;
    }

    private static int[] ParseStsz(Stream stream, Box box)
    {
        var buf = ReadBoxData(stream, box);
        if (buf.Length < 12) return [];
        var uniformSize = (int)BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(4, 4));
        var count = (int)BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(8, 4));
        var result = new int[count];
        if (uniformSize != 0)
        {
            Array.Fill(result, uniformSize);
            return result;
        }
        for (var i = 0; i < count && 12 + (i + 1) * 4 <= buf.Length; i++)
            result[i] = (int)BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(12 + i * 4, 4));
        return result;
    }

    private static (uint FirstChunk, uint SamplesPerChunk)[] ParseStsc(Stream stream, Box box)
    {
        var buf = ReadBoxData(stream, box);
        if (buf.Length < 8) return [];
        var count = (int)BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(4, 4));
        var result = new (uint, uint)[count];
        for (var i = 0; i < count && 8 + (i + 1) * 12 <= buf.Length; i++)
        {
            var off = 8 + i * 12;
            result[i] = (BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(off, 4)),
                BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(off + 4, 4)));
        }
        return result;
    }

    private static long[] ParseStco(Stream stream, Box box)
    {
        var buf = ReadBoxData(stream, box);
        if (buf.Length < 8) return [];
        var count = (int)BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(4, 4));
        var result = new long[count];
        for (var i = 0; i < count && 8 + (i + 1) * 4 <= buf.Length; i++)
            result[i] = BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(8 + i * 4, 4));
        return result;
    }

    private static long[] ParseCo64(Stream stream, Box box)
    {
        var buf = ReadBoxData(stream, box);
        if (buf.Length < 8) return [];
        var count = (int)BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(4, 4));
        var result = new long[count];
        for (var i = 0; i < count && 8 + (i + 1) * 8 <= buf.Length; i++)
            result[i] = (long)BinaryPrimitives.ReadUInt64BigEndian(buf.AsSpan(8 + i * 8, 8));
        return result;
    }

    private static List<Box> ReadBoxes(Stream stream, long start, long end)
    {
        var boxes = new List<Box>();
        var pos = start;
        var header = new byte[16];
        while (pos + 8 <= end)
        {
            stream.Position = pos;
            if (stream.Read(header, 0, 8) < 8)
                break;
            long size = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(0, 4));
            var type = Encoding.ASCII.GetString(header, 4, 4);
            long headerLen = 8;
            if (size == 1)
            {
                if (pos + 16 > end || stream.Read(header, 8, 8) < 8)
                    break;
                size = (long)BinaryPrimitives.ReadUInt64BigEndian(header.AsSpan(8, 8));
                headerLen = 16;
            }
            else if (size == 0)
            {
                size = end - pos;
            }
            if (size < headerLen || pos + size > end)
                break;
            boxes.Add(new Box(type, pos + headerLen, pos + size));
            pos += size;
        }
        return boxes;
    }

    private static byte[] ReadBoxData(Stream stream, Box box)
    {
        var len = box.End - box.DataStart;
        if (len is < 0 or > int.MaxValue)
            return [];
        stream.Position = box.DataStart;
        return ReadExact(stream, (int)len);
    }

    private static byte[] ReadExact(Stream stream, int length)
    {
        var buf = new byte[length];
        var offset = 0;
        while (offset < length)
        {
            var read = stream.Read(buf, offset, length - offset);
            if (read == 0)
                throw new InvalidDataException("Unexpected end of MP4 stream.");
            offset += read;
        }
        return buf;
    }

    private readonly record struct Box(string Type, long DataStart, long End);

    private sealed record TrackData(
        SubtitleTrack Track,
        uint MediaTimescale,
        long EmptyEditDuration,
        long FirstEditMediaTime,
        (uint Count, uint Delta)[] TimeToSample,
        int[] SampleSizes,
        (uint FirstChunk, uint SamplesPerChunk)[] SampleToChunk,
        long[] ChunkOffsets);
}
