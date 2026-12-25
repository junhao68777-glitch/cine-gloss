using CineGloss.App.Android.LocalFiles;
using CineGloss.Infrastructure.Library;

namespace CineGloss.App.Android.Playback.Probe;

internal sealed class ProbeSchedule(MediaProbeWorker worker, PlayerHost player, LocalGrantStates grants)
{
    private readonly object gate = new();
    private bool started;

    public void Start()
    {
        lock (gate)
        {
            if (started)
                return;
            started = true;
        }

        player.OpenChanged += OnPlayerOpenChanged;
        grants.Changed += OnGrantsChanged;
        worker.SetPaused(player.IsOpen);
        worker.Start();
    }

    private void OnPlayerOpenChanged(object? sender, EventArgs e) =>
        worker.SetPaused(player.IsOpen);

    private void OnGrantsChanged(object? sender, EventArgs e) =>
        worker.RetryUnavailable();
}
