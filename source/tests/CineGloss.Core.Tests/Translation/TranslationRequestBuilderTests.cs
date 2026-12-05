using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Reference;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Tracing;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class TranslationRequestBuilderTests
{
    private const string LegacyUserJson =
        """{"series_background":"bg","glossary":[{"source":"Hale","target":"黑尔"}],"context_before":[{"id":0,"text":"Hi."}],"items":[{"id":1,"text":"Go now.","unlisted":["go"]}],"context_after":[{"id":2,"text":"Bye."}]}""";
    private static readonly SeriesGlossary Glossary = new("bg", [new("Hale", "黑尔", null)]);

    private static Cue MakeCue(int id, string text) => new(id, TimeSpan.FromSeconds(id), TimeSpan.FromSeconds(id + 1), text, null);

    [Fact]
    public void System_prompt_matches_fixture()
    {
        Assert.Equal(2523, TranslationPrompt.System.Length);
        Assert.Equal("f706e72ae45ff53e0641f9df0b455730c3c9cbeebbe6fee75a09a014f5322d03",
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(TranslationPrompt.System))));
        Assert.Same(TranslationPrompt.System, TranslationPrompt.SystemFor(false));
        Assert.Equal(TranslationPrompt.System + TranslationPrompt.ReferenceRules, TranslationPrompt.SystemFor(true));
        Assert.StartsWith("\nReference subtitles:\n12. ", TranslationPrompt.ReferenceRules);
        Assert.Contains("""{"id":120,"source":"official","translation":"……","glosses":[]}""", TranslationPrompt.ReferenceRules);
    }

    [Fact]
    public void Without_reference_output_is_unchanged()
    {
        var message = TranslationRequestBuilder.BuildUserWithParts(Glossary, [MakeCue(0, "Hi.")],
            [new(1, "Go now.", ["go"])], [MakeCue(2, "Bye.")]);

        Assert.Equal(LegacyUserJson, message.Json);
        Assert.Equal(5, message.Parts.Count);
        var empty = TranslationRequestBuilder.BuildUserWithParts(Glossary, [MakeCue(0, "Hi.")],
            [new(1, "Go now.", ["go"])], [MakeCue(2, "Bye.")], ReferenceWindow.Empty);
        Assert.Equal(LegacyUserJson, empty.Json);
        Assert.Equal(message.Parts, empty.Parts);
    }

    [Fact]
    public void With_reference_writes_reference_and_ref()
    {
        var message = BuildWithReference();
        Assert.Contains("""
            "glossary":[{"source":"Hale","target":"黑尔"}],"reference":[{"rid":31,"text":"走吧。"},{"rid":32,"text":"等等。"}],"context_before":
            """, message.Json);
        Assert.Contains("""
            "items":[{"id":1,"text":"Go now.","ref":[31],"unlisted":["go"]},{"id":4,"text":"Hurry."}]
            """, message.Json);
        Assert.Equal(6, message.Parts.Count);
        Assert.Equal(2, Assert.Single(message.Parts, part => part.Name == TracePartName.Reference).Count);
    }

    [Fact]
    public void Reference_parts_cover_field_values()
    {
        var message = BuildWithReference();
        foreach (var part in message.Parts)
        {
            using var value = JsonDocument.Parse(message.Json.Substring(part.Start, part.Length));
            if (part.Name == TracePartName.SeriesBackground)
                Assert.Equal("bg", value.RootElement.GetString());
            else
                Assert.Equal(part.Count, value.RootElement.GetArrayLength());
        }
    }

    private static UserMessage BuildWithReference()
    {
        Cue[] cues = [MakeCue(1, "Go now."), MakeCue(4, "Hurry.")];
        var reference = new PreparedReference("zh", "简体中文",
        [
            new(31, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), "走吧。"),
            new(32, TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(7), "等等。"),
        ], TimeSpan.Zero, "fp");
        return TranslationRequestBuilder.BuildUserWithParts(Glossary, [MakeCue(0, "Hi.")],
            [new(1, "Go now.", ["go"]), new(4, "Hurry.", [])], [MakeCue(5, "Bye.")], ReferenceWindow.Select(reference, cues));
    }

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
