using CineGloss.Core.Translation.Batching;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Player.Translation;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Shell;

public sealed partial class TranslationTasksViewModel : ObservableObject, IDisposable
{
    private readonly TranslationQueue queue;
    private readonly IUiDispatcher dispatcher;
    private bool disposed;

    [ObservableProperty] public partial bool IsVisible { get; private set; }
    [ObservableProperty] public partial string BadgeText { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<QueueRowItem> Items { get; private set; } = [];

    public TranslationTasksViewModel(TranslationQueue queue, IUiDispatcher dispatcher)
    {
        this.queue = queue;
        this.dispatcher = dispatcher;
        queue.Changed += OnQueueChanged;
        Refresh();
    }

    public void Refresh()
    {
        if (disposed)
            return;

        var active = queue.ActiveJobs;
        IsVisible = active.Count > 0;
        BadgeText = active.Count > 0 ? $"● 翻译中 {active.Count}" : "";
        var rows = new QueueRowItem[active.Count];
        for (var i = 0; i < active.Count; i++)
        {
            var job = active[i];
            var progress = job.TotalCues > 0 ? Math.Clamp((double)job.DoneCues / job.TotalCues, 0, 1) : 0;
            rows[i] = new QueueRowItem(job.MediaId, job.Title, FormatStatus(job), progress, false);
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

    private static string FormatStatus(JobSnapshot job)
    {
        if (job.State == JobState.Queued)
            return "排队中";
        if (job.State == JobState.PreparingContext)
            return "正在准备剧集背景";

        var batchTotal = 0;
        var batchDone = 0;
        foreach (var row in job.Rows)
        {
            if (row.Kind != TranslationRowKind.Batch || row.State == BatchState.Split)
                continue;
            batchTotal++;
            if (row.State == BatchState.Succeeded)
                batchDone++;
        }
        if (batchTotal == 0)
            return "翻译中";
        var current = Math.Min(batchDone + 1, batchTotal);
        return $"翻译中 第 {current} / {batchTotal} 批";
    }
}
