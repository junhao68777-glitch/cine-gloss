using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Library;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.MediaServers;

public enum ConnectStep { Find, Login, Libraries, Done }

public sealed record ConnectServerTexts(string ProgressHint, string ThisDevice)
{
    public static ConnectServerTexts Windows { get; } = new("顶栏的扫描标记会显示进度", "电脑");
}

public sealed partial class ConnectServerViewModel(IServerProbe probe, IMediaServerClients clients,
    IMediaServerRepository servers, ISecretStore secrets, ILibraryService library, MediaServerStates states, IClock clock,
    ConnectServerTexts? platformTexts = null) : ObservableObject
{
    private readonly ConnectServerTexts texts = platformTexts ?? ConnectServerTexts.Windows;
    private MediaServerInfo? server;
    private bool relogin;
    [ObservableProperty] public partial ConnectStep Step { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<DiscoveredServer> Discovered { get; private set; } = [];
    [ObservableProperty] public partial DiscoveredServer? SelectedDiscovered { get; set; }
    [ObservableProperty] public partial string Address { get; set; } = "";
    [ObservableProperty] public partial string? AddressError { get; private set; }
    [ObservableProperty] public partial ServerEndpoint? Endpoint { get; private set; }
    [ObservableProperty] public partial string UserName { get; set; } = "";
    [ObservableProperty] public partial string? PasswordError { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<ServerLibraryItem> Libraries { get; private set; } = [];
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    public bool ShowsProgress { get; private set; } = true;
    public bool ReloginStartsHere => relogin && Step == ConnectStep.Login;
    public bool CanFinish => Libraries.Any(item => item.IsSelected);
    public string DoneText => $"正在同步 {Libraries.Where(item => item.IsSelected).Sum(item => item.Value.ItemCount)} 部影片，{texts.ProgressHint}。同步时浏览页照常可用。";

    partial void OnAddressChanged(string value) { SelectedDiscovered = null; AddressError = null; }

    public async Task StartAsync(CancellationToken ct)
    {
        try { Discovered = await probe.DiscoverAsync(TimeSpan.FromSeconds(2), ct); }
        catch (MediaServerException) { Discovered = []; }
    }

    public Task NextAsync(CancellationToken ct) => RunAsync(async () =>
    {
        AddressError = null;
        try
        {
            Endpoint = await probe.ProbeAsync(SelectedDiscovered?.Address ?? Address, ct);
            Step = ConnectStep.Login;
        }
        catch (MediaServerException error) { AddressError = ErrorText(error); }
    });

    public Task LoginAsync(string password, CancellationToken ct) => RunAsync(async () =>
    {
        if (Endpoint is not { } endpoint)
            return;
        PasswordError = null;
        try
        {
            var client = clients.Get(endpoint.Kind);
            var session = await client.LoginAsync(endpoint, UserName.Trim(), password, ct);
            var connection = new ServerConnection(endpoint.Kind, endpoint.Address, session.UserId, session.AccessToken);
            var available = await client.GetLibrariesAsync(connection, ct);
            var previous = servers.List().FirstOrDefault(item => item.ServerId == endpoint.ServerId);
            var selected = previous is null ? null : servers.ListLibraries(previous.Id).ToDictionary(item => item.Id);
            server = servers.Upsert(session, clock.UtcNow);
            secrets.Write(MediaServerSecrets.TokenKey(endpoint.ServerId), session.AccessToken);
            SetLibraries(available.Select(item => item with
            { IsSelected = selected is null || selected.TryGetValue(item.Id, out var prior) && prior.IsSelected }));
            Step = ConnectStep.Libraries;
        }
        catch (MediaServerException error) { PasswordError = ErrorText(error); }
    });

    public Task FinishAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (server is null || !CanFinish)
            return Task.CompletedTask;
        servers.SaveLibraries(server.Id, Libraries.Select(item => item.Value with { IsSelected = item.IsSelected }).ToArray());
        states.Set(new(server.Id, server.ServerId, server.Name, server.Kind, ServerState.Online));
        library.SyncServers([server.Id]);
        Step = ConnectStep.Done;
        return Task.CompletedTask;
    }

    public bool Back()
    {
        if (IsBusy)
            return true;
        if (Step == ConnectStep.Libraries && ShowsProgress)
        {
            Step = ConnectStep.Login;
            return true;
        }
        if (Step == ConnectStep.Login && !relogin)
        {
            Step = ConnectStep.Find;
            return true;
        }
        return false;
    }

    public Task StartReloginAsync(MediaServerInfo info, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        relogin = true;
        server = info;
        Endpoint = new(info.Kind, info.Address, info.ServerId, info.Name, "");
        UserName = info.UserName;
        Step = ConnectStep.Login;
        return Task.CompletedTask;
    }

    public Task StartLibrariesAsync(MediaServerInfo info, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        server = info;
        ShowsProgress = false;
        SetLibraries(servers.ListLibraries(info.Id));
        Step = ConnectStep.Libraries;
        return Task.CompletedTask;
    }

    private void SetLibraries(IEnumerable<ServerLibrary> available)
    {
        Libraries = available.Select(value => new ServerLibraryItem(value)).ToArray();
        foreach (var item in Libraries)
            item.PropertyChanged += (_, _) => OnPropertyChanged(nameof(CanFinish));
        OnPropertyChanged(nameof(CanFinish));
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (IsBusy) return;
        IsBusy = true;
        try { await action(); }
        finally { IsBusy = false; }
    }

    private string ErrorText(MediaServerException error) => error.Error switch
    {
        MediaServerError.NotMediaServer => "这个地址上不是 Jellyfin 或 Emby 服务器。",
        MediaServerError.TooOld => "服务器版本过旧，需要 Jellyfin 10.9 或 Emby 4.8 以上。",
        MediaServerError.BadCredentials or MediaServerError.Unauthorized => "用户名或密码错误。",
        MediaServerError.LockedOut => "这个账户暂时被服务器锁定了，通常是密码输错次数太多。等几分钟再试，或请服务器管理员解除锁定。",
        _ => $"连不上这个地址。检查地址和端口，以及{texts.ThisDevice}和服务器是否在同一个网络。"
    };
}
