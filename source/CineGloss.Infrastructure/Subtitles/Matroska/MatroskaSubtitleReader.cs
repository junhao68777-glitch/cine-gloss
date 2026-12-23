using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using CineGloss.Core.Subtitles;

namespace CineGloss.Infrastructure.Subtitles.Matroska;

public enum MatroskaReadMode { Auto, CuesOnly, ScanOnly }

public sealed class MatroskaSubtitleReader
{
    public const string ExtractorVersion = "mkv-1";

    private readonly Stream _stream;
    private readonly EbmlReader _reader;
    private readonly long _segmentDataStart;
    private readonly long _segmentEnd;
    private readonly long _timestampScale;
    private readonly long? _firstClusterPosition;
    private readonly long _firstClusterTimestamp;
    private readonly long? _cuesElementPosition;
    private readonly Dictionary<int, TrackInfo> _tracksByNumber;
    private readonly Dictionary<string, TrackInfo> _tracksById;
    private Dictionary<int, List<CueIndexEntry>>? _cuesByTrack;
    private bool _cuesLoaded;

    private MatroskaSubtitleReader(
        Stream stream,
        EbmlReader reader,
        long segmentDataStart,
        long segmentEnd,
        long timestampScale,
        long? firstClusterPosition,
        long firstClusterTimestamp,
        long? cuesElementPosition,
        List<TrackInfo> tracks)
    {
        _stream = stream;
        _reader = reader;
        _segmentDataStart = segmentDataStart;
        _segmentEnd = segmentEnd;
        _timestampScale = timestampScale;
        _firstClusterPosition = firstClusterPosition;
        _firstClusterTimestamp = firstClusterTimestamp;
        _cuesElementPosition = cuesElementPosition;
        Tracks = tracks.Select(t => t.Track).ToArray();
        _tracksByNumber = tracks.ToDictionary(t => t.TrackNumber);
        _tracksById = tracks.ToDictionary(t => t.Track.Id, StringComparer.Ordinal);
    }

    public IReadOnlyList<SubtitleTrack> Tracks { get; }

    public TimeSpan StartTime =>
        TimeSpan.FromTicks((long)((Int128)_firstClusterTimestamp * _timestampScale / 100));

    public static MatroskaSubtitleReader Open(Stream stream)
    {
        var reader = new EbmlReader(stream);
        reader.Seek(0);
        if (!reader.TryReadId(out var headerId) || headerId != MatroskaIds.Ebml)
            throw new InvalidDataException("Stream does not start with an EBML header.");
        reader.ReadSize(out var headerSize, out var headerUnknown);
        if (headerUnknown)
            throw new InvalidDataException("EBML header cannot have unknown size.");
        reader.Skip(headerSize);

        if (!reader.TryReadId(out var segmentId) || segmentId != MatroskaIds.Segment)
            throw new InvalidDataException("EBML stream does not contain a Segment element.");
        reader.ReadSize(out var segmentSize, out var segmentUnknown);
        var segmentDataStart = reader.Position;
        var segmentEnd = segmentUnknown ? reader.Length : Math.Min(reader.Length, segmentDataStart + segmentSize);

        long timestampScale = 1_000_000;
        var infoRead = false;
        var tracksRead = false;
        long? seekInfoPos = null;
        long? seekTracksPos = null;
        long? seekCuesPos = null;
        long? cuesElementPos = null;
        long? firstClusterPos = null;
        long firstClusterTimestamp = 0;
        var tracks = new List<TrackInfo>();

        while (reader.Position < segmentEnd)
        {
            var elementStart = reader.Position;
            if (!reader.TryReadId(out var id))
                break;
            reader.ReadSize(out var size, out var unknown);
            if (id == MatroskaIds.Cluster)
            {
                firstClusterPos = elementStart;
                var clusterEnd = unknown ? segmentEnd : Math.Min(segmentEnd, reader.Position + size);
                firstClusterTimestamp = ReadClusterTimestamp(reader, clusterEnd, unknown);
                break;
            }
            if (unknown)
                throw new InvalidDataException($"Unexpected unknown size for element 0x{id:X}.");
            var elementEnd = Math.Min(segmentEnd, reader.Position + size);

            switch (id)
            {
                case MatroskaIds.SeekHead:
                    ParseSeekHead(reader, elementEnd, segmentDataStart, ref seekInfoPos, ref seekTracksPos, ref seekCuesPos);
                    break;
                case MatroskaIds.Info:
                    timestampScale = ParseInfo(reader, elementEnd);
                    infoRead = true;
                    break;
                case MatroskaIds.Tracks:
                    tracks = ParseTracks(reader, elementEnd);
                    tracksRead = true;
                    break;
                case MatroskaIds.Cues:
                    cuesElementPos = elementStart;
                    reader.Seek(elementEnd);
                    break;
                default:
                    reader.Seek(elementEnd);
                    break;
            }
        }

        if (!infoRead && seekInfoPos is { } infoPos && infoPos < segmentEnd)
        {
            reader.Seek(infoPos);
            if (reader.TryReadId(out var id) && id == MatroskaIds.Info)
            {
                reader.ReadSize(out var size, out var unknown);
                if (!unknown)
                    timestampScale = ParseInfo(reader, Math.Min(segmentEnd, reader.Position + size));
            }
        }

        if (!tracksRead && seekTracksPos is { } tracksPos && tracksPos < segmentEnd)
        {
            reader.Seek(tracksPos);
            if (reader.TryReadId(out var id) && id == MatroskaIds.Tracks)
            {
                reader.ReadSize(out var size, out var unknown);
                if (!unknown)
                    tracks = ParseTracks(reader, Math.Min(segmentEnd, reader.Position + size));
            }
        }

        cuesElementPos ??= seekCuesPos;
        return new MatroskaSubtitleReader(stream, reader, segmentDataStart, segmentEnd, timestampScale,
            firstClusterPos, firstClusterTimestamp, cuesElementPos, tracks);
    }

