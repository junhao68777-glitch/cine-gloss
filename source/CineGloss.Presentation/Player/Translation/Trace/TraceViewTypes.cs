using CineGloss.Core.Translation;

namespace CineGloss.Presentation.Player.Translation.Trace;

public sealed record TraceTarget(IReadOnlyList<long> AttemptIds);

public enum TraceTab { Process, Compare, Raw }

public enum TracePartKey { System, Background, Glossary, Before, Items, After, Json, SeriesInput, Reference }

public enum CueFilter { All, Attention, Glosses, Official, Own, Unmarked }

public enum CueRowTone { Normal, Flag, Missing, Context }

public enum CodeKind { Plain, Key, String, Number, Literal, Punct, Comment, Header, Time, Redacted }

public sealed record AttemptItem(string Label, string DotStyle, string Summary);

public sealed record TraceStat(string Label, string Value, string Note);

public sealed record TraceStepDetail(string Summary, IReadOnlyList<string> Items);

public sealed record TraceStep(
    string Style,
    string Title,
    string Time,
    string Text,
    bool ShowArrivals,
    IReadOnlyList<TraceStepDetail>? Details = null);

public sealed record ArrivalChart(IReadOnlyList<int> Buckets, string StartLabel, string MiddleLabel, string EndLabel);

public sealed record CompositionSlice(TracePartKey Key, string Name, string Note, int Tokens, int ColorIndex);

public sealed record UsageRow(string Label, string Estimate, string? EstimateSuffix, string Actual, double? Meter, string MeterStyle);

public sealed record RequestPart(TracePartKey Key, string Title, string Note, bool Enabled);

public sealed record ParamRow(string Name, string Value);

public sealed record GlossChip(string Term, string Meaning, bool Dropped, bool Unlisted);

public sealed record CueRow(
    string Number,
    string Source,
    IReadOnlyList<string> Unlisted,
    string? Translation,
    string? RepairedTranslation,
    IReadOnlyList<GlossChip> Glosses,
    string ResultText,
    string ResultStyle,
    string? ResultNote,
    CueRowTone Tone,
    bool NeedsAttention,
    bool HasGlosses)
{
    public IReadOnlyList<(string Rid, string Text)> ReferenceLines { get; init; } = [];
    public bool ShowNoReference { get; init; }
    public string? SourceTag { get; init; }
    public string SourceStyle { get; init; } = "";
}

public sealed record CodeSpan(string Text, CodeKind Kind);

public sealed record CodeLine(IReadOnlyList<CodeSpan> Spans);

public sealed record SeriesResultView(
    string? Background,
    IReadOnlyList<GlossaryEntry> Glossary,
    IReadOnlyList<string> SearchLines,
    string? ParseError);
