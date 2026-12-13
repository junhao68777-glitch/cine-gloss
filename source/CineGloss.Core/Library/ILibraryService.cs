namespace CineGloss.Core.Library;

public interface ILibraryService
{
    IReadOnlyList<LibraryRoot> Roots { get; }
    bool IsScanning { get; }
    LibraryScanStatus ScanStatus { get; }
    event EventHandler? ScanStatusChanged;
    LibraryRoot AddFolder(string path);
    void RemoveFolder(long rootId);
    void RescanAll();
    void SyncServers(IReadOnlyCollection<long>? serverRowIds = null);
}
