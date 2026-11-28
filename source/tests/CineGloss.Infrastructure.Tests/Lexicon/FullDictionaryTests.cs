using System.Diagnostics;
using System.Globalization;
using System.Text;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Lexicon;
using CineGloss.Infrastructure.Playback;
using CineGloss.Infrastructure.Subtitles;
using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Tests.Lexicon;

public sealed class FullDictionaryTests
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    private static string DictPath()
    {
        var depsDir = Environment.GetEnvironmentVariable("CINEGLOSS_DEPS_DIR");
        if (string.IsNullOrWhiteSpace(depsDir))
            depsDir = Path.Combine(TestPaths.RepoRoot, "tmp", "deps");
        return Path.Combine(depsDir, "dict", "dict.db");
    }

    private static SqliteLexiconStore OpenFullDict()
    {
        var path = DictPath();
        Assert.True(File.Exists(path), $"Full dict.db not found at {path}");
        var store = SqliteLexiconStore.TryOpen(path, new NullLog());
        Assert.NotNull(store);
        return store;
    }

    [Fact(Explicit = true)]
    public void Acceptance_words_resolve()
    {
        using var store = OpenFullDict();
        var lexicon = new StoreLexicon(store);

        Assert.Equal("run", lexicon.Lookup("running")?.Entry.Word);
        Assert.Equal("go", lexicon.Lookup("went")?.Entry.Word);
        Assert.Equal("city", lexicon.Lookup("cities")?.Entry.Word);

        var lookUp = lexicon.Analyze(CueText.Segment("I want to look up a word"));
        Assert.Contains(lookUp.Phrases, static p => p.Phrase.Phrase == "look up");

        var giveIn = lexicon.Analyze(CueText.Segment("Don't give in now"));
        Assert.Contains(giveIn.Phrases, static p => p.Phrase.Phrase == "give in");
    }

    [Fact(Explicit = true)]
    public void Lookup_and_analyze_are_fast()
    {
        var path = DictPath();
        using var store = OpenFullDict();
        var lexicon = new StoreLexicon(store);

        var words = new List<string>(2000);
        using (var conn = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT word FROM word ORDER BY word LIMIT 1000 OFFSET 50000;";
            using var reader = cmd.ExecuteReader();
            var idx = 0;
            while (reader.Read())
            {
                var w = reader.GetString(0);
                words.Add(w);
                words.Add((idx++ % 3) switch
                {
                    0 => w + "s",
                    1 => w + "ed",
                    _ => w + "ing",
                });
            }
        }
        Assert.Equal(2000, words.Count);

        var swLookup = Stopwatch.StartNew();
        foreach (var w in words)
            _ = lexicon.Lookup(w);
        swLookup.Stop();
        var avgLookupMs = swLookup.Elapsed.TotalMilliseconds / words.Count;

        var dialogueLines = ReadSampleDialogue();
        var segmented = dialogueLines.Select(CueText.Segment).ToArray();
        const int rounds = 50;
        var swAnalyze = Stopwatch.StartNew();
        for (var r = 0; r < rounds; r++)
        {
            foreach (var segs in segmented)
                _ = lexicon.Analyze(segs);
        }
        swAnalyze.Stop();
        var avgAnalyzeMs = swAnalyze.Elapsed.TotalMilliseconds / (segmented.Length * rounds);

        var summary = string.Format(
            CultureInfo.InvariantCulture,
            "lookup_avg_ms={0:F4} analyze_avg_ms={1:F4}",
            avgLookupMs, avgAnalyzeMs);

        var outDir = Path.Combine(TestPaths.RepoRoot, "tmp", "m3-t02");
        Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, "perf.txt"), summary + Environment.NewLine);
        TestContext.Current.TestOutputHelper?.WriteLine(summary);

        Assert.True(avgLookupMs < 1.0, $"Average Lookup too slow: {avgLookupMs:F4} ms");
        Assert.True(avgAnalyzeMs < 10.0, $"Average Analyze too slow: {avgAnalyzeMs:F4} ms");
    }

    [Fact(Explicit = true)]
    public void Sample_dialogue_dump()
    {
        using var store = OpenFullDict();
        var lexicon = new StoreLexicon(store);
        var dialogueLines = ReadSampleDialogue();

        var outDir = Path.Combine(TestPaths.RepoRoot, "tmp", "m3-t02");
        Directory.CreateDirectory(outDir);
        var outPath = Path.Combine(outDir, "sample-lookup.txt");

        using var writer = new StreamWriter(outPath, false, new UTF8Encoding(false));
        for (var cue = 0; cue < dialogueLines.Count; cue++)
        {
            var analysis = lexicon.Analyze(CueText.Segment(dialogueLines[cue]));
            for (var u = 0; u < analysis.Units.Count; u++)
            {
                var unit = analysis.Units[u];
                var headword = unit.Lookup?.Entry.Headword ?? "(未收录)";
                var hint = unit.Lookup?.InflectedFrom is not null
                    ? $"{unit.Lookup.InflectedFrom}→{unit.Lookup.Entry.Word}"
                    : "";
                var own = unit.Lookup is { OwnSenses.Count: > 0 } ? "+own" : "";
                var tags = unit.Lookup is not null
                    ? string.Join(",", ExamRules.LabelsOf(unit.Lookup.Entry))
                    : "";
                var mark = ExamRules.MarkOf(unit.Lookup, true, true).ToString();
                var phrase = analysis.PhraseOf(u)?.Phrase.Phrase ?? "";
                writer.WriteLine($"{cue}\t{unit.Text}\t{headword}\t{hint}{own}\t{tags}\t{mark}\t{phrase}");
            }
        }
    }

    [Fact(Explicit = true)]
    public async Task Real_subtitle_stats()
    {
        var mkvPath = Environment.GetEnvironmentVariable("CINEGLOSS_REAL_MKV");
        if (string.IsNullOrWhiteSpace(mkvPath))
            Assert.Skip("CINEGLOSS_REAL_MKV is not set.");

        using var store = OpenFullDict();
        var lexicon = new StoreLexicon(store);

        var video = new LocalFileVideoSourceFactory().TryCreate(mkvPath);
        Assert.NotNull(video);
        var source = new LocalSubtitleSource(video);
        var tracks = await source.ListTracksAsync(TestToken);
        var englishTracks = tracks
            .Where(static t => t.Format != SubtitleFormat.Graphic && SubtitleLanguage.IsEnglishOrUnknown(t.Language) && !SubtitleTrackScorer.LooksForced(t))
            .Select(static t => t.Id)
            .ToArray();
        Assert.NotEmpty(englishTracks);

        var read = await source.ReadCuesAsync(englishTracks, null, TestToken);
        var counts = read.Cues.ToDictionary(static kv => kv.Key, static kv => kv.Value.Count);
        var chosenId = SubtitleTrackScorer.Choose(tracks, counts);
        Assert.NotNull(chosenId);

        var cues = read.Cues[chosenId];
        var totalUnits = 0;
        var foundUnits = 0;
        var unrecordedUnits = 0;
        var phraseMatches = 0;
        var phraseCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var cue in cues)
        {
            var display = CueText.ForDisplay(cue.Text);
            var analysis = lexicon.Analyze(CueText.Segment(display));
            totalUnits += analysis.Units.Count;
            foreach (var u in analysis.Units)
            {
                if (u.Lookup is not null) foundUnits++;
                else unrecordedUnits++;
            }
            phraseMatches += analysis.Phrases.Count;
            foreach (var pm in analysis.Phrases)
            {
                phraseCounts[pm.Phrase.Phrase] = phraseCounts.GetValueOrDefault(pm.Phrase.Phrase) + 1;
            }
        }

        var top30 = phraseCounts
            .OrderByDescending(static kv => kv.Value)
            .ThenBy(static kv => kv.Key, StringComparer.Ordinal)
            .Take(30)
            .ToArray();

        var outDir = Path.Combine(TestPaths.RepoRoot, "tmp", "m3-t02");
        Directory.CreateDirectory(outDir);
        var sb = new StringBuilder();
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "cues={0}", cues.Count));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "units={0}", totalUnits));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "found={0} ({1:F2}%)", foundUnits, totalUnits == 0 ? 0 : foundUnits * 100.0 / totalUnits));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "unrecorded={0}", unrecordedUnits));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "phrase_matches={0}", phraseMatches));
        sb.AppendLine("top_30_phrases:");
        foreach (var (phrase, count) in top30)
            sb.AppendLine($"  {count}\t{phrase}");

        File.WriteAllText(Path.Combine(outDir, "real-stats.txt"), sb.ToString(), new UTF8Encoding(false));
    }

    private static List<string> ReadSampleDialogue()
    {
        var path = Path.Combine(TestPaths.RepoRoot, "scripts", "samples", "dialogue.txt");
        var lines = new List<string>();
        foreach (var raw in File.ReadLines(path, Encoding.UTF8))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith('!'))
                line = line[1..];
            lines.Add(line.Replace('|', '\n'));
        }
        return lines;
    }

    private sealed class NullLog : IAppLog
    {
        public void Write(string eventName, string fields) { }
    }
}
