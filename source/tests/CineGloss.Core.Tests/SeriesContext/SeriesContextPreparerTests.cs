using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using CineGloss.Core.Abstractions;
using CineGloss.Core.SeriesContext;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Tracing;
using Xunit;

namespace CineGloss.Core.Tests.SeriesContext;

public sealed class SeriesContextPreparerTests
{
    private static readonly SeriesRequest Series = new("tv:sample 2005", "Sample 2005", 2005, 2);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reuses_a_ready_revision_without_network_requests()
    {
        var fixture = new Fixture();
        var first = await fixture.PrepareAsync(false);
        var second = await fixture.PrepareAsync(true);
        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.Equal(1, first.Revision);
        Assert.Single(fixture.Chat.Requests);
        Assert.Empty(fixture.Search.Queries);
        Assert.Contains(fixture.Log.Entries, entry => entry.Contains("status=reused"));
    }

    [Theory]
    [InlineData(false, true, ChatProvider.DeepSeek)]
    [InlineData(true, false, ChatProvider.DeepSeek)]
    [InlineData(true, true, ChatProvider.OpenAiCompatible)]
    public async Task Search_requires_permission_setting_and_DeepSeek(bool allow, bool enabled, ChatProvider provider)
    {
        var fixture = new Fixture(enabled, provider);
        Assert.NotNull(await fixture.PrepareAsync(allow));
        Assert.Empty(fixture.Search.Queries);
    }

    [Fact]
    public async Task Search_queries_contain_only_title_year_season()
    {
        var fixture = new Fixture();
        var result = await fixture.PrepareAsync(true);
        Assert.NotNull(result);
        Assert.Equal(["Sample 2005 中文译名", "Sample 2005 角色 中文名", "Sample 2005 第2季 中文"], fixture.Search.Queries);
        Assert.Equal(new SeriesContextSources(true, 3), result.Sources);
        using var body = JsonDocument.Parse(Assert.Single(fixture.Chat.Requests).UserContent);
        Assert.Equal(3, body.RootElement.GetProperty("search_results").GetArrayLength());
    }

    [Fact]
    public async Task Search_failure_does_not_prevent_background_generation()
    {
        var fixture = new Fixture();
        fixture.Search.Fail = true;
        var result = await fixture.PrepareAsync(true);
        Assert.NotNull(result);
        Assert.Equal(3, fixture.Search.Queries.Count);
        Assert.Equal(new SeriesContextSources(true, 0), result.Sources);
    }

    [Fact]
    public async Task Posts_a_failed_revision_for_timeout_or_bad_response()
    {
        var timeout = new Fixture();
        timeout.Chat.Hang = true;
        var pending = timeout.PrepareAsync(false);
        await timeout.Chat.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
        timeout.ClockDelay.Elapsed.TrySetResult();
        Assert.Null(await pending.WaitAsync(TimeSpan.FromSeconds(5), Token));
        Assert.False(timeout.Store.Latest(Series.SeriesKey)!.IsReady);

        var malformed = new Fixture();
        malformed.Chat.Response = "{}";
        Assert.Null(await malformed.PrepareAsync(false));
        Assert.False(malformed.Store.Latest(Series.SeriesKey)!.IsReady);
    }

    [Fact]
    public async Task Caps_background_and_keeps_only_valid_glossary_pairs()
    {
        var fixture = new Fixture();
        fixture.Chat.Response = JsonSerializer.Serialize(new
        {
            background = new string('甲', 601),
            glossary = Enumerable.Range(0, 152).Select(i => new { source = i == 0 ? " " : $"Name {i}", target = "甲", note = "角色" })
        });
        var result = await fixture.PrepareAsync(false);
        Assert.NotNull(result);
        Assert.Equal(600, result.Background.Length);
        Assert.Equal(150, result.Glossary.Count);
        Assert.Equal("Name 1", result.Glossary[0].Source);
    }

