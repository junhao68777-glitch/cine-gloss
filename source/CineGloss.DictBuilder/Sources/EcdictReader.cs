using System.Globalization;

namespace CineGloss.DictBuilder.Sources;

internal sealed record EcdictRow(
    string Word,
    string Phonetic,
    string Translation,
    string Tag,
    string Exchange,
    int Frq);

internal static class EcdictReader
{
    public static IEnumerable<EcdictRow> Read(TextReader reader)
    {
        using var enumerator = CsvReader.ReadRows(reader).GetEnumerator();
        if (!enumerator.MoveNext())
            yield break;

        var header = enumerator.Current;
        var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < header.Count; i++)
            index[header[i].Trim().TrimStart('\uFEFF')] = i;

        var wordIdx = index.GetValueOrDefault("word", -1);
        var phoneticIdx = index.GetValueOrDefault("phonetic", -1);
        var translationIdx = index.GetValueOrDefault("translation", -1);
        var tagIdx = index.GetValueOrDefault("tag", -1);
        var exchangeIdx = index.GetValueOrDefault("exchange", -1);
        var frqIdx = index.GetValueOrDefault("frq", -1);

        while (enumerator.MoveNext())
        {
            var cols = enumerator.Current;
            var word = Get(cols, wordIdx);
            if (string.IsNullOrWhiteSpace(word))
                continue;

            var frqText = Get(cols, frqIdx);
            _ = int.TryParse(frqText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var frq);

            yield return new EcdictRow(
                word.Trim(),
                Get(cols, phoneticIdx),
                Get(cols, translationIdx),
                Get(cols, tagIdx),
                Get(cols, exchangeIdx),
                frq);
        }
    }

    private static string Get(IReadOnlyList<string> cols, int idx) =>
        idx >= 0 && idx < cols.Count ? cols[idx] : "";
}
