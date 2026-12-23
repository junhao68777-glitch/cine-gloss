using CineGloss.Core.Subtitles;

namespace CineGloss.Presentation.Tests.Fakes;

internal sealed class FakeSubtitleSource : ISubtitleSource
{
    public IReadOnlyList<SubtitleTrack> Tracks { get; set; } = [];
    public Dictionary<string, IReadOnlyList<Cue>> Cues { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> Failures { get; } = new(StringComparer.Ordinal);
    public string Method { get; set; } = "cues";
    public Exception? ListError { get; set; }
    public TaskCompletionSource? DelayRead { get; set; }
    public TaskCompletionSource ReadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public IProgress<double>? LastProgress { get; private set; }
    public int ListCalls { get; private set; }
    public bool ReadWasCanceled { get; private set; }

    public ValueTask<IReadOnlyList<SubtitleTrack>> ListTracksAsync(CancellationToken ct)
    {
        ListCalls++;
        ct.ThrowIfCancellationRequested();
        if (ListError is not null)
            throw ListError;
        return ValueTask.FromResult(Tracks);
    }

    public async ValueTask<SubtitleReadResult> ReadCuesAsync(IReadOnlyCollection<string> trackIds, IProgress<double>? progress, CancellationToken ct)
    {
        LastProgress = progress;
        ReadStarted.TrySetResult();
        if (DelayRead is not null)
        {
            try
            {
                await DelayRead.Task.WaitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                ReadWasCanceled = true;
                throw;
            }
        }
        ct.ThrowIfCancellationRequested();
        var resCues = new Dictionary<string, IReadOnlyList<Cue>>(StringComparer.Ordinal);
        var resFailures = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var id in trackIds)
        {
            if (Failures.TryGetValue(id, out var reason))
                resFailures[id] = reason;
            else if (Cues.TryGetValue(id, out var list))
                resCues[id] = list;
        }
        return new SubtitleReadResult(resCues, resFailures, Method);
    }
}
