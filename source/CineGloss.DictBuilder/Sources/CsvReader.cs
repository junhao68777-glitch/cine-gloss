using System.Text;

namespace CineGloss.DictBuilder.Sources;

internal static class CsvReader
{
    public static IEnumerable<IReadOnlyList<string>> ReadRows(TextReader reader)
    {
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var hasContent = false;

        int next;
        while ((next = reader.Read()) != -1)
        {
            var ch = (char)next;
            hasContent = true;

            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (reader.Peek() == '"')
                    {
                        reader.Read();
                        field.Append('"');
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(ch);
                }
            }
            else
            {
                if (ch == '"' && field.Length == 0)
                {
                    inQuotes = true;
                }
                else if (ch == ',')
                {
                    row.Add(field.ToString());
                    field.Clear();
                }
                else if (ch == '\r')
                {
                    if (reader.Peek() == '\n')
                        reader.Read();
                    row.Add(field.ToString());
                    field.Clear();
                    yield return row;
                    row = [];
                    hasContent = false;
                }
                else if (ch == '\n')
                {
                    row.Add(field.ToString());
                    field.Clear();
                    yield return row;
                    row = [];
                    hasContent = false;
                }
                else
                {
                    field.Append(ch);
                }
            }
        }

        if (hasContent || row.Count > 0 || field.Length > 0)
        {
            row.Add(field.ToString());
            yield return row;
        }
    }
}
