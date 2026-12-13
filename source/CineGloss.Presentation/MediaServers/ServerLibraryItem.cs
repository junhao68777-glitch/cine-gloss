using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.MediaServers;

public sealed partial class ServerLibraryItem : ObservableObject
{
    public ServerLibraryItem(ServerLibrary value) { Value = value; IsSelected = value.IsSelected; }
    public ServerLibrary Value { get; }
    public string Name => Value.Name;
    public string Detail => $"{(Value.Kind == MediaKind.Tv ? "剧集库" : "电影库")} · {Value.ItemCount} 部";
    [ObservableProperty] public partial bool IsSelected { get; set; }
}