    public SubtitleReadResult Read(IReadOnlyCollection<string> trackIds, MatroskaReadMode mode,
        IProgress<double>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var failures = new Dictionary<string, string>(StringComparer.Ordinal);
        var active = new Dictionary<int, TrackInfo>();
        var drafts = new Dictionary<int, List<RawCue>>();

        foreach (var id in trackIds)
        {
            if (!_tracksById.TryGetValue(id, out var info))
                continue;
            if (info.Track.Format == SubtitleFormat.Graphic)
            {
                failures[id] = "graphic";
                continue;
            }
            if (info.EncodingError is not null)
            {
                failures[id] = info.EncodingError;
                continue;
            }
            active[info.TrackNumber] = info;
            drafts[info.TrackNumber] = [];
        }

        if (active.Count == 0)
        {
            progress?.Report(1.0);
            return new SubtitleReadResult(
                new Dictionary<string, IReadOnlyList<Cue>>(StringComparer.Ordinal),
                failures,
                mode == MatroskaReadMode.ScanOnly ? "scan" : "cues");
        }

        var useCues = false;
        if (mode != MatroskaReadMode.ScanOnly)
        {
            EnsureCuesLoaded();
            if (mode == MatroskaReadMode.CuesOnly)
                useCues = true;
            else if (_cuesByTrack is not null)
                useCues = active.Keys.All(num => _cuesByTrack.TryGetValue(num, out var list) && list.Count > 0 && list.All(e => e.HasRelativePosition));
        }

        if (useCues)
            ReadViaCues(active, drafts, failures, progress, ct);
        else
            ReadViaScan(active, drafts, failures, progress, ct);

        var cues = new Dictionary<string, IReadOnlyList<Cue>>(StringComparer.Ordinal);
        foreach (var (trackNumber, info) in active)
        {
            if (failures.ContainsKey(info.Track.Id))
                continue;
            cues[info.Track.Id] = BuildTrackCues(drafts[trackNumber], info);
        }

        progress?.Report(1.0);
        return new SubtitleReadResult(cues, failures, useCues ? "cues" : "scan");
    }

