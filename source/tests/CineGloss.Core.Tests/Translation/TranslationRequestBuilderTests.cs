using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Requests;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class TranslationRequestBuilderTests
{
    private static Cue MakeCue(int id, string text) => new(id, TimeSpan.FromSeconds(id), TimeSpan.FromSeconds(id + 1), text, null);

    [Fact]
    public void User_json_has_fixed_field_order_and_no_empty_unlisted() =>
        Assert.Equal(
            """{"series_background":"","glossary":[],"context_before":[{"id":0,"text":"a"}],"items":[{"id":1,"text":"<i>b</i>"}],"context_after":[{"id":2,"text":"c"}]}""",
            TranslationRequestBuilder.BuildUser(null, [MakeCue(0, "a")], [new(1, "<i>b</i>", [])], [MakeCue(2, "c")]));

    [Fact]
    public void User_json_includes_glossary_and_unlisted()
    {
        var glossary = new SeriesGlossary("剧集背景", [new("Winterfell", "临冬城", "地名")]);
        var json = TranslationRequestBuilder.BuildUser(
            glossary,
            [],
            [new(5, "Welcome to Winterfell", ["Winterfell"])],
            []);
        Assert.Equal(
            """{"series_background":"剧集背景","glossary":[{"source":"Winterfell","target":"临冬城"}],"context_before":[],"items":[{"id":5,"text":"Welcome to Winterfell","unlisted":["Winterfell"]}],"context_after":[]}""",
            json);
    }
}
