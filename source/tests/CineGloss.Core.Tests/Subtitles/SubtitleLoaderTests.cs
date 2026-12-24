using System.Text.RegularExpressions;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Core.Subtitles;

namespace CineGloss.Core.Tests.Subtitles;

public sealed class SubtitleLoaderTests
{
    private static readonly VideoIdentity Identity = new("v.mkv", 1024, DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000));
    private static readonly Cue[] SampleCues = [new(0, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), "Hello", null)];

    private static SubtitleTrack Track(string id, string? lang, SubtitleFormat format = SubtitleFormat.Srt, string version = "mkv-1") =>
        new(id, lang, null, false, format) { ExtractorVersion = version };

    [Fact]
    public async Task Reads_unknown_and_english_but_skips_other_languages_and_graphics()
    {
        var source = new StubSource(
            [Track("mkv:1", "eng"), Track("mkv:2", "fre"), Track("mkv:3", "und", SubtitleFormat.Ass), Track("mkv:4", "eng", SubtitleFormat.Graphic)],
            new Dictionary<string, IReadOnlyList<Cue>> { ["mkv:1"] = SampleCues, ["mkv:3"] = SampleCues });
        var loader = new SubtitleLoader(new MemoryCache(), new RecordingLog());

        var result = await loader.LoadAsync("m1", Identity, source, null, TestContext.Current.CancellationToken);

        Assert.Equal(["mkv:1", "mkv:3"], source.RequestedIds);
        Assert.Equal(4, result.Tracks.Count);
        Assert.Equal(2, result.Loaded.Count);
    }

    [Fact]
    public async Task Loads_chinese_tracks_in_same_read()
    {
        var source = new StubSource(
            [Track("mkv:1", "eng"), Track("mkv:2", "chi"), Track("mkv:3", "fre"), Track("mkv:4", "chi", SubtitleFormat.Graphic)],
            new Dictionary<string, IReadOnlyList<Cue>> { ["mkv:1"] = SampleCues, ["mkv:2"] = SampleCues });
        var loader = new SubtitleLoader(new MemoryCache(), new RecordingLog());

        var result = await loader.LoadAsync("m1", Identity, source, null, TestContext.Current.CancellationToken);

        Assert.Equal(1, source.ReadCalls);
        Assert.Equal(["mkv:1", "mkv:2"], source.RequestedIds);
        Assert.Equal(2, result.Loaded.Count);
    }

    [Fact]
    public async Task Uses_cache_when_version_size_and_time_match()
    {
        var cache = new MemoryCache();
        cache.Save(new CachedSubtitleTrack("m1", "mkv:1", "mkv-1", Identity.Size, Identity.LastWriteTimeUtc, SourceHash.Compute(SampleCues), SampleCues));
        var source = new StubSource([Track("mkv:1", "eng")], new Dictionary<string, IReadOnlyList<Cue>>());
        var loader = new SubtitleLoader(cache, new RecordingLog());

        var result = await loader.LoadAsync("m1", Identity, source, null, TestContext.Current.CancellationToken);

        Assert.Equal(0, source.ReadCalls);
        Assert.Single(result.Loaded);
    }

    [Fact]
    public async Task Cache_misses_when_file_size_or_time_changed()
    {
        var cache = new MemoryCache();
        cache.Save(new CachedSubtitleTrack("m1", "mkv:1", "mkv-1", Identity.Size - 1, Identity.LastWriteTimeUtc, "old", []));
        var source = new StubSource([Track("mkv:1", "eng")], new Dictionary<string, IReadOnlyList<Cue>> { ["mkv:1"] = SampleCues });
        var loader = new SubtitleLoader(cache, new RecordingLog());

        await loader.LoadAsync("m1", Identity, source, null, TestContext.Current.CancellationToken);

        Assert.Equal(1, source.ReadCalls);
        Assert.Equal(Identity.Size, cache.Find("m1", "mkv:1")!.SourceSize);

        var later = Identity with { LastWriteTimeUtc = Identity.LastWriteTimeUtc.AddSeconds(1) };
        await loader.LoadAsync("m1", later, source, null, TestContext.Current.CancellationToken);
        Assert.Equal(2, source.ReadCalls);
    }

    [Fact]
    public async Task Cache_misses_when_extractor_version_changed()
    {
        var cache = new MemoryCache();
        cache.Save(new CachedSubtitleTrack("m1", "mkv:1", "mkv-0", Identity.Size, Identity.LastWriteTimeUtc, "old", []));
        var source = new StubSource([Track("mkv:1", "eng", version: "mkv-1")], new Dictionary<string, IReadOnlyList<Cue>> { ["mkv:1"] = SampleCues });
        var loader = new SubtitleLoader(cache, new RecordingLog());

        await loader.LoadAsync("m1", Identity, source, null, TestContext.Current.CancellationToken);
        Assert.Equal(1, source.ReadCalls);
    }

    [Fact]
    public async Task Saves_read_tracks_with_source_hash()
    {
        var cache = new MemoryCache();
        var source = new StubSource([Track("mkv:1", "eng")], new Dictionary<string, IReadOnlyList<Cue>> { ["mkv:1"] = SampleCues });
        var loader = new SubtitleLoader(cache, new RecordingLog());

        await loader.LoadAsync("m1", Identity, source, null, TestContext.Current.CancellationToken);
        Assert.Equal(SourceHash.Compute(SampleCues), cache.Find("m1", "mkv:1")!.SourceHash);
    }

    [Fact]
    public async Task Failed_tracks_are_reported_and_not_cached()
    {
        var cache = new MemoryCache();
        var log = new RecordingLog();
        var source = new StubSource([Track("mkv:1", "chi"), Track("mkv:2", "eng")],
            new Dictionary<string, IReadOnlyList<Cue>>(),
            new Dictionary<string, string> { ["mkv:2"] = "unsupported-lacing" });
        var loader = new SubtitleLoader(cache, log);

        var result = await loader.LoadAsync("m1", Identity, source, null, TestContext.Current.CancellationToken);

        Assert.Contains("mkv:2", result.Failed);
        Assert.Null(cache.Find("m1", "mkv:2"));
        Assert.Contains(log.Entries, e => e.Event == "subtitle.failed" && e.Fields == "track=1 reason=unsupported-lacing");
    }

    [Fact]
    public async Task Logs_summary_without_names()
    {
        var log = new RecordingLog();
        var source = new StubSource(
            [Track("mkv:1", "eng"), Track("mkv:2", "chi"), Track("mkv:3", "und", SubtitleFormat.Ass), Track("mkv:4", "eng", SubtitleFormat.Graphic)],
            new Dictionary<string, IReadOnlyList<Cue>> { ["mkv:1"] = SampleCues, ["mkv:2"] = SampleCues, ["mkv:3"] = SampleCues });
        var loader = new SubtitleLoader(new MemoryCache(), log);

        await loader.LoadAsync("m1", Identity, source, null, TestContext.Current.CancellationToken);

        var entry = Assert.Single(log.Entries, e => e.Event == "subtitle.loaded");
        Assert.Matches(new Regex(@"^ms=\d+ tracks=4 candidates=3 cached=0 read=3 failed=0 method=cues$"), entry.Fields);
    }

    [Fact]
    public async Task No_candidates_skips_reading()
    {
        var log = new RecordingLog();
        var source = new StubSource([Track("mkv:1", "fre")], new Dictionary<string, IReadOnlyList<Cue>>());
        var loader = new SubtitleLoader(new MemoryCache(), log);

        var result = await loader.LoadAsync("m1", Identity, source, null, TestContext.Current.CancellationToken);

        Assert.Equal(0, source.ReadCalls);
        Assert.Empty(result.Loaded);
        Assert.Contains(log.Entries, e => e.Event == "subtitle.loaded" && e.Fields.EndsWith("method=none", StringComparison.Ordinal));
    }

    private sealed class StubSource(
        IReadOnlyList<SubtitleTrack> tracks,
        IReadOnlyDictionary<string, IReadOnlyList<Cue>> cues,
        IReadOnlyDictionary<string, string>? failures = null) : ISubtitleSource
    {
        public int ReadCalls { get; private set; }
        public IReadOnlyCollection<string> RequestedIds { get; private set; } = [];

        public ValueTask<IReadOnlyList<SubtitleTrack>> ListTracksAsync(CancellationToken ct) => ValueTask.FromResult(tracks);

        public ValueTask<SubtitleReadResult> ReadCuesAsync(IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct)
        {
            ReadCalls++;
            RequestedIds = trackIds;
            return ValueTask.FromResult(new SubtitleReadResult(cues, failures ?? new Dictionary<string, string>(), "cues"));
        }
    }

    private sealed class MemoryCache : ISubtitleTrackCache
    {
        private readonly Dictionary<(string, string), CachedSubtitleTrack> _items = [];
        public CachedSubtitleTrack? Find(string mediaId, string trackId) => _items.GetValueOrDefault((mediaId, trackId));
        public void Save(CachedSubtitleTrack track) => _items[(track.MediaId, track.TrackId)] = track;
        public void Delete(string mediaId, string trackId) => _items.Remove((mediaId, trackId));
    }

    private sealed class RecordingLog : IAppLog
    {
        public List<(string Event, string Fields)> Entries { get; } = [];
        public void Write(string eventName, string fields) => Entries.Add((eventName, fields));
    }
}