    private void EnsureCuesLoaded()
    {
        if (_cuesLoaded)
            return;
        _cuesLoaded = true;
        if (_cuesElementPosition is not { } pos || pos >= _segmentEnd)
            return;

        _reader.Seek(pos);
        if (!_reader.TryReadId(out var id) || id != MatroskaIds.Cues)
            return;
        _reader.ReadSize(out var size, out var unknown);
        if (unknown)
            return;
        var cuesEnd = Math.Min(_segmentEnd, _reader.Position + size);
        var map = new Dictionary<int, List<CueIndexEntry>>();

        while (_reader.Position < cuesEnd)
        {
            if (!_reader.TryReadId(out var childId))
                break;
            _reader.ReadSize(out var childSize, out var childUnknown);
            if (childUnknown)
                break;
            var childEnd = Math.Min(cuesEnd, _reader.Position + childSize);
            if (childId == MatroskaIds.CuePoint)
                ParseCuePoint(_reader, childEnd, map);
            else
                _reader.Seek(childEnd);
        }

        _cuesByTrack = map;
    }

    private static void ParseCuePoint(EbmlReader reader, long end, Dictionary<int, List<CueIndexEntry>> map)
    {
        while (reader.Position < end)
        {
            if (!reader.TryReadId(out var id))
                break;
            reader.ReadSize(out var size, out var unknown);
            if (unknown)
                break;
            var childEnd = Math.Min(end, reader.Position + size);
            if (id == MatroskaIds.CueTrackPositions)
            {
                int? track = null;
                long? clusterPos = null;
                long? relativePos = null;
                while (reader.Position < childEnd)
                {
                    if (!reader.TryReadId(out var posId))
                        break;
                    reader.ReadSize(out var posSize, out var posUnknown);
                    if (posUnknown)
                        break;
                    var posEnd = Math.Min(childEnd, reader.Position + posSize);
                    switch (posId)
                    {
                        case MatroskaIds.CueTrack:
                            track = (int)reader.ReadUInt(posSize);
                            break;
                        case MatroskaIds.CueClusterPosition:
                            clusterPos = (long)reader.ReadUInt(posSize);
                            break;
                        case MatroskaIds.CueRelativePosition:
                            relativePos = (long)reader.ReadUInt(posSize);
                            break;
                        default:
                            reader.Seek(posEnd);
                            break;
                    }
                }
                if (track is { } t && clusterPos is { } cp)
                {
                    if (!map.TryGetValue(t, out var list))
                    {
                        list = [];
                        map[t] = list;
                    }
                    list.Add(new CueIndexEntry(cp, relativePos ?? 0, relativePos.HasValue));
                }
            }
            else
            {
                reader.Seek(childEnd);
            }
        }
    }

