using Microsoft.UI;
using Microsoft.Windows.Storage.Pickers;

namespace CineGloss.App.Windows.Files;

internal sealed class VideoFilePicker
{
    public async Task<string?> PickAsync(WindowId windowId)
    {
        var picker = new FileOpenPicker(windowId);
        picker.FileTypeFilter.Add(".mkv");
        picker.FileTypeFilter.Add(".mp4");
        return (await picker.PickSingleFileAsync())?.Path;
    }
}
