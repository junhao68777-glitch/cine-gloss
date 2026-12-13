namespace CineGloss.Core.MediaServers;

public sealed class MediaServerStates
{
    private readonly object gate = new();
    private Dictionary<long, ServerStatus> statuses = [];

    public event EventHandler? Changed;

    public IReadOnlyList<ServerStatus> All
    {
        get
        {
            lock (gate)
                return statuses.Values.OrderBy(status => status.Id).ToArray();
        }
    }

    public ServerStatus? Find(long id)
    {
        lock (gate)
            return statuses.GetValueOrDefault(id);
    }

    public ServerStatus? FindByServerId(string serverId)
    {
        lock (gate)
            return statuses.Values.FirstOrDefault(status =>
                status.ServerId.Equals(serverId, StringComparison.Ordinal));
    }

    public void Load(IEnumerable<ServerStatus> values)
    {
        lock (gate)
            statuses = values.ToDictionary(status => status.Id);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Set(ServerStatus status)
    {
        var changed = false;
        lock (gate)
        {
            if (!statuses.TryGetValue(status.Id, out var old) || old != status)
            {
                statuses[status.Id] = status;
                changed = true;
            }
        }
        if (changed)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Remove(long id)
    {
        var changed = false;
        lock (gate)
            changed = statuses.Remove(id);
        if (changed)
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