    private void ReadViaCues(
        Dictionary<int, TrackInfo> active,
        Dictionary<int, List<RawCue>> drafts,
        Dictionary<string, string> failures,
        IProgress<double>? progress,
        CancellationToken ct)
    {
        if (_cuesByTrack is null)
            return;

        var uniqueBlocks = new HashSet<(long ClusterPos, long RelativePos)>();
        var blocks = new List<(long ClusterPos, long RelativePos)>();
        foreach (var trackNumber in active.Keys)
        {
            if (!_cuesByTrack.TryGetValue(trackNumber, out var entries))
                continue;
            foreach (var entry in entries)
            {
                if (!entry.HasRelativePosition)
                    continue;
                var key = (entry.ClusterPosition, entry.RelativePosition);
                if (uniqueBlocks.Add(key))
                    blocks.Add(key);
            }
        }

        blocks.Sort(static (a, b) =>
        {
            var cmp = a.ClusterPos.CompareTo(b.ClusterPos);
            return cmp != 0 ? cmp : a.RelativePos.CompareTo(b.RelativePos);
        });

        var rangePrefetch = _stream as IRangePrefetch;
        const int prefetchBatchSize = 64;
        const int prefetchBlockSize = 4 * 1024;
        const int prefetchConcurrency = 8;

        long cachedClusterPos = -1;
        long cachedClusterDataStart = 0;
        long cachedClusterTimestamp = 0;
        var total = blocks.Count;
        var lastReported = -1.0;

        try
        {
            for (var i = 0; i < total; i++)
            {
                ct.ThrowIfCancellationRequested();
                if (rangePrefetch is not null && i % prefetchBatchSize == 0)
                {
                    var batchEnd = Math.Min(total, i + prefetchBatchSize);
                    var offsets = new List<long>((batchEnd - i) * 2);
                    var prevCluster = cachedClusterPos;
                    for (var j = i; j < batchEnd; j++)
                    {
                        var (cPos, rPos) = blocks[j];
                        if (cPos != prevCluster)
                        {
                            offsets.Add(_segmentDataStart + cPos);
                            prevCluster = cPos;
                        }
                        // Typical MKV Cluster header is 4-byte ID + up to 8-byte VINT size.
                        offsets.Add(_segmentDataStart + cPos + 12 + rPos);
                    }
                    rangePrefetch.PrefetchSmallBlocksAsync(offsets, prefetchBlockSize, prefetchConcurrency, ct)
                        .GetAwaiter().GetResult();
                }

                var (clusterPos, relativePos) = blocks[i];
                if (clusterPos != cachedClusterPos)
                {
                    _reader.Seek(_segmentDataStart + clusterPos);
                    if (!_reader.TryReadId(out var cid) || cid != MatroskaIds.Cluster)
                        continue;
                    _reader.ReadSize(out var csize, out var cunknown);
                    cachedClusterPos = clusterPos;
                    cachedClusterDataStart = _reader.Position;
                    var clusterEnd = cunknown ? _segmentEnd : Math.Min(_segmentEnd, cachedClusterDataStart + csize);
                    cachedClusterTimestamp = ReadClusterTimestamp(_reader, clusterEnd, cunknown);
                }

                _reader.Seek(cachedClusterDataStart + relativePos);
                if (!_reader.TryReadId(out var id))
                    continue;
                _reader.ReadSize(out var size, out var unknown);
                if (unknown)
                    continue;
                var blockEnd = Math.Min(_segmentEnd, _reader.Position + size);
                if (id == MatroskaIds.SimpleBlock)
                    ReadBlockElement(size, null, cachedClusterTimestamp, active, drafts, failures);
                else if (id == MatroskaIds.BlockGroup)
                    ReadBlockGroup(blockEnd, cachedClusterTimestamp, active, drafts, failures);

                if (progress is not null && total > 0)
                {
                    var fraction = (double)(i + 1) / total;
                    if (fraction - lastReported >= 0.01 || i + 1 == total)
                    {
                        lastReported = fraction;
                        progress.Report(fraction);
                    }
                }
            }
        }
        finally
        {
            rangePrefetch?.ClearPrefetchedBlocks();
        }
    }

    private void ReadViaScan(
        Dictionary<int, TrackInfo> active,
        Dictionary<int, List<RawCue>> drafts,
        Dictionary<string, string> failures,
        IProgress<double>? progress,
        CancellationToken ct)
    {
        if (_firstClusterPosition is not { } startPos)
            return;

        _reader.Seek(startPos);
        var totalLength = Math.Max(1L, _segmentEnd);
        var lastReported = -1.0;

        while (_reader.Position < _segmentEnd)
        {
            ct.ThrowIfCancellationRequested();
            if (!_reader.TryReadId(out var id))
                break;
            _reader.ReadSize(out var size, out var unknown);
            if (id != MatroskaIds.Cluster)
            {
                if (unknown)
                    break;
                _reader.Seek(Math.Min(_segmentEnd, _reader.Position + size));
                continue;
            }

            var clusterEnd = unknown ? _segmentEnd : Math.Min(_segmentEnd, _reader.Position + size);
            long clusterTimestamp = 0;

            while (_reader.Position < clusterEnd)
            {
                ct.ThrowIfCancellationRequested();
                var childStart = _reader.Position;
                if (!_reader.TryReadId(out var childId))
                    break;
                if (unknown && MatroskaIds.IsSegmentTopLevel(childId))
                {
                    _reader.Seek(childStart);
                    break;
                }
                _reader.ReadSize(out var childSize, out var childUnknown);
                if (childUnknown)
                    throw new InvalidDataException($"Unexpected unknown size for cluster child 0x{childId:X}.");
                var childEnd = Math.Min(clusterEnd, _reader.Position + childSize);

                switch (childId)
                {
                    case MatroskaIds.Timestamp:
                        clusterTimestamp = (long)_reader.ReadUInt(childSize);
                        break;
                    case MatroskaIds.SimpleBlock:
                        ReadBlockElement(childSize, null, clusterTimestamp, active, drafts, failures);
                        if (_reader.Position != childEnd)
                            _reader.Seek(childEnd);
                        break;
                    case MatroskaIds.BlockGroup:
                        ReadBlockGroup(childEnd, clusterTimestamp, active, drafts, failures);
                        if (_reader.Position != childEnd)
                            _reader.Seek(childEnd);
                        break;
                    default:
                        _reader.Seek(childEnd);
                        break;
                }

                if (progress is not null)
                {
                    var fraction = Math.Min(0.999, (double)_reader.Position / totalLength);
                    if (fraction - lastReported >= 0.01)
                    {
                        lastReported = fraction;
                        progress.Report(fraction);
                    }
                }
            }
        }
    }

