namespace CineGloss.Infrastructure.Library;

public interface ILibraryWatcher : IDisposable
{
    event EventHandler? Changed;
    event EventHandler? Overflowed;
}

public sealed class FileSystemLibraryWatcher : ILibraryWatcher
{
    private readonly FileSystemWatcher? watcher;

    public event EventHandler? Changed;
    public event EventHandler? Overflowed;

    public FileSystemLibraryWatcher(string rootPath)
    {
        if (!Directory.Exists(rootPath))
            return;

        try
        {
            watcher = new FileSystemWatcher(rootPath)
            {
                IncludeSubdirectories = true,
                InternalBufferSize = 65536,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size
            };
            watcher.Created += OnFileEvent;
            watcher.Changed += OnFileEvent;
            watcher.Deleted += OnFileEvent;
            watcher.Renamed += OnRenamed;
            watcher.Error += OnError;
            watcher.EnableRaisingEvents = true;
        }
        catch (IOException)
        {
            watcher?.Dispose();
            watcher = null;
        }
        catch (UnauthorizedAccessException)
        {
            watcher?.Dispose();
            watcher = null;
        }
        catch (ArgumentException)
        {
            watcher?.Dispose();
            watcher = null;
        }
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e)
    {
        if (IsRelevantPath(e.FullPath))
            Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnRenamed(object sender, RenamedEventArgs e)
    {
        if (IsRelevantPath(e.OldFullPath) || IsRelevantPath(e.FullPath))
            Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnError(object sender, ErrorEventArgs e) =>
        Overflowed?.Invoke(this, EventArgs.Empty);

    private static bool IsRelevantPath(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return false;
        var extension = Path.GetExtension(path);
        return string.IsNullOrEmpty(extension) || LibraryScanner.IsSupportedVideo(extension) || Directory.Exists(path);
    }

    public void Dispose() => watcher?.Dispose();
}
