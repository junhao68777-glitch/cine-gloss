using System.Text;

namespace CineGloss.Infrastructure.Subtitles.Matroska;

internal sealed class EbmlReader
{
    private const int BufferSize = 65536;
    private readonly Stream _stream;
    private readonly byte[] _buffer = new byte[BufferSize];
    private long _bufferStart;
    private int _bufferPos;
    private int _bufferLen;

    public EbmlReader(Stream stream)
    {
        if (!stream.CanRead || !stream.CanSeek)
            throw new ArgumentException("Stream must be readable and seekable.", nameof(stream));
        _stream = stream;
        _bufferStart = stream.Position;
    }

    public long Position => _bufferStart + _bufferPos;
    public long Length => _stream.Length;

    public void Seek(long position)
    {
        if (position < 0)
            throw new InvalidDataException("Negative EBML stream position.");
        if (position >= _bufferStart && position <= _bufferStart + _bufferLen)
        {
            _bufferPos = (int)(position - _bufferStart);
            return;
        }
        _stream.Position = position;
        _bufferStart = position;
        _bufferPos = 0;
        _bufferLen = 0;
    }

    public void Skip(long count)
    {
        if (count < 0)
            throw new InvalidDataException("Negative EBML skip count.");
        Seek(Position + count);
    }

    public bool TryReadId(out uint id)
    {
        id = 0;
        var first = ReadByteCore();
        if (first < 0)
            return false;
        var length = VIntLength((byte)first);
        if (length is < 1 or > 4)
            throw new InvalidDataException($"Invalid EBML element ID leading byte 0x{first:X2}.");
        uint value = (uint)first;
        for (var i = 1; i < length; i++)
        {
            var next = ReadByteCore();
            if (next < 0)
                throw new InvalidDataException("Unexpected end of stream while reading EBML ID.");
            value = (value << 8) | (uint)next;
        }
        id = value;
        return true;
    }

    public void ReadSize(out long size, out bool unknown)
    {
        var first = ReadByteCore();
        if (first < 0)
            throw new InvalidDataException("Unexpected end of stream while reading EBML size.");
        var length = VIntLength((byte)first);
        if (length is < 1 or > 8)
            throw new InvalidDataException($"Invalid EBML size leading byte 0x{first:X2}.");
        var mask = (1 << (8 - length)) - 1;
        ulong value = (ulong)(first & mask);
        for (var i = 1; i < length; i++)
        {
            var next = ReadByteCore();
            if (next < 0)
                throw new InvalidDataException("Unexpected end of stream while reading EBML size.");
            value = (value << 8) | (uint)next;
        }
        var allOnes = (1UL << (7 * length)) - 1;
        if (value == allOnes)
        {
            size = -1;
            unknown = true;
            return;
        }
        if (value > long.MaxValue)
            throw new InvalidDataException("EBML element size exceeds Int64 range.");
        size = (long)value;
        unknown = false;
    }

    public ulong ReadVInt()
    {
        var first = ReadByteCore();
        if (first < 0)
            throw new InvalidDataException("Unexpected end of stream while reading EBML VINT.");
        var length = VIntLength((byte)first);
        if (length is < 1 or > 8)
            throw new InvalidDataException($"Invalid EBML VINT leading byte 0x{first:X2}.");
        var mask = (1 << (8 - length)) - 1;
        ulong value = (ulong)(first & mask);
        for (var i = 1; i < length; i++)
        {
            var next = ReadByteCore();
            if (next < 0)
                throw new InvalidDataException("Unexpected end of stream while reading EBML VINT.");
            value = (value << 8) | (uint)next;
        }
        return value;
    }

    public ulong ReadUInt(long length)
    {
        if (length is < 0 or > 8)
            throw new InvalidDataException($"Invalid EBML unsigned integer length {length}.");
        ulong value = 0;
        for (var i = 0; i < length; i++)
        {
            var next = ReadByteCore();
            if (next < 0)
                throw new InvalidDataException("Unexpected end of stream while reading EBML integer.");
            value = (value << 8) | (uint)next;
        }
        return value;
    }

    public string ReadString(long length)
    {
        if (length == 0)
            return "";
        var bytes = ReadBytes(length);
        var trimmed = bytes.Length;
        while (trimmed > 0 && bytes[trimmed - 1] == 0)
            trimmed--;
        return Encoding.UTF8.GetString(bytes, 0, trimmed);
    }

    public byte[] ReadBytes(long length)
    {
        if (length is < 0 or > int.MaxValue)
            throw new InvalidDataException($"Invalid EBML byte length {length}.");
        var result = new byte[(int)length];
        var offset = 0;
        while (offset < result.Length)
        {
            if (_bufferPos == _bufferLen && !FillBuffer())
                throw new InvalidDataException("Unexpected end of stream while reading EBML payload.");
            var toCopy = Math.Min(result.Length - offset, _bufferLen - _bufferPos);
            Buffer.BlockCopy(_buffer, _bufferPos, result, offset, toCopy);
            _bufferPos += toCopy;
            offset += toCopy;
        }
        return result;
    }

    private int ReadByteCore()
    {
        if (_bufferPos < _bufferLen)
            return _buffer[_bufferPos++];
        if (!FillBuffer())
            return -1;
        return _buffer[_bufferPos++];
    }

    private bool FillBuffer()
    {
        _bufferStart += _bufferPos;
        _bufferPos = 0;
        if (_stream.Position != _bufferStart)
            _stream.Position = _bufferStart;
        _bufferLen = _stream.Read(_buffer, 0, _buffer.Length);
        return _bufferLen > 0;
    }

    private static int VIntLength(byte first)
    {
        if (first == 0)
            return 0;
        var length = 1;
        var mask = 0x80;
        while ((first & mask) == 0)
        {
            mask >>= 1;
            length++;
        }
        return length;
    }
}
