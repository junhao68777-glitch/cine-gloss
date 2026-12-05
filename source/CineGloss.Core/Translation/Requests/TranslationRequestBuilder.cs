using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation.Reference;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Core.Translation.Requests;

public sealed record UserMessage(string Json, IReadOnlyList<TracePart> Parts);

public static class TranslationRequestBuilder
{
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string BuildUser(
        SeriesGlossary? glossary,
        IReadOnlyList<Cue> before,
        IReadOnlyList<TranslationItem> items,
        IReadOnlyList<Cue> after,
        ReferenceWindow? reference = null) =>
        BuildUserWithParts(glossary, before, items, after, reference).Json;

    public static UserMessage BuildUserWithParts(
        SeriesGlossary? glossary,
        IReadOnlyList<Cue> before,
        IReadOnlyList<TranslationItem> items,
        IReadOnlyList<Cue> after,
        ReferenceWindow? reference = null)
    {
        var buffer = new ArrayBufferWriter<byte>();
        var byteRanges = new List<(TracePartName Name, int StartByte, int EndByte, int Count)>(6);

        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();

            var background = glossary?.Background ?? string.Empty;
            writer.WritePropertyName("series_background");
            writer.Flush();
            var bgStart = buffer.WrittenCount;
            writer.WriteStringValue(background);
            writer.Flush();
            byteRanges.Add((TracePartName.SeriesBackground, bgStart, buffer.WrittenCount, background.Length == 0 ? 0 : 1));

            writer.WritePropertyName("glossary");
            writer.Flush();
            var glossaryStart = buffer.WrittenCount;
            writer.WriteStartArray();
            if (glossary is not null)
            {
                foreach (var entry in glossary.Entries)
                {
                    writer.WriteStartObject();
                    writer.WriteString("source", entry.Source);
                    writer.WriteString("target", entry.Target);
                    writer.WriteEndObject();
                }
            }
            writer.WriteEndArray();
            writer.Flush();
            byteRanges.Add((TracePartName.Glossary, glossaryStart, buffer.WrittenCount, glossary?.Entries.Count ?? 0));

            if (reference is { IsEmpty: false })
            {
                writer.WritePropertyName("reference");
                writer.Flush();
                var referenceStart = buffer.WrittenCount;
                writer.WriteStartArray();
                foreach (var cue in reference.Cues)
                {
                    writer.WriteStartObject();
                    writer.WriteNumber("rid", cue.Rid);
                    writer.WriteString("text", cue.Text);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                writer.Flush();
                byteRanges.Add((TracePartName.Reference, referenceStart, buffer.WrittenCount, reference.Cues.Count));
            }

            writer.WritePropertyName("context_before");
            writer.Flush();
            var beforeStart = buffer.WrittenCount;
            writer.WriteStartArray();
            foreach (var cue in before)
            {
                writer.WriteStartObject();
                writer.WriteNumber("id", cue.Index);
                writer.WriteString("text", cue.Text);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.Flush();
            byteRanges.Add((TracePartName.ContextBefore, beforeStart, buffer.WrittenCount, before.Count));

            writer.WritePropertyName("items");
            writer.Flush();
            var itemsStart = buffer.WrittenCount;
            writer.WriteStartArray();
            foreach (var item in items)
            {
                writer.WriteStartObject();
                writer.WriteNumber("id", item.Id);
                writer.WriteString("text", item.Text);
                if (reference?.RefsByCue.TryGetValue(item.Id, out var refs) == true)
                {
                    writer.WriteStartArray("ref");
                    foreach (var rid in refs)
                        writer.WriteNumberValue(rid);
                    writer.WriteEndArray();
                }
                if (item.Unlisted.Count > 0)
                {
                    writer.WriteStartArray("unlisted");
                    foreach (var word in item.Unlisted)
                        writer.WriteStringValue(word);
                    writer.WriteEndArray();
                }
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.Flush();
            byteRanges.Add((TracePartName.Items, itemsStart, buffer.WrittenCount, items.Count));

            writer.WritePropertyName("context_after");
            writer.Flush();
            var afterStart = buffer.WrittenCount;
            writer.WriteStartArray();
            foreach (var cue in after)
            {
                writer.WriteStartObject();
                writer.WriteNumber("id", cue.Index);
                writer.WriteString("text", cue.Text);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.Flush();
            byteRanges.Add((TracePartName.ContextAfter, afterStart, buffer.WrittenCount, after.Count));

            writer.WriteEndObject();
        }

        var span = buffer.WrittenSpan;
        var json = Encoding.UTF8.GetString(span);
        var parts = new TracePart[byteRanges.Count];
        for (var i = 0; i < byteRanges.Count; i++)
        {
            var (name, startByte, endByte, count) = byteRanges[i];
            var startChar = Encoding.UTF8.GetCharCount(span[..startByte]);
            var endChar = Encoding.UTF8.GetCharCount(span[..endByte]);
            parts[i] = new TracePart(name, startChar, endChar - startChar, count);
        }

        return new UserMessage(json, parts);
    }
}
