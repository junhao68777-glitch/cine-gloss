using CineGloss.Core.Lexicon;
using CineGloss.DictBuilder.Build;
using CineGloss.DictBuilder.Sources;

namespace CineGloss.DictBuilder.Tests.Build;

public sealed class DictBuildTests
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> EmptyPron =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    [Fact]
    public void Senses_skip_network_lines_and_keep_three()
    {
        var rows = new[]
        {
            new EcdictRow("test", "", @"n. 甲\n[网络] 乙\nv. 丙\na. 丁\nad. 戊", "", "", 10),
        };
        var data = DictBuild.Build(rows, EmptyPron, EmptyPron);
        var entry = Assert.Single(data.Words);
        Assert.Equal(["n. 甲", "v. 丙", "a. 丁"], entry.Senses);
    }

    [Fact]
    public void Entries_without_chinese_are_dropped()
    {
        var rows = new[]
        {
            new EcdictRow("alpha", "", "first Greek letter", "", "", 10),
            new EcdictRow("beta", "", "n. 贝塔", "", "", 20),
        };
        var data = DictBuild.Build(rows, EmptyPron, EmptyPron);
        var entry = Assert.Single(data.Words);
        Assert.Equal("beta", entry.Word);
    }

    [Fact]
    public void Lowercase_entry_wins_case_duplicates()
    {
        var rows = new[]
        {
            new EcdictRow("May", "", "n. 五月", "", "", 100),
            new EcdictRow("may", "", "v. 可能", "", "", 50),
            new EcdictRow("London", "", "n. 伦敦", "", "", 200),
        };
        var data = DictBuild.Build(rows, EmptyPron, EmptyPron);
        var may = Assert.Single(data.Words, static w => w.Word == "may");
        Assert.Equal("may", may.Headword);
        var london = Assert.Single(data.Words, static w => w.Word == "london");
        Assert.Equal("London", london.Headword);
    }

    [Fact]
    public void Tags_and_lemma_are_parsed()
    {
        var rows = new[]
        {
            new EcdictRow("go", "", "v. 去", "zk gk cet4 cet6 ky toefl", "0:go", 10),
            new EcdictRow("went", "", "go的过去式", "", "0:go/1:p", 20),
        };
        var data = DictBuild.Build(rows, EmptyPron, EmptyPron);
        var go = Assert.Single(data.Words, static w => w.Word == "go");
        Assert.Equal(ExamTags.Zk | ExamTags.Gk | ExamTags.Cet4 | ExamTags.Cet6 | ExamTags.Ky, go.Tags);
        Assert.Null(go.Lemma);
        var went = Assert.Single(data.Words, static w => w.Word == "went");
        Assert.Equal("go", went.Lemma);
    }

    [Fact]
    public void Reverse_lemmas_only_for_forms_without_entry()
    {
        var rows = new[]
        {
            new EcdictRow("run", "", "v. 跑", "", "p:ran/i:running", 10),
            new EcdictRow("running", "", "n. 赛跑", "", "0:run/1:i", 20),
        };
        var data = DictBuild.Build(rows, EmptyPron, EmptyPron);
        Assert.True(data.Lemmas.TryGetValue("ran", out var lemma));
        Assert.Equal("run", lemma);
        Assert.False(data.Lemmas.ContainsKey("running"));
    }

    [Fact]
    public void Reverse_lemma_conflict_prefers_frequent_lemma()
    {
        var rows = new[]
        {
            new EcdictRow("rare", "", "v. 罕见", "", "p:sharedform", 0),
            new EcdictRow("common", "", "v. 常见", "", "p:sharedform", 50),
            new EcdictRow("medium", "", "v. 中等", "", "p:sharedform", 120),
        };
        var data = DictBuild.Build(rows, EmptyPron, EmptyPron);
        Assert.Equal("common", data.Lemmas["sharedform"]);
    }

    [Fact]
    public void Phrases_need_two_to_five_plain_words()
    {
        var rows = new[]
        {
            new EcdictRow("look up", "", "查阅", "", "", 0),
            new EcdictRow("come up with", "", "想出", "", "", 0),
            new EcdictRow("a b c d e f", "", "六个词", "", "", 0),
            new EcdictRow("A.D. 2000", "", "公元两千年", "", "", 0),
            new EcdictRow("no chinese", "", "english only", "", "", 0),
        };
        var data = DictBuild.Build(rows, EmptyPron, EmptyPron);
        Assert.Equal(["come up with", "look up"], data.Phrases.Select(static p => p.Phrase.Phrase).ToArray());
    }

    [Fact]
    public void Phrase_keys_use_runtime_rules()
    {
        var rows = new[]
        {
            new EcdictRow("leave", "", "v. 离开", "", "", 10),
            new EcdictRow("left", "", "a. 左边", "", "0:leave/1:p", 20),
            new EcdictRow("left behind", "", "落后的", "", "", 0),
        };
        var data = DictBuild.Build(rows, EmptyPron, EmptyPron);
        var phrase = Assert.Single(data.Phrases);
        Assert.Equal("leave behind", phrase.Key);

        var store = new MemoryLexiconStore();
        foreach (var w in data.Words)
            store.AddWord(w);
        var runtimeKey = new StoreLexicon(store).PhraseKeyOf("left behind");
        Assert.Equal(runtimeKey, phrase.Key);
    }

    [Fact]
    public void Uk_prefers_britfone_then_ecdict()
    {
        var rows = new[]
        {
            new EcdictRow("water", "'wɔ:tə", "n. 水", "", "", 10),
            new EcdictRow("vitamin", "'vaitәmin", "n. 维生素", "", "", 20),
        };
        var britfone = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["water"] = ["ˈwɔːtə"],
        };
        var data = DictBuild.Build(rows, britfone, EmptyPron);
        Assert.Equal(["ˈwɔːtə"], data.Words.Single(static w => w.Word == "water").PhoneticsUk);
        Assert.Equal(["ˈvaɪtəmɪn"], data.Words.Single(static w => w.Word == "vitamin").PhoneticsUk);
    }

    [Fact]
    public void Us_falls_back_to_us_spelling()
    {
        var rows = new[]
        {
            new EcdictRow("flavour", "", "n. 味道", "", "", 10),
        };
        var cmudict = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["flavor"] = ["ˈfleɪvər"],
        };
        var data = DictBuild.Build(rows, EmptyPron, cmudict);
        Assert.Equal(["ˈfleɪvər"], Assert.Single(data.Words).PhoneticsUs);
    }

    [Fact]
    public void Us_readings_sorted_and_capped()
    {
        var rows = new[]
        {
            new EcdictRow("read", "", "v. 读", "", "", 10),
        };
        var britfone = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["read"] = ["riːd", "red"],
        };
        var cmudict = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["read"] = ["red", "riːd", "rɪd"],
        };
        var data = DictBuild.Build(rows, britfone, cmudict);
        var entry = Assert.Single(data.Words);
        Assert.Equal(2, entry.PhoneticsUs.Count);
        Assert.Equal("riːd", entry.PhoneticsUs[0]);
    }
}