    private void ReadBlockGroup(
        long end,
        long clusterTimestamp,
        Dictionary<int, TrackInfo> active,
        Dictionary<int, List<RawCue>> drafts,
        Dictionary<string, string> failures)
    {
        int? trackNumber = null;
        short relativeTimestamp = 0;
        byte flags = 0;
        byte[]? payload = null;
        long? blockDuration = null;

        while (_reader.Position < end)
        {
            if (!_reader.TryReadId(out var id))
                break;
            _reader.ReadSize(out var size, out var unknown);
            if (unknown)
                throw new InvalidDataException("Unexpected unknown size in BlockGroup.");
            var childEnd = Math.Min(end, _reader.Position + size);

            if (id == MatroskaIds.Block)
            {
                var blockStart = _reader.Position;
                var tn = (int)_reader.ReadVInt();
                if (!active.ContainsKey(tn))
                {
                    _reader.Seek(end);
                    return;
                }
                trackNumber = tn;
                var header = _reader.ReadBytes(3);
                relativeTimestamp = BinaryPrimitives.ReadInt16BigEndian(header);
                flags = header[2];
                var payloadLen = childEnd - _reader.Position;
                if (payloadLen < 0)
                    throw new InvalidDataException("Invalid Block payload length.");
                payload = _reader.ReadBytes(payloadLen);
                if (_reader.Position != childEnd)
                    _reader.Seek(childEnd);
            }
            else if (id == MatroskaIds.BlockDuration)
            {
                blockDuration = (long)_reader.ReadUInt(size);
            }
            else
            {
                _reader.Seek(childEnd);
            }
        }

        if (trackNumber is { } num && payload is not null)
            HandleBlock(num, relativeTimestamp, flags, payload, blockDuration, clusterTimestamp, active, drafts, failures);
    }

    private void ReadBlockElement(
        long size,
        long? blockDuration,
        long clusterTimestamp,
        Dictionary<int, TrackInfo> active,
        Dictionary<int, List<RawCue>> drafts,
        Dictionary<string, string> failures)
    {
        var end = Math.Min(_segmentEnd, _reader.Position + size);
        var trackNumber = (int)_reader.ReadVInt();
        if (!active.ContainsKey(trackNumber))
        {
            _reader.Seek(end);
            return;
        }
        var header = _reader.ReadBytes(3);
        var relativeTimestamp = BinaryPrimitives.ReadInt16BigEndian(header);
        var flags = header[2];
        var payloadLen = end - _reader.Position;
        if (payloadLen < 0)
            throw new InvalidDataException("Invalid SimpleBlock payload length.");
        var payload = _reader.ReadBytes(payloadLen);
        HandleBlock(trackNumber, relativeTimestamp, flags, payload, blockDuration, clusterTimestamp, active, drafts, failures);
    }

