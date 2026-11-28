using System.Runtime.CompilerServices;
using System.Text;

namespace CineGloss.Infrastructure.Translation;

internal static class SseReader
{
    public static async IAsyncEnumerable<string> ReadEventsAsync(
        Stream stream,
        Action<int> onBytes,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var buffer = new byte[8192];
        var charBuffer = new char[8192];
        var decoder = Encoding.UTF8.GetDecoder();
        var lineBuilder = new StringBuilder();
        var dataLines = new List<string>();

        while (true)
        {
            var read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false);
            if (read == 0)
            {
                var remainingChars = decoder.GetChars(ReadOnlySpan<byte>.Empty, charBuffer, flush: true);
                if (remainingChars > 0)
                    lineBuilder.Append(charBuffer, 0, remainingChars);

                if (lineBuilder.Length > 0)
                {
                    var tail = TrimTrailingCarriageReturn(lineBuilder.ToString());
                    lineBuilder.Clear();
                    if (ProcessLine(tail, dataLines, out var evt))
                    {
                        if (evt is null)
                            yield break;
                        yield return evt;
                    }
                }

                if (dataLines.Count > 0)
                {
                    var payload = string.Join('\n', dataLines);
                    dataLines.Clear();
                    if (!string.Equals(payload, "[DONE]", StringComparison.Ordinal))
                        yield return payload;
                }

                yield break;
            }

            onBytes(read);
            var charCount = decoder.GetChars(buffer.AsSpan(0, read), charBuffer, flush: false);
            for (var i = 0; i < charCount; i++)
            {
                var ch = charBuffer[i];
                if (ch == '\n')
                {
                    var line = TrimTrailingCarriageReturn(lineBuilder.ToString());
                    lineBuilder.Clear();
                    if (ProcessLine(line, dataLines, out var evt))
                    {
                        if (evt is null)
                            yield break;
                        yield return evt;
                    }
                }
                else
                {
                    lineBuilder.Append(ch);
                }
            }
        }
    }

    private static string TrimTrailingCarriageReturn(string line) =>
        line.Length > 0 && line[^1] == '\r' ? line[..^1] : line;

    private static bool ProcessLine(string line, List<string> dataLines, out string? completedEvent)
    {
        completedEvent = null;
        if (line.Length == 0)
        {
            if (dataLines.Count == 0)
                return false;

            var payload = string.Join('\n', dataLines);
            dataLines.Clear();
            if (string.Equals(payload, "[DONE]", StringComparison.Ordinal))
            {
                completedEvent = null;
                return true;
            }

            completedEvent = payload;
            return true;
        }

        if (line[0] == ':')
            return false;

        if (line.StartsWith("data:", StringComparison.Ordinal))
        {
            var value = line.Length > 5 && line[5] == ' ' ? line[6..] : line[5..];
            dataLines.Add(value);
        }

        return false;
    }
}
