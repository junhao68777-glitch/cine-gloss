using System.Globalization;
using System.Text;

namespace CineGloss.App.Android.Diagnostics;

internal sealed record TombstoneSummary(
    int Signal,
    string? SignalName,
    string? AbortMessage,
    string? ThreadName,
    IReadOnlyList<string> Frames)
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static TombstoneSummary? TryParse(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return null;

        try
        {
            if (!TryReadHeader(data, out var signal, out var signalName, out var abortMessage, out var threadId))
                return null;
            if (!TryReadTargetThread(data, threadId, out var threadName, out var frames))
                return null;

            return new TombstoneSummary(signal, signalName, abortMessage, threadName, frames);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    private static bool TryReadHeader(ReadOnlySpan<byte> data, out int signal, out string? signalName,
        out string? abortMessage, out uint threadId)
    {
        signal = 0;
        signalName = null;
        abortMessage = null;
        threadId = 0;
        var reader = new ProtoReader(data);
        while (reader.TryReadTag(out var field, out var wireType))
        {
            switch (field)
            {
                case 6:
                    if (wireType != 0 || !reader.TryReadVarint(out var tid) || tid > uint.MaxValue)
                        return false;
                    threadId = (uint)tid;
                    break;
                case 10:
                    if (wireType != 2 || !reader.TryReadBytes(out var signalData) ||
                        !TryReadSignal(signalData, out signal, out signalName))
                        return false;
                    break;
                case 14:
                    if (wireType != 2 || !reader.TryReadBytes(out var messageData) ||
                        !TryReadString(messageData, out abortMessage))
                        return false;
                    break;
                default:
                    if (!reader.TrySkip(wireType))
                        return false;
                    break;
            }
        }

        return reader.AtEnd;
    }

    private static bool TryReadSignal(ReadOnlySpan<byte> data, out int signal, out string? name)
    {
        signal = 0;
        name = null;
        var reader = new ProtoReader(data);
        while (reader.TryReadTag(out var field, out var wireType))
        {
            switch (field)
            {
                case 1:
                    if (wireType != 0 || !reader.TryReadVarint(out var number))
                        return false;
                    signal = unchecked((int)number);
                    break;
                case 2:
                    if (wireType != 2 || !reader.TryReadBytes(out var nameData) || !TryReadString(nameData, out name))
                        return false;
                    break;
                default:
                    if (!reader.TrySkip(wireType))
                        return false;
                    break;
            }
        }

        return reader.AtEnd;
    }

    private static bool TryReadTargetThread(ReadOnlySpan<byte> data, uint targetThreadId, out string? name,
        out IReadOnlyList<string> frames)
    {
        name = null;
        frames = Array.Empty<string>();
        var reader = new ProtoReader(data);
        while (reader.TryReadTag(out var field, out var wireType))
        {
            if (field == 16)
            {
                if (wireType != 2 || !reader.TryReadBytes(out var entry) ||
                    !TryReadThreadEntry(entry, out var threadId, out var threadData))
                    return false;
                if (threadId == targetThreadId && !TryReadThread(threadData, out name, out frames))
                    return false;
            }
            else if (!reader.TrySkip(wireType))
            {
                return false;
            }
        }

        return reader.AtEnd;
    }

    private static bool TryReadThreadEntry(ReadOnlySpan<byte> data, out uint threadId, out ReadOnlySpan<byte> threadData)
    {
        threadId = 0;
        threadData = ReadOnlySpan<byte>.Empty;
        var reader = new ProtoReader(data);
        while (reader.TryReadTag(out var field, out var wireType))
        {
            switch (field)
            {
                case 1:
                    if (wireType != 0 || !reader.TryReadVarint(out var key) || key > uint.MaxValue)
                        return false;
                    threadId = (uint)key;
                    break;
                case 2:
                    if (wireType != 2 || !reader.TryReadBytes(out threadData))
                        return false;
                    break;
                default:
                    if (!reader.TrySkip(wireType))
                        return false;
                    break;
            }
        }

        return reader.AtEnd;
    }

    private static bool TryReadThread(ReadOnlySpan<byte> data, out string? name, out IReadOnlyList<string> frames)
    {
        name = null;
        frames = Array.Empty<string>();
        var frameLines = new List<string>(32);
        var reader = new ProtoReader(data);
        var frameIndex = 0;
        while (reader.TryReadTag(out var field, out var wireType))
        {
            switch (field)
            {
                case 2:
                    if (wireType != 2 || !reader.TryReadBytes(out var nameData) || !TryReadString(nameData, out name))
                        return false;
                    break;
                case 4:
                    if (wireType != 2 || !reader.TryReadBytes(out var frameData) ||
                        !TryReadFrame(frameData, frameIndex, out var frameLine))
                        return false;
                    if (frameIndex < 32)
                        frameLines.Add(frameLine);
                    frameIndex++;
                    break;
                default:
                    if (!reader.TrySkip(wireType))
                        return false;
                    break;
            }
        }

        frames = frameLines;
        return reader.AtEnd;
    }

    private static bool TryReadFrame(ReadOnlySpan<byte> data, int frameIndex, out string line)
    {
        ulong? relativePc = null;
        ulong? functionOffset = null;
        string? functionName = null;
        string? fileName = null;
        string? buildId = null;
        var reader = new ProtoReader(data);
        while (reader.TryReadTag(out var field, out var wireType))
        {
            switch (field)
            {
                case 1:
                    if (wireType != 0 || !reader.TryReadVarint(out var pc))
                        return Fail(out line);
                    relativePc = pc;
                    break;
                case 4:
                    if (wireType != 2 || !reader.TryReadBytes(out var functionData) ||
                        !TryReadString(functionData, out functionName))
                        return Fail(out line);
                    break;
                case 5:
                    if (wireType != 0 || !reader.TryReadVarint(out var offset))
                        return Fail(out line);
                    functionOffset = offset;
                    break;
                case 6:
                    if (wireType != 2 || !reader.TryReadBytes(out var fileData) || !TryReadString(fileData, out fileName))
                        return Fail(out line);
                    break;
                case 8:
                    if (wireType != 2 || !reader.TryReadBytes(out var buildIdData) || !TryReadString(buildIdData, out buildId))
                        return Fail(out line);
                    break;
                default:
                    if (!reader.TrySkip(wireType))
                        return Fail(out line);
                    break;
            }
        }

        if (!reader.AtEnd)
            return Fail(out line);

        var text = new StringBuilder();
        text.Append('#').Append(frameIndex.ToString("00", CultureInfo.InvariantCulture)).Append(" pc");
        if (relativePc is { } pcValue)
            text.Append(' ').Append(pcValue.ToString("x", CultureInfo.InvariantCulture));
        if (!string.IsNullOrEmpty(fileName))
            text.Append(' ').Append(fileName);
        if (!string.IsNullOrEmpty(functionName))
        {
            text.Append(" (").Append(functionName);
            if (functionOffset is { } offsetValue)
                text.Append('+').Append(offsetValue.ToString("x", CultureInfo.InvariantCulture));
            text.Append(')');
        }
        if (!string.IsNullOrEmpty(buildId))
            text.Append(" (BuildId: ").Append(buildId).Append(')');
        line = text.ToString();
        return true;
    }

    private static bool TryReadString(ReadOnlySpan<byte> data, out string? value)
    {
        value = StrictUtf8.GetString(data);
        return true;
    }

    private static bool Fail(out string line)
    {
        line = string.Empty;
        return false;
    }

    private ref struct ProtoReader(ReadOnlySpan<byte> data)
    {
        private readonly ReadOnlySpan<byte> data = data;
        private int position;
        private bool faulted;

        public bool AtEnd => position == data.Length && !faulted;

        public bool TryReadTag(out int field, out int wireType)
        {
            field = 0;
            wireType = 0;
            if (AtEnd)
                return false;
            if (!TryReadVarint(out var tag) || tag > uint.MaxValue)
            {
                faulted = true;
                return false;
            }
            var fieldValue = tag >> 3;
            if (fieldValue is 0 or > 0x1fffffff)
            {
                faulted = true;
                return false;
            }
            field = (int)fieldValue;
            wireType = (int)(tag & 7);
            return true;
        }

        public bool TryReadVarint(out ulong value)
        {
            value = 0;
            for (var index = 0; index < 10; index++)
            {
                if (position >= data.Length)
                    return false;
                var current = data[position++];
                if (index == 9 && (current & 0xfe) != 0)
                    return false;
                value |= (ulong)(current & 0x7f) << (index * 7);
                if ((current & 0x80) == 0)
                    return true;
            }

            return false;
        }

        public bool TryReadBytes(out ReadOnlySpan<byte> value)
        {
            value = ReadOnlySpan<byte>.Empty;
            if (!TryReadVarint(out var length) || length > int.MaxValue || length > (ulong)(data.Length - position))
                return false;
            value = data.Slice(position, (int)length);
            position += (int)length;
            return true;
        }

        public bool TrySkip(int wireType)
        {
            switch (wireType)
            {
                case 0:
                    return TryReadVarint(out _);
                case 1:
                    return TrySkipFixed(8);
                case 2:
                    return TryReadBytes(out _);
                case 5:
                    return TrySkipFixed(4);
                default:
                    return false;
            }
        }

        private bool TrySkipFixed(int length)
        {
            if (data.Length - position < length)
                return false;
            position += length;
            return true;
        }
    }
}
