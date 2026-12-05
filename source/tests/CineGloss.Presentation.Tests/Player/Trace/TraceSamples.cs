using System.Text.Json;
using CineGloss.Core.Subtitles;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Reference;
using CineGloss.Core.Translation.Requests;
using CineGloss.Core.Translation.Running;
using CineGloss.Core.Translation.Tracing;
using CineGloss.Core.Translation.Validation;

namespace CineGloss.Presentation.Tests.Player.Trace;

internal static class TraceSamples
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 1, 13, 0, 0, TimeSpan.FromHours(8));

    private static string BuildBody(string systemPrompt, string userContent, string model = "deepseek-chat", int maxTokens = 2688, string? effort = "none")
    {
        var dict = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["messages"] = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userContent }
            },
            ["stream"] = true,
            ["stream_options"] = new { include_usage = true },
            ["max_tokens"] = maxTokens
        };
        if (effort is not null)
            dict["reasoning_effort"] = effort;
        dict["response_format"] = new { type = "json_object" };
        return JsonSerializer.Serialize(dict);
    }

    public static string SseChunk(string content) =>
        JsonSerializer.Serialize(new { choices = new[] { new { index = 0, delta = new { content } } } });

    public static TraceRecord Success()
    {
        var before = new Cue[]
        {
            new(0, TimeSpan.Zero, TimeSpan.FromSeconds(1), "Before 1", null),
            new(1, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), "Before 2", null)
        };
        var items = new TranslationItem[]
        {
            new(2, "Hello", []),
            new(3, "World", []),
            new(5, "Done", [])
        };
        var after = new Cue[]
        {
            new(6, TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(7), "After 1", null)
        };
        var msg = TranslationRequestBuilder.BuildUserWithParts(
            new SeriesGlossary("A town.", [new("Winterfell", "临冬城", null)]),
            before, items, after);
        var sys = new string('S', 500);
        var body = BuildBody(sys, msg.Json, maxTokens: 2688, effort: "none");
        var respJson = """{"items":[{"id":2,"translation":"你好","glosses":[]},{"id":3,"translation":"世界","glosses":[]},{"id":5,"translation":"好了","glosses":[]}]}""";

        return new TraceRecord
        {
            FormatVersion = 1,
            Kind = TraceKind.Batch,
            Video = new TraceVideo("m1", "权力的游戏", 5, 4),
            RevisionId = 1,
            BatchKey = "bk1",
            BatchLabel = "1",
            FirstCue = 2,
            LastCue = 5,
            Origin = BatchOrigin.FirstFromPosition,
            SplitFrom = null,
            Attempt = 1,
            IsRepair = false,
            SentUtc = T0,
            Config = new TraceConfig(ChatProvider.DeepSeek, "api.deepseek.com", "deepseek-chat", "none", 1, 1, 1),
            Estimate = new TraceEstimate(3840, 1800, 2688, 3, 40, true, 0, 8192, false),
            Composition = new TraceComposition(
                sys.Length,
                msg.Json.Length,
                msg.Parts,
                [new TraceNotSent(4, "♪ ♪", NotSentReason.NoLetters)]),
            Request = new TraceHttpRequest(
                "POST",
                "https://api.deepseek.com/chat/completions",
                [new("Content-Type", "application/json"), new("Accept", "text/event-stream"), new("User-Agent", "CineGloss/1.2.0")],
                body),
            Response = new TraceHttpResponse(
                200,
                [],
                null,
                [
                    new TraceEvent(1210, SseChunk("""{"items":[{"id":2,"translation":"你好","glosses":[]},""")),
                    new TraceEvent(1500, SseChunk("""{"id":3,"translation":"世界","glosses":[]},""")),
                    new TraceEvent(1800, SseChunk("""{"id":5,"translation":"好了","glosses":[]}]}""")),
                    new TraceEvent(2000, """{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}""")
                ],
                1210,
                respJson,
                "stop",
                new ChatUsage(3912, 1640, null, 2880, 1032),
                8400),
            Result = new TraceResult(
                TraceOutcome.Succeeded,
                null,
                null,
                true,
                3,
                0,
                [
                    new TraceCue(2, CueOutcome.Accepted, null, "你好", null, 1, 1, [], []),
                    new TraceCue(3, CueOutcome.Accepted, null, "世界", null, 1, 1, [], []),
                    new TraceCue(5, CueOutcome.Accepted, null, "好了", null, 1, 1, [], [])
                ]),
            Series = null
        };
    }

    public static TraceRecord WithReference()
    {
        var record = Success();
        Cue[] cues =
        [
            new(2, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3), "Hello", null),
            new(3, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(4), "World", null),
            new(5, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(6), "Done", null),
        ];
        ReferenceCue[] reference =
        [
            new(31, cues[0].Start, cues[0].End, "你好"),
            new(32, TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(8), "等我"),
        ];
        var prepared = new PreparedReference("zh", "简体中文 · 内封", reference, TimeSpan.Zero, "ref");
        var message = TranslationRequestBuilder.BuildUserWithParts(
            new SeriesGlossary("A town.", [new("Winterfell", "临冬城", null)]),
            [], cues.Select(cue => TranslationItems.Create(cue, null)).ToArray(), [], ReferenceWindow.Select(prepared, cues));
        var system = TranslationPrompt.SystemFor(true);
        return record with
        {
            Reference = new TraceReference(prepared.TrackLabel, 0, prepared.Fingerprint,
                reference.Select(cue => new TraceReferenceLine(cue.Rid, cue.Text)).ToArray()),
            Config = record.Config with { ReferencePromptVersion = 1 },
            Composition = new TraceComposition(system.Length, message.Json.Length, message.Parts, []),
            Request = record.Request! with { Body = BuildBody(system, message.Json) },
            Result = record.Result with
            {
                Cues = [
                    record.Result.Cues[0] with { Refs = [31], Source = CueSource.Official },
                    record.Result.Cues[1] with { Source = CueSource.Own },
                    record.Result.Cues[2],
                ],
            },
        };
    }

    public static (TraceRecord First, TraceRecord Second) RepairFirst()
    {
        var before = new Cue[]
        {
            new(8, TimeSpan.Zero, TimeSpan.FromSeconds(1), "Before 9", null),
            new(9, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), "Before 10", null)
        };
        var items = new TranslationItem[]
        {
            new(10, "Alpha a b", ["a"]),
            new(11, "Line 1\nLine 2", []),
            new(13, "Missing line", [])
        };
        var after = new Cue[]
        {
            new(14, TimeSpan.FromSeconds(14), TimeSpan.FromSeconds(15), "After 15", null)
        };
        var msg1 = TranslationRequestBuilder.BuildUserWithParts(null, before, items, after);
        var sys = "System prompt";
        var body1 = BuildBody(sys, msg1.Json);

        var first = new TraceRecord
        {
            FormatVersion = 1,
            Kind = TraceKind.Batch,
            Video = new TraceVideo("m1", "权力的游戏", 5, 4),
            RevisionId = 1,
            BatchKey = "bk-rep",
            BatchLabel = "1",
            FirstCue = 10,
            LastCue = 13,
            Origin = BatchOrigin.Forward,
            SplitFrom = null,
            Attempt = 1,
            IsRepair = false,
            SentUtc = T0,
            Config = new TraceConfig(ChatProvider.DeepSeek, "api.deepseek.com", "deepseek-chat", "none", 1, 1, 1),
            Estimate = new TraceEstimate(1000, 300, 1024, 3, 40, true, 0, 8192, false),
            Composition = new TraceComposition(
                sys.Length,
                msg1.Json.Length,
                msg1.Parts,
                [new TraceNotSent(12, "♪", NotSentReason.NoLetters)]),
            Request = new TraceHttpRequest("POST", "https://api.deepseek.com/chat/completions", [], body1),
            Response = new TraceHttpResponse(200, [], null, [new TraceEvent(500, SseChunk("{}"))], 500, "{}", "stop", new ChatUsage(1000, 200, null, 800, 200), 2000),
            Result = new TraceResult(
                TraceOutcome.RepairNext,
                BatchFailureKind.Validation,
                null,
                true,
                2,
                0,
                [
                    new TraceCue(10, CueOutcome.Accepted, null, "译11", null, 1, 1,
                        [new TraceGloss("a", "甲")],
                        [new TraceDroppedGloss("b", "乙", GlossDropReason.BasicWord)]),
                    new TraceCue(11, CueOutcome.Repaired, null, "一行", "一\n行", 2, 1, [], []),
                    new TraceCue(13, CueOutcome.Missing, CueFailureReason.Missing, null, null, 1, null, [], [])
                ]),
            Series = null
        };

        var msg2 = TranslationRequestBuilder.BuildUserWithParts(null, before, [new(13, "Missing line", [])], after);
        var body2 = BuildBody(sys, msg2.Json, maxTokens: 512);
        var second = first with
        {
            Attempt = 2,
            IsRepair = true,
            Estimate = new TraceEstimate(600, 100, 512, 1, 40, true, 0, 8192, false),
            Composition = new TraceComposition(
                sys.Length,
                msg2.Json.Length,
                msg2.Parts,
                [
                    new TraceNotSent(10, "Alpha a b", NotSentReason.AlreadyAccepted),
                    new TraceNotSent(11, "Line 1\nLine 2", NotSentReason.AlreadyAccepted),
                    new TraceNotSent(12, "♪", NotSentReason.NoLetters)
                ]),
            Request = new TraceHttpRequest("POST", "https://api.deepseek.com/chat/completions", [], body2),
            Response = new TraceHttpResponse(200, [], null, [new TraceEvent(300, SseChunk("{}"))], 300, "{}", "stop", new ChatUsage(600, 50, null, 500, 100), 1000),
            Result = new TraceResult(
                TraceOutcome.Succeeded,
                null,
                null,
                true,
                1,
                0,
                [new TraceCue(13, CueOutcome.Accepted, null, "补译14", null, 1, 1, [], [])])
        };

        return (first, second);
    }

    public static TraceRecord Http429() => Success() with
    {
        Response = new TraceHttpResponse(429, [new("Retry-After", "3")], """{"error":{"message":"rate limit"}}""", [], null, "", null, null, 450),
        Result = new TraceResult(TraceOutcome.Failed, BatchFailureKind.Transport, ChatErrorKind.RateLimited, null, null, 0, [])
    };

    public static TraceRecord Cancelled() => Success() with
    {
        Response = new TraceHttpResponse(200, [], null, [new TraceEvent(300, SseChunk("""{"items":[{"id":2"""))], 300, """{"items":[{"id":2""", null, null, 1200),
        Result = new TraceResult(TraceOutcome.Cancelled, null, null, null, null, 0, [])
    };

    public static TraceRecord Truncated() => Success() with
    {
        Response = new TraceHttpResponse(200, [], null, [new TraceEvent(300, SseChunk("""{"items":["""))], 300, """{"items":[""", "length", new ChatUsage(3912, 2688, null, 2880, 1032), 5000),
        Result = new TraceResult(TraceOutcome.Split, BatchFailureKind.Truncated, null, null, null, 0, [])
    };

    public static TraceRecord Series()
    {
        var body = BuildBody("Series system", """{"title":"权力的游戏"}""");
        return new TraceRecord
        {
            FormatVersion = 1,
            Kind = TraceKind.Series,
            Video = null,
            RevisionId = null,
            BatchKey = null,
            BatchLabel = null,
            FirstCue = null,
            LastCue = null,
            Origin = null,
            SplitFrom = null,
            Attempt = 1,
            IsRepair = false,
            SentUtc = T0,
            Config = new TraceConfig(ChatProvider.DeepSeek, "api.deepseek.com", "deepseek-chat", "none", 1, 1, 1),
            Estimate = null,
            Composition = null,
            Request = new TraceHttpRequest("POST", "https://api.deepseek.com/chat/completions", [], body),
            Response = new TraceHttpResponse(200, [], null, [new TraceEvent(800, SseChunk("{}"))], 800, """{"background":"中世纪奇幻","glossary":[]}""", "stop", new ChatUsage(800, 200, null, 0, 800), 2100),
            Result = new TraceResult(TraceOutcome.Succeeded, null, null, true, null, 0, []),
            Series = new TraceSeries(
                "tmdb:tv:1399",
                "权力的游戏",
                1,
                UsedTmdb: true,
                [
                    new TraceSearch("权力的游戏 中文译名", 5, 1200, false),
                    new TraceSearch("权力的游戏 角色 中文名", 3, 900, false)
                ],
                "中世纪奇幻剧集背景。",
                [new GlossaryEntry("Winterfell", "临冬城", "地名")],
                null)
        };
    }
}