    private void HandleBlock(
        int trackNumber,
        short relativeTimestamp,
        byte flags,
        byte[] payload,
        long? blockDuration,
        long clusterTimestamp,
        Dictionary<int, TrackInfo> active,
        Dictionary<int, List<RawCue>> drafts,
        Dictionary<string, string> failures)
    {
        if (!active.TryGetValue(trackNumber, out var info))
            return;
        var lacing = (flags >> 1) & 0x03;
        if (lacing != 0)
        {
            failures[info.Track.Id] = "unsupported-lacing";
            active.Remove(trackNumber);
            drafts.Remove(trackNumber);
            return;
        }

        var decoded = DecodePayload(payload, info.Encodings);
        var startNs = (Int128)(clusterTimestamp + relativeTimestamp - _firstClusterTimestamp) * _timestampScale;
        var start = TimeSpan.FromTicks((long)(startNs / 100));

        TimeSpan? end = null;
        if (blockDuration is { } bd)
        {
            var durNs = (Int128)bd * _timestampScale;
            end = start + TimeSpan.FromTicks((long)(durNs / 100));
        }
        else if (info.DefaultDuration is { } dd)
        {
            end = start + TimeSpan.FromTicks((long)(dd / 100));
        }

        drafts[trackNumber].Add(new RawCue(start, end, decoded));
    }

    private static byte[] DecodePayload(byte[] payload, List<FrameEncoding> encodings)
    {
        var data = payload;
        for (var i = encodings.Count - 1; i >= 0; i--)
        {
            var enc = encodings[i];
            if (enc.IsZlib)
            {
                using var input = new MemoryStream(data, writable: false);
                using var zlib = new ZLibStream(input, CompressionMode.Decompress);
                using var output = new MemoryStream();
                zlib.CopyTo(output);
                data = output.ToArray();
            }
            else if (enc.HeaderStripBytes is { Length: > 0 } prefix)
            {
                var combined = new byte[prefix.Length + data.Length];
                Buffer.BlockCopy(prefix, 0, combined, 0, prefix.Length);
                Buffer.BlockCopy(data, 0, combined, prefix.Length, data.Length);
                data = combined;
            }
        }
        return data;
    }

    private static IReadOnlyList<Cue> BuildTrackCues(List<RawCue> rawCues, TrackInfo info)
    {
        var ordered = rawCues.OrderBy(r => r.Start).ToList();
        var drafts = new List<CueDraft>(ordered.Count);

        for (var i = 0; i < ordered.Count; i++)
        {
            var raw = ordered[i];
            var end = raw.End ?? (i + 1 < ordered.Count ? ordered[i + 1].Start : raw.Start + TimeSpan.FromSeconds(5));
            if (end < raw.Start)
                end = raw.Start;

            var trimmedLen = raw.Data.Length;
            while (trimmedLen > 0 && raw.Data[trimmedLen - 1] == 0)
                trimmedLen--;
            var rawText = Encoding.UTF8.GetString(raw.Data, 0, trimmedLen);

            if (info.Track.Format == SubtitleFormat.Srt)
            {
                drafts.Add(new CueDraft(raw.Start, end, rawText.ReplaceLineEndings("\n"), null));
            }
            else
            {
                var parts = rawText.Split(',', 9);
                if (parts.Length < 9)
                {
                    var normalized = rawText.ReplaceLineEndings("\n");
                    drafts.Add(new CueDraft(raw.Start, end, AssText.ToPlainText(normalized), null));
                    continue;
                }
                var textField = parts[8].TrimEnd('\r', '\n');
                var plain = AssText.ToPlainText(textField);
                var rawAss = AssText.FormatDialogue(
                    parts[1], raw.Start, end, parts[2], parts[3],
                    parts[4], parts[5], parts[6], parts[7], textField);
                drafts.Add(new CueDraft(raw.Start, end, plain, rawAss));
            }
        }

        return Cues.Build(drafts);
    }

    private static long ReadClusterTimestamp(EbmlReader reader, long clusterEnd, bool unknownClusterSize)
    {
        while (reader.Position < clusterEnd)
        {
            var start = reader.Position;
            if (!reader.TryReadId(out var id))
                break;
            if (unknownClusterSize && MatroskaIds.IsSegmentTopLevel(id))
            {
                reader.Seek(start);
                break;
            }
            reader.ReadSize(out var size, out var unknown);
            if (unknown)
                break;
            if (id == MatroskaIds.Timestamp)
                return (long)reader.ReadUInt(size);
            reader.Skip(size);
        }
        return 0;
    }

