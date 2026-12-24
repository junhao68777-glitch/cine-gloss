using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Shell;

public sealed partial class TranslationTasksViewModel : ObservableObject, IDisposable
{
    private readonly TranslationQueue queue;
    private readonly IUiDispatcher dispatcher;
    private readonly Func<JobSnapshot, string>? videoName;
    private bool disposed;

    [ObservableProperty] public partial bool IsVisible { get; private set; }
    /// <summary>"翻译中 n" while any job runs, else "排队 n" (UX-BRW-08).</summary>
    [ObservableProperty] public partial string BadgeText { get; private set; } = "";
    /// <summary>True while a job is translating or preparing; the badge dot blinks.</summary>
    [ObservableProperty] public partial bool IsRunning { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<QueueRowItem> Items { get; private set; } = [];

    public TranslationTasksViewModel(
        TranslationQueue queue,
        IUiDispatcher dispatcher,
        Func<JobSnapshot, string>? videoName = null)
    {
        this.queue = queue;
        this.dispatcher = dispatcher;
        this.videoName = videoName;
        queue.Changed += OnQueueChanged;
        Refresh();
    }

    public void Refresh()
    {
        if (disposed)
            return;

        var active = queue.ActiveJobs;
        IsVisible = active.Count > 0;
        var running = active.Count(job => job.State != JobState.Queued && job.Wait == TranslationWait.None);
        var waitingWifi = active.Any(job => job.Wait == TranslationWait.WiFi);
        var waitingNetwork = active.Any(job => job.Wait == TranslationWait.Network);
        IsRunning = running > 0;
        BadgeText = active.Count == 0 ? ""
            : running > 0 ? $"翻译中 {running}"
            : waitingNetwork ? "等待网络"
            : waitingWifi ? "等待 Wi-Fi"
            : $"排队 {active.Count}";
        var rows = new QueueRowItem[active.Count];
        for (var i = 0; i < active.Count; i++)
        {
            var job = active[i];
            var progress = job.TotalCues > 0 ? Math.Clamp((double)job.DoneCues / job.TotalCues, 0, 1) : 0;
            rows[i] = new QueueRowItem(job.Key, videoName?.Invoke(job) ?? job.Title, job.TrackLabel, FormatStatus(job, progress), progress, false);
        }
        Items = rows;
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        queue.Changed -= OnQueueChanged;
    }

    private void OnQueueChanged(object? sender, TranslationChanged e)
    {
        if (!disposed)
            dispatcher.Post(Refresh);
    }

    /// <summary>"状态 · 百分比" for the tasks popover (UX-BRW-08).</summary>
    private static string FormatStatus(JobSnapshot job, double progress) => job.Wait switch
    {
        TranslationWait.Network => $"等待网络 · {(int)Math.Floor(progress * 100)}%",
        TranslationWait.WiFi => $"等待 Wi-Fi · {(int)Math.Floor(progress * 100)}%",
        _ => job.State switch
        {
            JobState.Queued => "排队中",
            JobState.PreparingContext => "正在准备剧集背景",
            _ => $"翻译中 · {(int)Math.Floor(progress * 100)}%"
        }
    };
}
