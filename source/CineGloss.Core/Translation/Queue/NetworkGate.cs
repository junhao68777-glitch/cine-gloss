using CineGloss.Core.Abstractions;

namespace CineGloss.Core.Translation.Queue;

internal sealed class NetworkGate : IDisposable
{
    private readonly INetworkStatus? network;
    private readonly ISettingsStore settings;
    private readonly Func<string> baseUrlProvider;
    private readonly object gate = new();
    private TranslationWait lastWait;
    private bool disposed;

    public NetworkGate(INetworkStatus? network, ISettingsStore settings, Func<string> baseUrlProvider)
    {
        this.network = network;
        this.settings = settings;
        this.baseUrlProvider = baseUrlProvider;
        lastWait = ComputeWait();
        if (network is not null)
            network.Changed += OnChanged;
        settings.Changed += OnChanged;
    }

    public event EventHandler? Changed;

    public INetworkStatus? Network => network;

    public bool IsLoopback => IsLoopbackAddress(baseUrlProvider());

    public TranslationWait CurrentWait => ComputeWait();

    public long Sequence => network?.Current.Sequence ?? 0;

    public static bool IsLoopbackAddress(string? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            return false;
        return Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri) && uri.IsLoopback;
    }

    public async Task WaitUntilReadyAsync(CancellationToken ct)
    {
        while (ComputeWait() != TranslationWait.None)
        {
            var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void Handler(object? _, EventArgs __)
            {
                if (ComputeWait() == TranslationWait.None)
                    tcs.TrySetResult();
            }

            Changed += Handler;
            try
            {
                if (ComputeWait() == TranslationWait.None)
                    return;
                await tcs.Task.WaitAsync(ct).ConfigureAwait(false);
            }
            finally
            {
                Changed -= Handler;
            }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
        }
        if (network is not null)
            network.Changed -= OnChanged;
        settings.Changed -= OnChanged;
    }

    private TranslationWait ComputeWait()
    {
        if (network is null || IsLoopbackAddress(baseUrlProvider()))
            return TranslationWait.None;

        var connection = network.Current.Connection;
        if (connection == NetworkConnection.None)
            return TranslationWait.Network;
        if (connection == NetworkConnection.Cellular && settings.Current.Translation.WifiOnly)
            return TranslationWait.WiFi;
        return TranslationWait.None;
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        bool notify;
        lock (gate)
        {
            if (disposed)
                return;
            var next = ComputeWait();
            notify = next != lastWait;
            lastWait = next;
        }

        if (notify)
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
