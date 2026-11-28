using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Translation.Requests;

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
        IReadOnlyList<Cue> after)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteString("series_background", glossary?.Background ?? string.Empty);

            writer.WriteStartArray("glossary");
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

            writer.WriteStartArray("context_before");
            foreach (var cue in before)
            {
                writer.WriteStartObject();
                writer.WriteNumber("id", cue.Index);
                writer.WriteString("text", cue.Text);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();

            writer.WriteStartArray("items");
            foreach (var item in items)
            {
                writer.WriteStartObject();
                writer.WriteNumber("id", item.Id);
                writer.WriteString("text", item.Text);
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

            writer.WriteStartArray("context_after");
            foreach (var cue in after)
            {
                writer.WriteStartObject();
                writer.WriteNumber("id", cue.Index);
                writer.WriteString("text", cue.Text);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
