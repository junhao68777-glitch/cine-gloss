using System.Diagnostics;
using System.Globalization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Settings;

public sealed record CacheVideoItem(string MediaId, string Title, string StatusText);

public sealed record CacheDeletePrompt(
    string MediaId,
    string Title,
    IReadOnlyList<string> Paragraphs,
    string? GlossaryCheckboxText,
    bool StopsTranslation)
{
    internal IReadOnlyList<string> AffectedMediaIds { get; init; } = [MediaId];
}

public sealed class CacheSettingsViewModel(
    ITranslationCacheMaintenance cache,
    Func<string, VideoTranslationStatus> statusOf,
    Func<string, TimeSpan, CancellationToken, Task<bool>> stopAndWait,
    Action<string> forget,
    IAppLog log)
{
    private const long OneMegabyte = 1_048_576;
    private const long OneGigabyte = 1_073_741_824;

    public string SummaryText { get; private set; } = "还没有翻译过的视频";
    public IReadOnlyList<CacheVideoItem> Items { get; private set; } = [];

    public void Reload()
    {
        var totals = cache.Totals();
        SummaryText = totals.VideoCount <= 0
            ? "还没有翻译过的视频"
            : $"共 {totals.VideoCount} 个视频，{FormatSize(totals.Bytes)}";

        var videos = cache.ListVideos();
        var items = new CacheVideoItem[videos.Count];
        for (var i = 0; i < videos.Count; i++)
        {
            var video = videos[i];
            var status = statusOf(video.MediaId);
            items[i] = new CacheVideoItem(video.MediaId, FormatTitle(video), FormatStatus(status));
        }
        Items = items;
    }

    public CacheDeletePrompt? PrepareDelete(string mediaId)
    {
        var plan = cache.Plan(mediaId);
        if (plan is null)
            return null;

        var title = FormatTitle(plan.Video);
        var paragraphs = new List<string>
        {
            $"删除后，‘{title}’的译文和本句释义需要重新翻译，会重新请求 AI 接口。"
        };

        if (plan.SharedWith.Count > 0)
        {
            var names = string.Join('、', plan.SharedWith.Take(3).Select(FormatTitle));
            var suffix = plan.SharedWith.Count > 3 ? $" 等 {plan.SharedWith.Count} 个" : string.Empty;
            paragraphs.Add($"另有 {plan.SharedWith.Count} 个视频使用同一份字幕，它们的译文会一起删除：{names}{suffix}");
        }

        var affected = new List<string>(1 + plan.SharedWith.Count) { plan.Video.MediaId };
        affected.AddRange(plan.SharedWith.Select(v => v.MediaId));

        var stopsTranslation = affected.Any(id => statusOf(id).IsActive);
        if (stopsTranslation)
            paragraphs.Add("这个视频正在翻译，删除前会先停止翻译。");

        string? checkbox = null;
        foreach (var glossary in plan.Glossaries)
        {
            var seriesName = string.IsNullOrWhiteSpace(glossary.SeriesTitle) ? "这部剧" : glossary.SeriesTitle;
            if (glossary.OtherEpisodeCount == 0)
            {
                checkbox ??= $"同时删除‘{seriesName}’的人名术语对照表（之后翻译这部剧时会重新生成）";
            }
            else
            {
                paragraphs.Add($"‘{seriesName}’的其他 {glossary.OtherEpisodeCount} 集仍在使用人名术语对照表，对照表保留。");
            }
        }

        return new CacheDeletePrompt(plan.Video.MediaId, title, paragraphs, checkbox, stopsTranslation)
        {
            AffectedMediaIds = affected
        };
    }

    public async Task<string?> DeleteAsync(CacheDeletePrompt prompt, bool deleteGlossary, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(prompt);

        foreach (var id in prompt.AffectedMediaIds)
        {
            if (statusOf(id).IsActive)
            {
                var stopped = await stopAndWait(id, TimeSpan.FromSeconds(10), ct).ConfigureAwait(false);
                if (!stopped)
                    return "停止翻译超时，没有删除缓存，请稍后再试。";
            }
        }

        var sw = Stopwatch.StartNew();
        var result = cache.Delete(prompt.MediaId, deleteGlossary);
        sw.Stop();

        foreach (var id in prompt.AffectedMediaIds)
            forget(id);

        log.Write("cache", FormattableString.Invariant($"cache delete {result.Revisions} {result.Videos} {result.Glossaries} {sw.ElapsedMilliseconds}"));
        Reload();
        return null;
    }

    public static string FormatSize(long bytes)
    {
        if (bytes < OneMegabyte)
            return "小于 1 MB";
        if (bytes < OneGigabyte)
            return string.Create(CultureInfo.InvariantCulture, $"约 {bytes / (double)OneMegabyte:F1} MB");
        return string.Create(CultureInfo.InvariantCulture, $"约 {bytes / (double)OneGigabyte:F1} GB");
    }

    private static string FormatTitle(CachedVideo video) =>
        !string.IsNullOrWhiteSpace(video.SeriesTitle) && video.Season is { } s && video.Episode is { } e
            ? FormattableString.Invariant($"{video.SeriesTitle} 第 {s} 季 第 {e} 集")
            : video.Title;

    private static string FormatStatus(VideoTranslationStatus status)
    {
        if (status.IsActive)
            return TranslationText.VideoStatus(status);
        return status.State switch
        {
            VideoTranslationState.Translated => string.Create(CultureInfo.InvariantCulture, $"已翻译 · {status.Total:N0} 条"),
            VideoTranslationState.Partial => string.Create(CultureInfo.InvariantCulture, $"部分翻译 · {status.Done:N0} / {status.Total:N0} 条"),
            _ => "未翻译"
        };
    }
}
