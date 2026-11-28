using System.Buffers.Binary;
using System.Text;

namespace CineGloss.Infrastructure.Tests.Subtitles;

internal static class EbmlTestWriter
{
    public static byte[] Element(uint id, byte[] payload, bool unknownSize = false)
    {
        using var ms = new MemoryStream();
        WriteId(ms, id);
        if (unknownSize)
            ms.WriteByte(0xFF);
        else
            WriteSize(ms, payload.Length);
        ms.Write(payload);
        return ms.ToArray();
    }

    public static byte[] UIntElement(uint id, ulong value)
    {
        var bytes = new byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(bytes, value);
        var start = 0;
        while (start < 7 && bytes[start] == 0)
            start++;
        return Element(id, bytes[start..]);
    }

    public static byte[] StringElement(uint id, string value) => Element(id, Encoding.UTF8.GetBytes(value));

    public static byte[] Concat(params byte[][] parts)
    {
        var total = parts.Sum(p => p.Length);
        var result = new byte[total];
        var offset = 0;
        foreach (var part in parts)
        {
            Buffer.BlockCopy(part, 0, result, offset, part.Length);
            offset += part.Length;
        }
        return result;
    }

    public static byte[] BlockPayload(int trackNumber, short relativeTime, byte flags, byte[] data)
    {
        var result = new byte[4 + data.Length];
        result[0] = (byte)(0x80 | trackNumber);
        BinaryPrimitives.WriteInt16BigEndian(result.AsSpan(1, 2), relativeTime);
        result[3] = flags;
        Buffer.BlockCopy(data, 0, result, 4, data.Length);
        return result;
    }

    public static byte[] BuildFile(
        byte[] tracksPayload,
        IReadOnlyList<(byte[] Cluster, bool UnknownSize)> clusters,
        IReadOnlyList<(int TrackNumber, int ClusterIndex, long RelativePos)>? cueEntries = null,
        ulong timestampScale = 1_000_000)
    {
        var ebmlHeader = Element(0x1A45DFA3, StringElement(0x4282, "matroska"));
        var info = Element(0x1549A966, UIntElement(0x2AD7B1, timestampScale));
        var tracks = Element(0x1654AE6B, tracksPayload);

        var clusterElements = clusters.Select(c => Element(0x1F43B675, c.Cluster, c.UnknownSize)).ToArray();

        byte[] cues = [];
        if (cueEntries is { Count: > 0 })
        {
            // Two-pass: compute cluster positions relative to Segment data start.
            byte[] BuildCues(long[] clusterPositions)
            {
                var points = cueEntries.Select(e =>
                    Element(0xBB, Concat(
                        UIntElement(0xB3, 0),
                        Element(0xB7, Concat(
                            UIntElement(0xF7, (ulong)e.TrackNumber),
                            UIntElement(0xF1, (ulong)clusterPositions[e.ClusterIndex]),
                            UIntElement(0xF0, (ulong)e.RelativePos)))))).ToArray();
                return Element(0x1C53BB6B, Concat(points));
            }

            var dummyPositions = new long[clusterElements.Length];
            var firstCues = BuildCues(dummyPositions);
            for (var pass = 0; pass < 3; pass++)
            {
                var offset = (long)info.Length + tracks.Length + firstCues.Length;
                var positions = new long[clusterElements.Length];
                for (var i = 0; i < clusterElements.Length; i++)
                {
                    positions[i] = offset;
                    offset += clusterElements[i].Length;
                }
                firstCues = BuildCues(positions);
            }
            cues = firstCues;
        }

        var segmentPayload = Concat([info, tracks, cues, .. clusterElements]);
        var segment = Element(0x18538067, segmentPayload);
        return Concat(ebmlHeader, segment);
    }

    private static void WriteId(Stream stream, uint id)
    {
        if (id > 0xFFFFFF) stream.WriteByte((byte)(id >> 24));
        if (id > 0xFFFF) stream.WriteByte((byte)(id >> 16));
        if (id > 0xFF) stream.WriteByte((byte)(id >> 8));
        stream.WriteByte((byte)id);
    }

    private static void WriteSize(Stream stream, long size)
    {
        Span<byte> buf = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(buf, (ulong)size | 0x0100000000000000UL);
        stream.Write(buf);
    }
}
