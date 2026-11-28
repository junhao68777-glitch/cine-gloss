using System.Text;
using CineGloss.Core.Translation.Export;
using Microsoft.UI;
using Microsoft.Windows.Storage.Pickers;

namespace CineGloss.App.Windows.Files;

internal sealed class SubtitleExportPicker
{
    public async Task<string?> SaveAsync(WindowId windowId, ExportFile file)
    {
        var picker = new FileSavePicker(windowId) { SuggestedFileName = file.SuggestedName };
        var type = file.Extension.ToUpperInvariant();
        picker.FileTypeChoices.Add($"{type} 字幕 (*.{file.Extension})", ["." + file.Extension]);
        if (await picker.PickSaveFileAsync() is not { } selected)
            return null;
        await File.WriteAllTextAsync(selected.Path, file.Content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        return Path.GetFileName(selected.Path);
    }
}
