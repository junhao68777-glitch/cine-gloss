using System.Collections.Concurrent;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.LocalFiles;

internal sealed class LocalGrantStates(
    ILocalGrantStore grants,
    SafLocalFileAccess files,
    IUiDispatcher dispatcher)
{
    private readonly ConcurrentDictionary<long, bool> accessibleGrants = new();
    private readonly ConcurrentDictionary<string, bool> missingFiles = new(StringComparer.OrdinalIgnoreCase);

    public event EventHandler? Changed;

    public bool IsGrantAccessible(long grantId)
    {
        var grant = grants.Find(grantId);
        if (grant is null || string.IsNullOrEmpty(grant.SystemUri))
            return false;
        return !accessibleGrants.TryGetValue(grantId, out var ok) || ok;
    }

    public AvailabilityKind Check(string path)
    {
        if (!LocalFilePath.TryParse(path, out var grantId, out _))
            return File.Exists(path) ? AvailabilityKind.Available : AvailabilityKind.MissingFile;

        var grant = grants.Find(grantId);
        if (grant is null)
            return AvailabilityKind.MissingFile;

        if (string.IsNullOrEmpty(grant.SystemUri))
            return grant.Kind == LocalGrantKind.Folder ? AvailabilityKind.FolderUnavailable : AvailabilityKind.NeedsRepick;

        if (accessibleGrants.TryGetValue(grantId, out var ok) && !ok)
            return grant.Kind == LocalGrantKind.Folder ? AvailabilityKind.FolderUnavailable : AvailabilityKind.NeedsRepick;

        if (missingFiles.TryGetValue(path, out var missing) && missing)
            return AvailabilityKind.MissingFile;

        return AvailabilityKind.Available;
    }

    public Task RefreshAsync() => Task.Run(() =>
    {
        var changed = false;
        var all = grants.List();
        var activeIds = new HashSet<long>();
        foreach (var grant in all)
        {
            activeIds.Add(grant.Id);
            var ok = !string.IsNullOrEmpty(grant.SystemUri) && (grant.Kind == LocalGrantKind.Folder
                ? files.IsFolderAccessible(grant)
                : files.Exists(LocalFilePath.ForFile(grant.Id, grant.DisplayName)));
            if (!accessibleGrants.TryGetValue(grant.Id, out var previous) || previous != ok)
            {
                accessibleGrants[grant.Id] = ok;
                changed = true;
            }
        }

        foreach (var id in accessibleGrants.Keys)
        {
            if (!activeIds.Contains(id) && accessibleGrants.TryRemove(id, out _))
                changed = true;
        }

        missingFiles.Clear();
        if (changed)
            NotifyChanged();
    });

    public Task<AvailabilityKind> VerifyAsync(string path) => Task.Run(() =>
    {
        if (!LocalFilePath.TryParse(path, out var grantId, out _))
            return File.Exists(path) ? AvailabilityKind.Available : AvailabilityKind.MissingFile;

        var grant = grants.Find(grantId);
        if (grant is null)
            return AvailabilityKind.MissingFile;

        if (string.IsNullOrEmpty(grant.SystemUri))
        {
            SetGrantAccessible(grantId, false);
            return grant.Kind == LocalGrantKind.Folder ? AvailabilityKind.FolderUnavailable : AvailabilityKind.NeedsRepick;
        }

        if (grant.Kind == LocalGrantKind.Folder)
        {
            var folderOk = files.IsFolderAccessible(grant);
            SetGrantAccessible(grantId, folderOk);
            if (!folderOk)
                return AvailabilityKind.FolderUnavailable;

            var exists = files.Exists(path);
            SetFileMissing(path, !exists);
            return exists ? AvailabilityKind.Available : AvailabilityKind.MissingFile;
        }

        var fileOk = files.Exists(path);
        SetGrantAccessible(grantId, fileOk);
        return fileOk ? AvailabilityKind.Available : AvailabilityKind.NeedsRepick;
    });

    private void SetGrantAccessible(long grantId, bool ok)
    {
        if (!accessibleGrants.TryGetValue(grantId, out var previous) || previous != ok)
        {
            accessibleGrants[grantId] = ok;
            NotifyChanged();
        }
    }

    private void SetFileMissing(string path, bool missing)
    {
        if (!missingFiles.TryGetValue(path, out var previous) || previous != missing)
        {
            missingFiles[path] = missing;
            NotifyChanged();
        }
    }

    private void NotifyChanged() => dispatcher.Post(() => Changed?.Invoke(this, EventArgs.Empty));
}