    private static void ParseSeekHead(EbmlReader reader, long end, long segmentDataStart,
        ref long? infoPos, ref long? tracksPos, ref long? cuesPos)
    {
        while (reader.Position < end)
        {
            if (!reader.TryReadId(out var id))
                break;
            reader.ReadSize(out var size, out var unknown);
            if (unknown)
                break;
            var childEnd = Math.Min(end, reader.Position + size);
            if (id == MatroskaIds.Seek)
            {
                uint? seekId = null;
                long? seekPos = null;
                while (reader.Position < childEnd)
                {
                    if (!reader.TryReadId(out var subId))
                        break;
                    reader.ReadSize(out var subSize, out var subUnknown);
                    if (subUnknown)
                        break;
                    var subEnd = Math.Min(childEnd, reader.Position + subSize);
                    if (subId == MatroskaIds.SeekId && subSize is >= 1 and <= 4)
                        seekId = (uint)reader.ReadUInt(subSize);
                    else if (subId == MatroskaIds.SeekPosition)
                        seekPos = (long)reader.ReadUInt(subSize);
                    else
                        reader.Seek(subEnd);
                }
                if (seekId is { } sid && seekPos is { } sp)
                {
                    var absPos = segmentDataStart + sp;
                    if (sid == MatroskaIds.Info && infoPos is null) infoPos = absPos;
                    else if (sid == MatroskaIds.Tracks && tracksPos is null) tracksPos = absPos;
                    else if (sid == MatroskaIds.Cues && cuesPos is null) cuesPos = absPos;
                }
            }
            else
            {
                reader.Seek(childEnd);
            }
        }
    }

    private static long ParseInfo(EbmlReader reader, long end)
    {
        long scale = 1_000_000;
        while (reader.Position < end)
        {
            if (!reader.TryReadId(out var id))
                break;
            reader.ReadSize(out var size, out var unknown);
            if (unknown)
                break;
            var childEnd = Math.Min(end, reader.Position + size);
            if (id == MatroskaIds.TimestampScale)
                scale = (long)reader.ReadUInt(size);
            else
                reader.Seek(childEnd);
        }
        return scale;
    }

    private static List<TrackInfo> ParseTracks(EbmlReader reader, long end)
    {
        var result = new List<TrackInfo>();
        while (reader.Position < end)
        {
            if (!reader.TryReadId(out var id))
                break;
            reader.ReadSize(out var size, out var unknown);
            if (unknown)
                break;
            var childEnd = Math.Min(end, reader.Position + size);
            if (id == MatroskaIds.TrackEntry)
            {
                if (ParseTrackEntry(reader, childEnd) is { } info)
                    result.Add(info);
            }
            else
            {
                reader.Seek(childEnd);
            }
        }
        return result;
    }

    private static TrackInfo? ParseTrackEntry(EbmlReader reader, long end)
    {
        int trackNumber = 0;
        ulong trackType = 0;
        string? codecId = null;
        string? language = null;
        string? languageBcp47 = null;
        string? name = null;
        bool isForced = false;
        ulong? defaultDuration = null;
        var encodings = new List<FrameEncoding>();
        string? encodingError = null;

        while (reader.Position < end)
        {
            if (!reader.TryReadId(out var id))
                break;
            reader.ReadSize(out var size, out var unknown);
            if (unknown)
                break;
            var childEnd = Math.Min(end, reader.Position + size);
            switch (id)
            {
                case MatroskaIds.TrackNumber:
                    trackNumber = (int)reader.ReadUInt(size);
                    break;
                case MatroskaIds.TrackType:
                    trackType = reader.ReadUInt(size);
                    break;
                case MatroskaIds.CodecId:
                    codecId = reader.ReadString(size);
                    break;
                case MatroskaIds.Language:
                    language = reader.ReadString(size);
                    break;
                case MatroskaIds.LanguageBcp47:
                    languageBcp47 = reader.ReadString(size);
                    break;
                case MatroskaIds.Name:
                    name = reader.ReadString(size);
                    break;
                case MatroskaIds.FlagForced:
                    isForced = reader.ReadUInt(size) != 0;
                    break;
                case MatroskaIds.DefaultDuration:
                    defaultDuration = reader.ReadUInt(size);
                    break;
                case MatroskaIds.ContentEncodings:
                    ParseContentEncodings(reader, childEnd, encodings, ref encodingError);
                    break;
                default:
                    reader.Seek(childEnd);
                    break;
            }
        }

        if (trackType != 17 || trackNumber <= 0 || codecId is null)
            return null;

        SubtitleFormat? format = codecId switch
        {
            "S_TEXT/UTF8" => SubtitleFormat.Srt,
            "S_TEXT/ASS" => SubtitleFormat.Ass,
            "S_TEXT/SSA" => SubtitleFormat.Ssa,
            "S_HDMV/PGS" or "S_VOBSUB" or "S_DVBSUB" => SubtitleFormat.Graphic,
            _ => null
        };
        if (format is null)
            return null;

        var resolvedLang = !string.IsNullOrWhiteSpace(languageBcp47)
            ? languageBcp47
            : (!string.IsNullOrWhiteSpace(language) ? language : "eng");
        var resolvedTitle = string.IsNullOrEmpty(name) ? null : name;

        var track = new SubtitleTrack($"mkv:{trackNumber}", resolvedLang, resolvedTitle, isForced, format.Value)
        {
            ContainerTrackNumber = trackNumber,
            ExtractorVersion = ExtractorVersion
        };
        return new TrackInfo(trackNumber, track, defaultDuration, encodings, encodingError);
    }

