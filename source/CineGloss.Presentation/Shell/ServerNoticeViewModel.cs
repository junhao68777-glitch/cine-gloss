using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Shell;

public sealed partial class ServerNoticeViewModel : ObservableObject, IDisposable
{
    private readonly MediaServerStates states;
    private readonly IUiDispatcher dispatcher;

    [ObservableProperty] public partial string? ExpiredText { get; private set; }
    public static string? ProgressText(ServerNotice? notice) => notice?.Kind == ServerNoticeKind.ProgressDeferred
        ? "服务器离线，播放进度先记在本机，恢复后自动写回"
        : null;

    public ServerNoticeViewModel(MediaServerStates states, IUiDispatcher dispatcher)
    {
        this.states = states;
        this.dispatcher = dispatcher;
        states.Changed += OnChanged;
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs args) => dispatcher.Post(Refresh);

    private void Refresh()
    {
        var names = states.All.Where(info => info.State == ServerState.Expired).Select(info => $"‘{info.Name}’").ToArray();
        ExpiredText = names.Length > 0 ? $"服务器{string.Join("、", names)}的登录已失效" : null;
    }

    public void Dispose() => states.Changed -= OnChanged;
}
