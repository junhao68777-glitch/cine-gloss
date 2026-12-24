using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Shell;

public sealed record TranslationProgressNotice(
    TranslationJobKey Key,
    string Title,
    string Text,
    int Percent,
    string? QueueText);

public sealed record TranslationResultNotice(
    TranslationJobKey Key,
    string Title,
    string VideoName,
    string? Detail);

public static class TranslationNotices
{
    public static TranslationProgressNotice? Progress(
        IReadOnlyList<JobSnapshot> active,
        Func<JobSnapshot, string> videoName)
    {
        ArgumentNullException.ThrowIfNull(active);
        ArgumentNullException.ThrowIfNull(videoName);

        if (active.Count == 0)
            return null;

        var current = active.FirstOrDefault(j => j.State != JobState.Queued) ?? active[0];
        var percent = current.TotalCues > 0
            ? Math.Clamp((int)Math.Floor(current.DoneCues * 100.0 / current.TotalCues), 0, 100)
            : 0;
        var title = current.Wait switch
        {
            TranslationWait.Network => "CineGloss · 等待网络",
            TranslationWait.WiFi => "CineGloss · 等待 Wi-Fi",
            _ => "CineGloss · 正在翻译"
        };
        var text = $"{videoName(current)} · {percent}%";
        var queueText = active.Count > 1 ? $"还有 {active.Count - 1} 个在排队" : null;
        return new TranslationProgressNotice(current.Key, title, text, percent, queueText);
    }

    public static TranslationResultNotice? Result(JobSnapshot job, string videoName)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.State switch
        {
            JobState.Completed => new TranslationResultNotice(
                job.Key, "翻译完成", videoName, "已存入缓存，断网也能看"),
            JobState.CompletedWithFailures => new TranslationResultNotice(
                job.Key,
                $"有 {job.Rows.Count(r => r.Kind == TranslationRowKind.Batch && r.State == BatchState.Failed)} 批没翻好",
                videoName,
                "点开可以重试"),
            JobState.ConfigurationError => new TranslationResultNotice(
                job.Key, "翻译已停止", videoName, TranslationText.StopReason(job.ConfigurationError)),
            _ => null
        };
    }
}
