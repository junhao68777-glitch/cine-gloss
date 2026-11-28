using System.Globalization;
using System.Text;
using CineGloss.DictBuilder.Build;
using CineGloss.DictBuilder.Sources;

namespace CineGloss.DictBuilder;

internal static class Program
{
    private static int Main(string[] args)
    {
        string? ecdictPath = null;
        string? britfonePath = null;
        string? cmudictPath = null;
        string? outPath = null;
        int? sampleCount = null;
        string? sampleOut = null;

        for (var i = 0; i < args.Length; i++)
        {
            var flag = args[i];
            if (i + 1 >= args.Length)
                return UsageError($"Missing value for {flag}");

            var value = args[++i];
            switch (flag)
            {
                case "--ecdict": ecdictPath = value; break;
                case "--britfone": britfonePath = value; break;
                case "--cmudict": cmudictPath = value; break;
                case "--out": outPath = value; break;
                case "--sample":
                    if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
                        return UsageError($"Invalid --sample value: {value}");
                    sampleCount = parsed;
                    break;
                case "--sample-out": sampleOut = value; break;
                default:
                    return UsageError($"Unknown option: {flag}");
            }
        }

        if (string.IsNullOrWhiteSpace(ecdictPath) ||
            string.IsNullOrWhiteSpace(britfonePath) ||
            string.IsNullOrWhiteSpace(cmudictPath) ||
            string.IsNullOrWhiteSpace(outPath))
        {
            return UsageError("Required: --ecdict <csv> --britfone <csv> --cmudict <dict> --out <db>");
        }

        if (sampleCount.HasValue != !string.IsNullOrWhiteSpace(sampleOut))
            return UsageError("--sample and --sample-out must be provided together.");

        try
        {
            IReadOnlyDictionary<string, IReadOnlyList<string>> britfone;
            using (var reader = new StreamReader(britfonePath, Encoding.UTF8))
                britfone = BritfoneReader.Read(reader);

            IReadOnlyDictionary<string, IReadOnlyList<string>> cmudict;
            using (var reader = new StreamReader(cmudictPath, Encoding.UTF8))
                cmudict = CmudictReader.Read(reader);

            DictData data;
            using (var reader = new StreamReader(ecdictPath, Encoding.UTF8))
                data = DictBuild.Build(EcdictReader.Read(reader), britfone, cmudict);

            DictWriter.Write(outPath, data);

            if (sampleCount.HasValue && sampleOut is not null)
                PhoneticSample.Write(sampleOut, data.Words, sampleCount.Value);

            Console.WriteLine($"dict.words={data.Words.Count} lemmas={data.Lemmas.Count} phrases={data.Phrases.Count}");
            foreach (var line in CoverageStats.Compute(data.Words))
            {
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "dict.coverage set={0} n={1} uk={2:F1}% us={3:F1}% both={4:F1}%",
                    line.Set, line.Count, line.Uk, line.Us, line.Both));
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static int UsageError(string message)
    {
        Console.Error.WriteLine(message);
        return 2;
    }
}
