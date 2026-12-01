using CineGloss.Core.Lexicon;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Core.Translation.Validation;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class GlossFilterTests
{
    private static StoreLexicon CreateLexicon()
    {
        var store = LexiconFixture.Create();
        store.AddWord(new("forges", "forges", [], [], ["forge的第三人称单数"], ExamTags.None, "forge"));
        store.AddWord(new("forged", "forged", [], [], ["forge的过去式"], ExamTags.None, "forge"));
        store.AddWord(new("forge", "forge", [], [], ["v. 锻造"], ExamTags.Cet6, null));
        return new StoreLexicon(store);
    }

    [Fact]
    public void Drops_terms_not_in_sentence()
    {
        var filter = new GlossFilter(CreateLexicon());
        var (kept, capHit) = filter.Filter(
            "The dragon left the throne.",
            [new("dragon", "龙"), new("unrelated", "无关词")],
            []);
        Assert.False(capHit);
        Assert.Equal([new Gloss("dragon", "龙")], kept);
    }

    [Fact]
    public void Drops_basic_words()
    {
        var filter = new GlossFilter(CreateLexicon());
        var (kept, _) = filter.Filter(
            "They run toward the throne.",
            [new("run", "跑"), new("throne", "王座")],
            []);
        Assert.Equal([new Gloss("throne", "王座")], kept);
    }

    [Fact]
    public void Keeps_inflected_term_by_lemma()
    {
        var filter = new GlossFilter(CreateLexicon());
        var (kept, _) = filter.Filter(
            "He forged a sword.",
            [new("forges", "锻造")],
            []);
        Assert.Equal([new Gloss("forges", "锻造")], kept);
    }

    [Fact]
    public void Cap_keeps_unlisted_first()
    {
        var filter = new GlossFilter(null);
        var words = new[] { "alpha", "beta", "gamma", "delta", "epsilon", "zeta", "eta", "theta", "iota" };
        var sentence = string.Join(' ', words) + " Winterfell";
        var glosses = words
            .Select((w, i) => new Gloss(w, $"词{i + 1}"))
            .Append(new Gloss("Winterfell", "临冬城"))
            .ToArray();

        var (kept, capHit) = filter.Filter(sentence, glosses, ["Winterfell"]);

        Assert.True(capHit);
        Assert.Equal(GlossFilter.MaxPerCue, kept.Count);
        Assert.Equal("Winterfell", kept[0].Term);
        Assert.Equal("eta", kept[^1].Term);
    }

    [Fact]
    public void Without_lexicon_keeps_terms_found_in_sentence()
    {
        var filter = new GlossFilter(null);
        var (kept, capHit) = filter.Filter(
            "Run to the throne.",
            [new("run", "跑"), new("throne", "王座"), new("missing", "缺失")],
            []);
        Assert.False(capHit);
        Assert.Equal(2, kept.Count);
        Assert.Equal("run", kept[0].Term);
        Assert.Equal("throne", kept[1].Term);
    }

    [Fact]
    public void Reports_dropped_reasons()
    {
        var store = LexiconFixture.Create();
        store.AddWord(new("sign", "sign", [], [], ["n. 标志"], ExamTags.Zk | ExamTags.Gk, null));
        var filter = new GlossFilter(new StoreLexicon(store));

        var result = filter.FilterDetailed(
            "That's my father's call sign.",
            [new("call sign", "呼号"), new("sign", "标志"), new("absent", "缺席")],
            []);

        Assert.False(result.CapHit);
        Assert.Equal([new Gloss("call sign", "呼号")], result.Kept);
        Assert.Equal(
            [
                new TraceDroppedGloss("sign", "标志", GlossDropReason.BasicWord),
                new TraceDroppedGloss("absent", "缺席", GlossDropReason.NotInCue)
            ],
            result.Dropped);
    }

    [Fact]
    public void Reports_over_cap_drops()
    {
        var filter = new GlossFilter(null);
        var words = new[] { "alpha", "beta", "gamma", "delta", "epsilon", "zeta", "eta", "theta", "iota", "kappa" };
        var sentence = string.Join(' ', words);
        var glosses = words.Select((w, i) => new Gloss(w, $"词{i + 1}")).ToArray();

        var result = filter.FilterDetailed(sentence, glosses, []);

        Assert.True(result.CapHit);
        Assert.Equal(GlossFilter.MaxPerCue, result.Kept.Count);
        Assert.Equal(2, result.Dropped.Count);
        Assert.All(result.Dropped, d => Assert.Equal(GlossDropReason.OverCap, d.Reason));
    }
}