    private static void ParseContentEncodings(EbmlReader reader, long end, List<FrameEncoding> encodings, ref string? encodingError)
    {
        while (reader.Position < end)
        {
            if (!reader.TryReadId(out var id))
                break;
            reader.ReadSize(out var size, out var unknown);
            if (unknown)
                break;
            var childEnd = Math.Min(end, reader.Position + size);
            if (id != MatroskaIds.ContentEncoding)
            {
                reader.Seek(childEnd);
                continue;
            }

            ulong scope = 1;
            ulong type = 0;
            bool hasEncryption = false;
            ulong compAlgo = 0;
            byte[]? compSettings = null;

            while (reader.Position < childEnd)
            {
                if (!reader.TryReadId(out var subId))
                    break;
                reader.ReadSize(out var subSize, out var subUnknown);
                if (subUnknown)
                    break;
                var subEnd = Math.Min(childEnd, reader.Position + subSize);
                switch (subId)
                {
                    case MatroskaIds.ContentEncodingScope:
                        scope = reader.ReadUInt(subSize);
                        break;
                    case MatroskaIds.ContentEncodingType:
                        type = reader.ReadUInt(subSize);
                        break;
                    case MatroskaIds.ContentEncryption:
                        hasEncryption = true;
                        reader.Seek(subEnd);
                        break;
                    case MatroskaIds.ContentCompression:
                        while (reader.Position < subEnd)
                        {
                            if (!reader.TryReadId(out var compId))
                                break;
                            reader.ReadSize(out var compSize, out var compUnknown);
                            if (compUnknown)
                                break;
                            var compEnd = Math.Min(subEnd, reader.Position + compSize);
                            if (compId == MatroskaIds.ContentCompAlgo)
                                compAlgo = reader.ReadUInt(compSize);
                            else if (compId == MatroskaIds.ContentCompSettings)
                                compSettings = reader.ReadBytes(compSize);
                            else
                                reader.Seek(compEnd);
                        }
                        break;
                    default:
                        reader.Seek(subEnd);
                        break;
                }
            }

            if ((scope & 1) == 0)
                continue;
            if (type == 1 || hasEncryption)
            {
                encodingError ??= "encrypted";
                continue;
            }
            if (type == 0)
            {
                if (compAlgo == 0)
                    encodings.Add(new FrameEncoding(true, null));
                else if (compAlgo == 3)
                    encodings.Add(new FrameEncoding(false, compSettings ?? []));
                else
                    encodingError ??= "unsupported-compression";
            }
            else
            {
                encodingError ??= "unsupported-compression";
            }
        }
    }

    private sealed record TrackInfo(
        int TrackNumber,
        SubtitleTrack Track,
        ulong? DefaultDuration,
        List<FrameEncoding> Encodings,
        string? EncodingError);

    private readonly record struct FrameEncoding(bool IsZlib, byte[]? HeaderStripBytes);
    private readonly record struct CueIndexEntry(long ClusterPosition, long RelativePosition, bool HasRelativePosition);
    private readonly record struct RawCue(TimeSpan Start, TimeSpan? End, byte[] Data);
}
