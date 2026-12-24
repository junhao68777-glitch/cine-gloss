namespace CineGloss.Core.Abstractions;

public enum NetworkConnection
{
    None,
    Cellular,
    Other
}

public readonly record struct NetworkState(NetworkConnection Connection, long Sequence);

public interface INetworkStatus
{
    NetworkState Current { get; }
    event EventHandler? Changed;
}

public sealed class NetworkStatusTracker(NetworkConnection initial) : INetworkStatus
{
    private readonly object gate = new();
    private NetworkConnection connection = initial;
    private long sequence;

    public NetworkState Current
    {
        get
        {
            lock (gate)
                return new NetworkState(connection, sequence);
        }
    }

    public event EventHandler? Changed;

    public void Report(NetworkConnection next)
    {
        var changed = false;
        lock (gate)
        {
            if (connection == next)
                return;
            connection = next;
            sequence++;
            changed = true;
        }

        if (changed)
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