    [Fact]
    public async Task Reuses_context_under_fallback_key()
    {
        var fixture = new Fixture();
        var saved = fixture.Store.Save("tv:sample", true, "旧背景", [new GlossaryEntry("Jon", "琼恩", "角色")],
            new SeriesContextSources(false, 0), DateTimeOffset.UtcNow);
        var request = new SeriesRequest("tmdb:tv:7", "Sample", 2015, 5) { FallbackSeriesKey = "tv:sample" };

        var result = await fixture.PrepareAsync(request, false);

        Assert.Same(saved, result);
        Assert.Empty(fixture.Chat.Requests);
    }

    [Fact]
    public async Task Sends_tmdb_facts_in_body()
    {
        var withFacts = new Fixture();
        var requestWithFacts = new SeriesRequest("tmdb:tv:7", "Sample", 2015, 5)
        {
            Facts = new SeriesFacts("示例剧", "Sample", "简介", ["Jon Snow"])
        };
        await withFacts.PrepareAsync(requestWithFacts, false);
        using (var doc = JsonDocument.Parse(Assert.Single(withFacts.Chat.Requests).UserContent))
        {
            var tmdb = doc.RootElement.GetProperty("tmdb");
            Assert.Equal("示例剧", tmdb.GetProperty("title").GetString());
            Assert.Equal("Sample", tmdb.GetProperty("original_title").GetString());
            Assert.Equal("简介", tmdb.GetProperty("overview").GetString());
            Assert.Equal("Jon Snow", tmdb.GetProperty("characters")[0].GetString());
        }

        var withoutFacts = new Fixture();
        await withoutFacts.PrepareAsync(Series, false);
        using (var doc = JsonDocument.Parse(Assert.Single(withoutFacts.Chat.Requests).UserContent))
        {
            Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("tmdb").ValueKind);
        }
    }

    [Fact]
    public async Task New_context_is_saved_under_primary_key()
    {
        var fixture = new Fixture();
        var request = new SeriesRequest("tmdb:tv:7", "Sample", 2015, 5) { FallbackSeriesKey = "tv:sample" };

        var result = await fixture.PrepareAsync(request, false);

        Assert.NotNull(result);
        Assert.Equal("tmdb:tv:7", result.SeriesKey);
        Assert.NotNull(fixture.Store.LatestReady("tmdb:tv:7"));
        Assert.Null(fixture.Store.LatestReady("tv:sample"));
    }

    private sealed class Fixture(bool enabled = true, ChatProvider provider = ChatProvider.DeepSeek)
    {
        public MockChat Chat { get; } = new();
        public MockSearch Search { get; } = new();
        public MockStore Store { get; } = new();
        public MockClockDelay ClockDelay { get; } = new();
        public MockLog Log { get; } = new();
        public MemoryRequestTraceStore Traces { get; } = new();

        public Task<SeriesContextRecord?> PrepareAsync(bool allow) => PrepareAsync(Series, allow);

        public Task<SeriesContextRecord?> PrepareAsync(SeriesRequest request, bool allow)
        {
            var settings = new MockSettings(new AppSettings { Translation = new() { WebSearch = enabled, Provider = provider } });
            var preparer = new SeriesContextPreparer(Chat, Search, Store, settings, ClockDelay, ClockDelay, Log, Traces);
            return preparer.PrepareAsync(request, ModelProfile.TryCreate(settings.Current.Translation)!, allow, Token);
        }
    }

    [Fact]
    public async Task Saves_series_trace_with_searches()
    {
        var fixture = new Fixture();
        var result = await fixture.PrepareAsync(true);

        Assert.NotNull(result);
        var rec = Assert.Single(fixture.Traces.Saved).Record;
        Assert.Equal(TraceKind.Series, rec.Kind);
        Assert.Null(rec.Video);
        Assert.Equal(TraceOutcome.Succeeded, rec.Result.Outcome);
        Assert.NotNull(rec.Series);
        Assert.Equal(fixture.Search.Queries.Count, rec.Series.Searches.Count);
        Assert.Equal(result.Revision, rec.Series.GlossaryRevision);
        Assert.Single(rec.Series.Glossary!);
    }

    [Fact]
    public async Task Series_trace_on_parse_failure()
    {
        var fixture = new Fixture();
        fixture.Chat.Response = "not json";

        var result = await fixture.PrepareAsync(false);

        Assert.Null(result);
        var rec = Assert.Single(fixture.Traces.Saved).Record;
        Assert.Equal(TraceKind.Series, rec.Kind);
        Assert.Equal(TraceOutcome.Failed, rec.Result.Outcome);
        Assert.NotNull(rec.Series!.ParseError);
        Assert.Null(rec.Series.GlossaryRevision);
    }

    [Fact]
    public async Task Reused_context_saves_no_trace()
    {
        var fixture = new Fixture();
        await fixture.PrepareAsync(false);
        Assert.Single(fixture.Traces.Saved);

        await fixture.PrepareAsync(false);
        Assert.Single(fixture.Traces.Saved);
    }

    private sealed class MockSettings(AppSettings initial) : ISettingsStore
    {
        public AppSettings Current { get; private set; } = initial;
        public event EventHandler? Changed;
        public void Update(Func<AppSettings, AppSettings> change)
        {
            Current = change(Current);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class MockClockDelay : IDelay, IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UnixEpoch;
        public TaskCompletionSource Elapsed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task DelayAsync(TimeSpan delay, CancellationToken ct)
        {
            Assert.Equal(TimeSpan.FromSeconds(60), delay);
            return Elapsed.Task.WaitAsync(ct);
        }
    }

    private sealed class MockLog : IAppLog
    {
        public ConcurrentQueue<string> Entries { get; } = new();
        public void Write(string eventName, string fields) => Entries.Enqueue(fields);
    }

    private sealed class MockSearch : ISearchProvider
    {
        public List<string> Queries { get; } = [];
        public bool Fail { get; set; }
        public Task<IReadOnlyList<SearchHit>> SearchAsync(string query, int maxResults, CancellationToken ct)
        {
            Assert.Equal(5, maxResults);
            Queries.Add(query);
            if (Fail)
                throw new ChatTransportException(ChatErrorKind.ServerError, 503, null);
            return Task.FromResult<IReadOnlyList<SearchHit>>([new("Sample", "https://example.test", "Reference")]);
        }
    }

    private sealed class MockChat : IChatTransport
    {
        public bool Hang { get; set; }
        public string Response { get; set; } = """{"background":"背景","glossary":[{"source":"Sample","target":"样例"}]}""";
        public List<ChatRequest> Requests { get; } = [];
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async IAsyncEnumerable<ChatStreamUpdate> StreamAsync(ChatRequest request, [EnumeratorCancellation] CancellationToken ct)
        {
            Requests.Add(request);
            Started.TrySetResult();
            if (Hang)
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            yield return new ChatStreamUpdate.Content(Response);
            yield return new ChatStreamUpdate.Completed(ChatFinish.Stop, "stop", null);
        }
    }

    private sealed class MockStore : ISeriesContextStore
    {
        private readonly List<SeriesContextRecord> records = [];
        public SeriesContextRecord? LatestReady(string seriesKey) => records.LastOrDefault(r => r.SeriesKey == seriesKey && r.IsReady);
        public SeriesContextRecord? Latest(string seriesKey) => records.LastOrDefault(r => r.SeriesKey == seriesKey);
        public SeriesContextRecord? Find(string seriesKey, int revision) => records.Find(r => r.SeriesKey == seriesKey && r.Revision == revision);
        public SeriesContextRecord Save(string seriesKey, bool isReady, string background, IReadOnlyList<GlossaryEntry> glossary,
            SeriesContextSources sources, DateTimeOffset now)
        {
            var record = new SeriesContextRecord(seriesKey, (Latest(seriesKey)?.Revision ?? 0) + 1, isReady, background, glossary, sources, now);
            records.Add(record);
            return record;
        }
    }
}
