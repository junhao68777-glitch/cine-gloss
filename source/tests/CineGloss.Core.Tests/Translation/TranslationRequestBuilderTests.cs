using System.Text.Json;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Tracing;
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

    [Fact]
    public void Parts_cover_each_section()
    {
        var glossary = new SeriesGlossary("A town.", [new("a", "甲", "n"), new("b", "乙", "n")]);
        var before = new[] { MakeCue(0, "b1"), MakeCue(1, "b2") };
        var items = new TranslationItem[]
        {
            new(2, "i1", []),
            new(3, "i2", ["foo"]),
            new(4, "i3", [])
        };
        var after = new[] { MakeCue(5, "a1") };

        var msg = TranslationRequestBuilder.BuildUserWithParts(glossary, before, items, after);
        Assert.Equal(TranslationRequestBuilder.BuildUser(glossary, before, items, after), msg.Json);
        Assert.Equal(
            [TracePartName.SeriesBackground, TracePartName.Glossary, TracePartName.ContextBefore, TracePartName.Items, TracePartName.ContextAfter],
            msg.Parts.Select(p => p.Name));
        Assert.Equal([1, 2, 2, 3, 1], msg.Parts.Select(p => p.Count));

        var prevEnd = -1;
        for (var i = 0; i < msg.Parts.Count; i++)
        {
            var p = msg.Parts[i];
            Assert.True(p.Start > prevEnd);
            prevEnd = p.Start + p.Length;
            using var doc = JsonDocument.Parse(msg.Json.Substring(p.Start, p.Length));
            Assert.Equal(i == 0 ? JsonValueKind.String : JsonValueKind.Array, doc.RootElement.ValueKind);
        }
    }

    [Fact]
    public void Parts_use_char_positions_for_non_ascii()
    {
        var msg = TranslationRequestBuilder.BuildUserWithParts(
            null,
            [MakeCue(0, "你好 “quote” café ♪")],
            [new(1, "Go.", [])],
            []);
        var itemsPart = Assert.Single(msg.Parts, p => p.Name == TracePartName.Items);
        using var doc = JsonDocument.Parse(msg.Json.Substring(itemsPart.Start, itemsPart.Length));
        Assert.Equal("Go.", doc.RootElement[0].GetProperty("text").GetString());
    }
}
