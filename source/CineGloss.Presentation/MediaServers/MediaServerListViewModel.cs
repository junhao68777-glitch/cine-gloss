using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.MediaServers;

public sealed partial class MediaServerListViewModel : ObservableObject, IDisposable
{
    private readonly IMediaServerRepository servers;
    private readonly IMediaServerClients clients;
    private readonly ISecretStore secrets;
    private readonly ILibraryService library;
    private readonly MediaServerStates states;
    private readonly LibraryChanges changes;
    private readonly IUiDispatcher dispatcher;
    private readonly IClock clock;
    private bool disposed;
    [ObservableProperty] public partial IReadOnlyList<MediaServerRowItem> Rows { get; private set; } = [];

    public MediaServerListViewModel(IMediaServerRepository servers, IMediaServerClients clients, ISecretStore secrets,
        ILibraryService library, MediaServerStates states, LibraryChanges changes, IUiDispatcher dispatcher, IClock clock)
    {
        this.servers = servers; this.clients = clients; this.secrets = secrets; this.library = library;
        this.states = states; this.changes = changes; this.dispatcher = dispatcher; this.clock = clock;
        states.Changed += OnChange;
        library.ScanStatusChanged += OnChange;
        Reload();
    }

    public void Reload()
    {
        if (disposed) return;
        var sync = library.ScanStatus;
        Rows = servers.List().Select(info =>
        {
            var (text, tone) = ServerStatusText.Format(info, sync.IsScanning ? sync.Servers.FirstOrDefault(row => row.ServerId == info.Id) : null, clock.UtcNow.ToLocalTime());
            return new MediaServerRowItem(info, text, tone);
        }).ToArray();
    }

    public async Task DisconnectAsync(MediaServerRowItem row, CancellationToken ct)
    {
        var info = row.Info;
        var key = MediaServerSecrets.TokenKey(info.ServerId);
        if (secrets.Read(key) is { } token)
        {
            try { await clients.Get(info.Kind).LogoutAsync(new(info.Kind, info.Address, info.UserId, token), ct); }
            catch (MediaServerException) { }
        }
        secrets.Delete(key);
        servers.Remove(info.Id);
        states.Remove(info.Id);
        changes.Notify();
        Reload();
    }

    private void OnChange(object? sender, EventArgs args) => dispatcher.Post(Reload);
    public void Dispose()
    {
        disposed = true;
        states.Changed -= OnChange;
        library.ScanStatusChanged -= OnChange;
    }
}
