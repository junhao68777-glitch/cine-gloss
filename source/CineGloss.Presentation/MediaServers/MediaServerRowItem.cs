using CineGloss.Core.MediaServers;

namespace CineGloss.Presentation.MediaServers;

public sealed record MediaServerRowItem(MediaServerInfo Info, string Status, StatusTone Tone)
{
    public string Title => $"{Info.Name} · {Info.Kind}";
    public string Details => $"用户 {Info.UserName} · {Info.SelectedLibraryCount} 个媒体库";
}
