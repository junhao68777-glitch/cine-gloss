using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Settings;
using Xunit;

namespace CineGloss.Presentation.Tests.Settings;

public sealed class CacheSettingsViewModelTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Items_show_titles_and_status_counts()
    {
        var fake = new FakeCacheMaintenance
        {
            Videos =
            [
                new("m1", "mkv:0", "SDH · SRT", "GoT.S05E02", "权力的游戏", 5, 2, "s1", T0.AddHours(2)),
                new("m2", "mkv:0", "外挂 srt", "Movie A", null, null, null, "s2", T0.AddHours(1)),
                new("m3", "mkv:0", "English · SRT", "Movie B", null, null, null, "s3", T0)
            ],
            TotalsResult = new(3, 524_288)
        };
        var statuses = new Dictionary<string, VideoTranslationStatus>
        {
            ["m1"] = new(VideoTranslationState.Translated, 1234, 1234, false),
            ["m2"] = new(VideoTranslationState.Partial, 300, 1234, false),
            ["m3"] = new(VideoTranslationState.Partial, 45, 100, true)
        };

        var vm = new CacheSettingsViewModel(fake, (key, _) => statuses[key.MediaId], (_, _, _) => Task.FromResult(true), _ => { }, new MemoryLog());
        vm.Reload();

        Assert.Equal(3, vm.Items.Count);
        Assert.Equal(new CacheVideoItem(new("m1", "mkv:0"), "权力的游戏 第 5 季 第 2 集", "SDH · SRT · 已翻译 · 1,234 条"), vm.Items[0]);
        Assert.Equal(new CacheVideoItem(new("m2", "mkv:0"), "Movie A", "外挂 srt · 部分翻译 · 300 / 1,234 条"), vm.Items[1]);
        Assert.Equal(new CacheVideoItem(new("m3", "mkv:0"), "Movie B", "English · SRT · 翻译中 45%"), vm.Items[2]);
    }

    [Fact]
    public void Empty_track_label_shows_default()
    {
        var fake = new FakeCacheMaintenance { Videos = [new("m1", "mkv:0", "", "Movie", null, null, null, "s1", T0)] };
        var vm = new CacheSettingsViewModel(fake, (_, _) => new(VideoTranslationState.Translated, 10, 10, false),
            (_, _, _) => Task.FromResult(true), _ => { }, new MemoryLog());

        vm.Reload();

        Assert.Equal("英语字幕 · 已翻译 · 10 条", Assert.Single(vm.Items).StatusText);
    }

    [Fact]
    public void Summary_formats_size()
    {
        var fake = new FakeCacheMaintenance { TotalsResult = new(0, 0) };
        var vm = new CacheSettingsViewModel(fake, (_, _) => new(VideoTranslationState.NotTranslated, 0, 0, false), (_, _, _) => Task.FromResult(true), _ => { }, new MemoryLog());
        vm.Reload();
        Assert.Equal("还没有翻译过的视频", vm.SummaryText);

        fake.TotalsResult = new(1, 524_288);
        vm.Reload();
        Assert.Equal("共 1 个视频，小于 1 MB", vm.SummaryText);

        fake.TotalsResult = new(2, 12_900_000);
        vm.Reload();
        Assert.Equal("共 2 个视频，约 12.3 MB", vm.SummaryText);

        fake.TotalsResult = new(3, 1_288_490_189);
        vm.Reload();
        Assert.Equal("共 3 个视频，约 1.2 GB", vm.SummaryText);
    }

    [Fact]
    public void Delete_prompt_lists_shared_videos_and_glossary_choice()
    {
        var main = new CachedVideo("m0", "mkv:0", "", "Main", "权力的游戏", 1, 1, "s1", T0);
        var fake = new FakeCacheMaintenance
        {
            PlanResult = new CacheDeletionPlan(
                main,
                [
                    new("m1", "mkv:0", "", "A", null, null, null, "s1", T0),
                    new("m2", "mkv:0", "", "B", null, null, null, "s1", T0),
                    new("m3", "mkv:0", "", "C", null, null, null, "s1", T0),
                    new("m4", "mkv:0", "", "D", null, null, null, "s1", T0)
                ],
                [new GlossaryUse("tv:x", "权力的游戏", 0)])
        };
        var vm = new CacheSettingsViewModel(fake, (_, _) => new(VideoTranslationState.Translated, 10, 10, false), (_, _, _) => Task.FromResult(true), _ => { }, new MemoryLog());

        var prompt = vm.PrepareDelete(new("m0", "mkv:0"));
        Assert.NotNull(prompt);
        Assert.Equal("删除后，‘权力的游戏 第 1 季 第 1 集’的字幕轨‘英语字幕’的译文和本句释义需要重新翻译，会重新请求 AI 接口。", prompt!.Paragraphs[0]);
        Assert.Equal("另有 4 个视频使用同一份字幕，它们的译文会一起删除：A、B、C 等 4 个", prompt.Paragraphs[1]);
        Assert.Equal("同时删除‘权力的游戏’的人名术语对照表（之后翻译这部剧时会重新生成）", prompt.GlossaryCheckboxText);

        fake.PlanResult = new CacheDeletionPlan(main, [], [new GlossaryUse("tv:x", null, 2)]);
        var prompt2 = vm.PrepareDelete(new("m0", "mkv:0"));
        Assert.NotNull(prompt2);
        Assert.Null(prompt2!.GlossaryCheckboxText);
        Assert.Contains("‘这部剧’的其他 2 集仍在使用人名术语对照表，对照表保留。", prompt2.Paragraphs);
    }

    [Fact]
    public void Delete_prompt_mentions_other_tracks()
    {
        var main = new CachedVideo("m1", "mkv:0", "英语 · SRT", "Movie A", null, null, null, "s1", T0);
        var other = main with { TrackId = "mkv:1", TrackLabel = "SDH · SRT", SourceHash = "s2" };
        var fake = new FakeCacheMaintenance { Videos = [main, other], PlanResult = new(main, [], []) };
        var vm = new CacheSettingsViewModel(fake, (_, _) => new(VideoTranslationState.Translated, 10, 10, false),
            (_, _, _) => Task.FromResult(true), _ => { }, new MemoryLog());

        Assert.Equal("删除后，‘Movie A’的字幕轨‘英语 · SRT’的译文和本句释义需要重新翻译，会重新请求 AI 接口；这个视频的其他字幕轨不受影响。",
            Assert.Single(vm.PrepareDelete(main.Key)!.Paragraphs));
        fake.Videos = [main];
        Assert.DoesNotContain("其他字幕轨", Assert.Single(vm.PrepareDelete(main.Key)!.Paragraphs));
    }

    [Fact]
    public async Task Delete_stops_only_affected_keys()
    {
        var main = new CachedVideo("m1", "mkv:0", "英语 · SRT", "Movie A", null, null, null, "s1", T0);
        var other = main with { TrackId = "mkv:1", SourceHash = "s2" };
        var fake = new FakeCacheMaintenance { Videos = [main, other], PlanResult = new(main, [], []) };
        var stopped = new List<TranslationJobKey>();
        var forgotten = new List<TranslationJobKey>();
        var vm = new CacheSettingsViewModel(fake, (_, _) => new(VideoTranslationState.Partial, 1, 10, true),
            (key, _, _) => { stopped.Add(key); return Task.FromResult(true); }, forgotten.Add, new MemoryLog());

        var result = await vm.DeleteAsync(vm.PrepareDelete(main.Key)!, false, TestContext.Current.CancellationToken);

        Assert.Null(result);
        Assert.Equal([main.Key], stopped);
        Assert.Equal([main.Key], forgotten);
    }

    [Fact]
    public async Task Delete_stops_active_translation_first()
    {
        var main = new CachedVideo("m1", "mkv:0", "", "Movie A", null, null, null, "s1", T0);
        var order = new List<string>();
        var fake = new FakeCacheMaintenance
        {
            PlanResult = new CacheDeletionPlan(main, [], []),
            OnDelete = (_, _) => { order.Add("delete"); return new CacheDeletionResult(1, 1, 0); }
        };
        var log = new MemoryLog();
        var vm = new CacheSettingsViewModel(
            fake,
            (_, _) => new(VideoTranslationState.Partial, 5, 10, true),
            (id, _, _) => { order.Add($"stop:{id.MediaId}"); return Task.FromResult(true); },
            id => order.Add($"forget:{id.MediaId}"),
            log);

        var prompt = vm.PrepareDelete(new("m1", "mkv:0"));
        Assert.NotNull(prompt);
        Assert.True(prompt!.StopsTranslation);
        Assert.Contains("这个视频正在翻译，删除前会先停止翻译。", prompt.Paragraphs);

        var err = await vm.DeleteAsync(prompt, false, CancellationToken.None);
        Assert.Null(err);
        Assert.Equal(["stop:m1", "delete", "forget:m1"], order);
        Assert.Contains(log.Entries, e => e.Fields.Contains("cache delete 1 1 0 ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Delete_reports_timeout_without_deleting()
    {
        var main = new CachedVideo("m1", "mkv:0", "", "Movie A", null, null, null, "s1", T0);
        var deleted = false;
        var fake = new FakeCacheMaintenance
        {
            PlanResult = new CacheDeletionPlan(main, [], []),
            OnDelete = (_, _) => { deleted = true; return new CacheDeletionResult(1, 1, 0); }
        };
        var vm = new CacheSettingsViewModel(
            fake,
            (_, _) => new(VideoTranslationState.Partial, 5, 10, true),
            (_, _, _) => Task.FromResult(false),
            _ => { },
            new MemoryLog());

        var prompt = vm.PrepareDelete(new("m1", "mkv:0"))!;
        var err = await vm.DeleteAsync(prompt, false, CancellationToken.None);
        Assert.Equal("停止翻译超时，没有删除缓存，请稍后再试。", err);
        Assert.False(deleted);
    }

    private sealed class FakeCacheMaintenance : ITranslationCacheMaintenance
    {
        public IReadOnlyList<CachedVideo> Videos { get; set; } = [];
        public CacheTotals TotalsResult { get; set; } = new(0, 0);
        public CacheDeletionPlan? PlanResult { get; set; }
        public Func<TranslationJobKey, bool, CacheDeletionResult>? OnDelete { get; set; }

        public IReadOnlyList<CachedVideo> ListVideos() => Videos;
        public CacheTotals Totals() => TotalsResult;
        public CacheDeletionPlan? Plan(TranslationJobKey key) => PlanResult;
        public CacheDeletionResult Delete(TranslationJobKey key, bool deleteUnusedGlossaries) =>
            OnDelete?.Invoke(key, deleteUnusedGlossaries) ?? new CacheDeletionResult(1, 1, 0);
    }
}
