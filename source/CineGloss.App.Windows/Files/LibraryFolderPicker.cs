using Microsoft.UI;
using Microsoft.Windows.Storage.Pickers;

namespace CineGloss.App.Windows.Files;

internal sealed class LibraryFolderPicker
{
    public async Task<string?> PickAsync(WindowId windowId)
    {
        var picker = new FolderPicker(windowId);
        return (await picker.PickSingleFolderAsync())?.Path;
    }
}
