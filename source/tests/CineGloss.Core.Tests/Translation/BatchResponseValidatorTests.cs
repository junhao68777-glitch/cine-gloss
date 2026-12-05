using CineGloss.Core.Lexicon;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Core.Translation.Validation;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class BatchResponseValidatorTests
{
    private readonly BatchResponseValidator validator = new(new GlossFilter(new StoreLexicon(LexiconFixture.Create())));

    [Fact]
    public void Source_is_optional_and_any_order()
    {
        TranslationItem[] items = [new(0, "A", []), new(1, "B", []), new(2, "C", []), new(3, "D", [])];
        var result = validator.Validate("""
            {"items":[
                {"id":0,"source":"official","translation":"一","glosses":[]},
                {"id":1,"translation":"二","glosses":[],"source":"own"},
                {"id":2,"translation":"三","glosses":[]},
                {"id":3,"translation":"四","glosses":[],"source":"maybe"}
            ]}
            """, items);

        CueSource[] expected = [CueSource.Official, CueSource.Own, CueSource.Unmarked, CueSource.Unmarked];
        Assert.Empty(result.Failed);
        Assert.Equal(expected, result.Accepted.Select(item => item.Source));
        Assert.Equal(expected, result.Reports.Select(item => item.Source));
    }

    [Fact]
    public void Missing_id_is_reported()
    {
        var items = new TranslationItem[] { new(0, "Hello", []), new(1, "World", []) };
        var result = validator.Validate("""{"items":[{"id":0,"translation":"你好","glosses":[]}]}""", items);
        Assert.True(result.Parsed);
        Assert.Equal([0], result.Accepted.Select(a => a.CueIndex));
        Assert.Equal([new CueFailure(1, CueFailureReason.Missing)], result.Failed);
    }

    [Fact]
    public void Duplicate_id_fails()
    {
        var items = new TranslationItem[] { new(0, "Hello", []) };
        var result = validator.Validate("""{"items":[{"id":0,"translation":"你好","glosses":[]},{"id":0,"translation":"您好","glosses":[]}]}""", items);
        Assert.True(result.Parsed);
        Assert.Empty(result.Accepted);
        Assert.Equal([new CueFailure(0, CueFailureReason.Duplicate)], result.Failed);
    }

    [Fact]
    public void Extra_context_id_is_ignored_and_counted()
    {
        var items = new TranslationItem[] { new(1, "Hello", []) };
        var result = validator.Validate("""{"items":[{"id":0,"translation":"上下文","glosses":[]},{"id":1,"translation":"你好","glosses":[]}]}""", items);
        Assert.True(result.Parsed);
        Assert.Equal(1, result.ExtraIds);
        Assert.Equal([1], result.Accepted.Select(a => a.CueIndex));
        Assert.Empty(result.Failed);
    }

    [Fact]
    public void Out_of_order_items_are_accepted()
    {
        var items = new TranslationItem[] { new(0, "First", []), new(1, "Second", []) };
        var result = validator.Validate("""{"items":[{"id":1,"translation":"第二","glosses":[]},{"id":0,"translation":"第一","glosses":[]}]}""", items);
        Assert.True(result.Parsed);
        Assert.Equal([0, 1], result.Accepted.Select(a => a.CueIndex));
        Assert.Empty(result.Failed);
    }

    [Fact]
    public void Empty_translation_of_nonblank_is_failure()
    {
        var items = new TranslationItem[] { new(0, "Hello", []) };
        var result = validator.Validate("""{"items":[{"id":0,"translation":"  ","glosses":[]}]}""", items);
        Assert.True(result.Parsed);
        Assert.Empty(result.Accepted);
        Assert.Equal([new CueFailure(0, CueFailureReason.EmptyTranslation)], result.Failed);
    }

    [Theory]
    [InlineData("<i>Hello</i>", "<b>你好</b>")]
    [InlineData("<i>Hello</i>", "<i>你好</i><i>世界</i>")]
    [InlineData("<i><b>Hi</b></i>", "<b><i>嗨</i></b>")]
    public void Markup_mismatch_fails(string source, string translation)
    {
        var items = new TranslationItem[] { new(0, source, []) };
        var result = validator.Validate($$"""{"items":[{"id":0,"translation":"{{translation}}","glosses":[]}]}""", items);
        Assert.True(result.Parsed);
        Assert.Empty(result.Accepted);
        Assert.Equal([new CueFailure(0, CueFailureReason.MarkupMismatch)], result.Failed);
    }

    [Fact]
    public void Two_line_source_with_one_line_translation_is_repaired()
    {
        var items = new TranslationItem[] { new(0, "I know.\nBut not now.", []) };
        var result = validator.Validate("""{"items":[{"id":0,"translation":"我知道。但不是现在。","glosses":[]}]}""", items);
        Assert.True(result.Parsed);
        Assert.Equal("我知道。\n但不是现在。", Assert.Single(result.Accepted).Translation);
        Assert.Empty(result.Failed);
    }

    [Fact]
    public void One_line_source_with_two_line_translation_is_repaired()
    {
        var items = new TranslationItem[] { new(0, "Shot on iPhone", []) };
        var result = validator.Validate("""{"items":[{"id":0,"translation":"用 iPhone\n拍的","glosses":[]}]}""", items);
        Assert.True(result.Parsed);
        Assert.Equal("用 iPhone 拍的", Assert.Single(result.Accepted).Translation);
        Assert.Empty(result.Failed);
    }

    [Fact]
    public void Dash_two_line_mismatch_is_not_repaired_and_fails()
    {
        var items = new TranslationItem[] { new(0, "- Hello\n- Goodbye", []) };
        var result = validator.Validate("""{"items":[{"id":0,"translation":"- 你好 - 再见","glosses":[]}]}""", items);
        Assert.True(result.Parsed);
        Assert.Empty(result.Accepted);
        Assert.Equal([new CueFailure(0, CueFailureReason.LineBreakMismatch)], result.Failed);
    }

    [Fact]
    public void Wrapped_speaker_turn_translated_as_single_line_per_speaker_is_accepted()
    {
        var items = new TranslationItem[]
        {
            new(375, "- And no one listened\nto my advice.\n- ( door opens )", []),
            new(289, "- Some things\nyou can't rush.\n- You found out?", []),
            new(151, "- I want to see\nwhere he's going.\n- Time to go.", [])
        };
        var json = """
            {"items":[
                {"id":375,"translation":"- 可没人听我的劝告。\n- （门开了）","glosses":[]},
                {"id":289,"translation":"- 有些事急不得。\n- 你查到了？","glosses":[]},
                {"id":151,"translation":"——我想看他去哪。\n——该走了。","glosses":[]}
            ]}
            """;

        var result = validator.Validate(json, items);

        Assert.True(result.Parsed);
        Assert.Empty(result.Failed);
        Assert.Equal([375, 289, 151], result.Accepted.Select(a => a.CueIndex));
        Assert.Equal("- 可没人听我的劝告。\n- （门开了）", result.Accepted[0].Translation);
        Assert.All(result.Reports, r => Assert.Equal(CueOutcome.Accepted, r.Outcome));
    }

    [Fact]
    public void Speaker_turn_missing_dash_in_translation_fails()
    {
        var items = new TranslationItem[] { new(0, "- And no one listened\nto my advice.\n- ( door opens )", []) };
        var result = validator.Validate("""{"items":[{"id":0,"translation":"可没人听我的劝告。\n（门开了）","glosses":[]}]}""", items);
        Assert.True(result.Parsed);
        Assert.Empty(result.Accepted);
        Assert.Equal([new CueFailure(0, CueFailureReason.LineBreakMismatch)], result.Failed);
    }

    [Fact]
    public void Glosses_not_array_fails()
    {
        var items = new TranslationItem[] { new(0, "Hello", []) };
        var result = validator.Validate("""{"items":[{"id":0,"translation":"你好","glosses":"bad"}]}""", items);
        Assert.True(result.Parsed);
        Assert.Equal([new CueFailure(0, CueFailureReason.InvalidGlosses)], result.Failed);
    }

    [Fact]
    public void Gloss_missing_meaning_fails()
    {
        var items = new TranslationItem[] { new(0, "Hello dragon", []) };
        var result = validator.Validate("""{"items":[{"id":0,"translation":"你好龙","glosses":[{"term":"dragon"}]}]}""", items);
        Assert.True(result.Parsed);
        Assert.Equal([new CueFailure(0, CueFailureReason.InvalidGlosses)], result.Failed);
    }

    [Fact]
    public void Markdown_wrapper_is_unparsable()
    {
        var items = new TranslationItem[] { new(0, "Hello", []) };
        var result = validator.Validate("```json\n{\"items\":[{\"id\":0,\"translation\":\"你好\",\"glosses\":[]}]}\n```", items);
        Assert.False(result.Parsed);
    }

    [Fact]
    public void Reports_each_cue()
    {
        var items = new TranslationItem[]
        {
            new(1, "Hello", []),
            new(2, "Old Pell says.\nNo one believed him.", []),
            new(3, "Missing line", []),
            new(4, "<i>Hi</i>", [])
        };
        var json = """
            {"items":[
                {"id":1,"translation":"你好","glosses":[]},
                {"id":2,"translation":"老佩尔说了。没人信他。","glosses":[]},
                {"id":4,"translation":"嗨","glosses":[]}
            ]}
            """;

        var result = validator.Validate(json, items);

        Assert.True(result.Parsed);
        Assert.Equal(3, result.ItemCount);
        Assert.Equal([1, 2], result.Accepted.Select(a => a.CueIndex));
        Assert.Equal([3, 4], result.Failed.Select(f => f.CueIndex));
        Assert.Equal(
            [CueOutcome.Accepted, CueOutcome.Repaired, CueOutcome.Missing, CueOutcome.Invalid],
            result.Reports.Select(r => r.Outcome));

        var repaired = result.Reports[1];
        Assert.Equal("老佩尔说了。没人信他。", repaired.Translation);
        Assert.NotNull(repaired.RepairedTranslation);
        Assert.Contains('\n', repaired.RepairedTranslation);
        Assert.Equal(2, repaired.SourceLines);
        Assert.Equal(1, repaired.TranslationLines);

        var invalid = result.Reports[3];
        Assert.Equal(CueFailureReason.MarkupMismatch, invalid.FailureReason);
    }
}
