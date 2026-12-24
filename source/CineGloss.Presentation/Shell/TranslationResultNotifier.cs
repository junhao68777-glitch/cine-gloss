using CineGloss.Core.Translation.Queue;

namespace CineGloss.Presentation.Shell;

public interface ITranslationResultSink
{
    void Show(TranslationResultNotice notice);
    void Cancel(TranslationJobKey key);
}

public sealed class TranslationResultNotifier : IDisposable
{
    private readonly TranslationQueue queue;
    private readonly ITranslationResultSink sink;
    private readonly Func<JobSnapshot, string> videoName;
    private readonly Func<string, bool> isWatching;
    private readonly object gate = new();
    private readonly Dictionary<TranslationJobKey, bool> activeStates = [];
    private readonly HashSet<TranslationJobKey> timeLimited = [];
    private bool disposed;

    public TranslationResultNotifier(
        TranslationQueue queue,
        ITranslationResultSink sink,
        Func<JobSnapshot, string> videoName,
        Func<string, bool> isWatching)
    {
        this.queue = queue ?? throw new ArgumentNullException(nameof(queue));
        this.sink = sink ?? throw new ArgumentNullException(nameof(sink));
        this.videoName = videoName ?? throw new ArgumentNullException(nameof(videoName));
        this.isWatching = isWatching ?? throw new ArgumentNullException(nameof(isWatching));

        foreach (var job in queue.ActiveJobs)
            activeStates[job.Key] = true;

        queue.Changed += OnQueueChanged;
    }

    public void StopForTimeLimit()
    {
        List<TranslationResultNotice> notices;
        lock (gate)
        {
            if (disposed)
                return;
            var active = queue.ActiveJobs;
            notices = new List<TranslationResultNotice>(active.Count);
            foreach (var job in active)
            {
                timeLimited.Add(job.Key);
                activeStates[job.Key] = false;
                notices.Add(new TranslationResultNotice(
                    job.Key,
                    "翻译已暂停",
                    videoName(job),
                    "系统限制了后台运行时间，点开后可以继续"));
            }
        }

        foreach (var notice in notices)
            sink.Show(notice);

        queue.StopAll();
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
        }
        queue.Changed -= OnQueueChanged;
    }

    private void OnQueueChanged(object? sender, TranslationChanged e)
    {
        var key = new TranslationJobKey(e.MediaId, e.TrackId);
        var snap = queue.Snapshot(key);
        TranslationResultNotice? toShow = null;
        var cancel = false;

        lock (gate)
        {
            if (disposed)
                return;

            if (snap is null)
            {
                activeStates.Remove(key);
                timeLimited.Remove(key);
                return;
            }

            var isActive = snap.State is JobState.Queued or JobState.PreparingContext or JobState.Running;
            if (timeLimited.Contains(key))
            {
                if (!isActive)
                {
                    timeLimited.Remove(key);
                    activeStates[key] = false;
                }
                return;
            }

            activeStates.TryGetValue(key, out var wasActive);
            activeStates[key] = isActive;

            if (isActive && !wasActive)
            {
                cancel = true;
            }
            else if (!isActive && wasActive)
            {
                if (!isWatching(snap.MediaId))
                    toShow = TranslationNotices.Result(snap, videoName(snap));
            }
        }

        if (cancel)
            sink.Cancel(key);
        else if (toShow is not null)
            sink.Show(toShow);
    }
}
