using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;

namespace CineGloss.Infrastructure.Library;

public enum AddFolderOutcome { Added, Restored, AlreadyAdded }

public sealed class LocalFolders(
    ILibraryService library,
    ILibraryRepository repository,
    ILocalGrantStore grants,
    ILocalFileAccess files,
    IClock clock)
{
    public AddFolderOutcome Add(string systemUri, string documentKey, string name)
    {
        var allGrants = grants.List().ToDictionary(g => g.Id);
        var roots = repository.ListRoots();

        foreach (var root in roots)
        {
            if (!LocalFilePath.TryParse(root.Path, out var grantId, out _) ||
                !allGrants.TryGetValue(grantId, out var existing) ||
                string.IsNullOrEmpty(existing.DocumentKey))
            {
                continue;
            }

            if (string.Equals(existing.DocumentKey, documentKey, StringComparison.Ordinal))
            {
                var accessible = !string.IsNullOrEmpty(existing.SystemUri) && files.Exists(root.Path);
                if (accessible)
                {
                    library.AddFolder(root.Path);
                    return AddFolderOutcome.AlreadyAdded;
                }

                grants.Update(existing.Id, systemUri, documentKey, name);
                library.AddFolder(root.Path);
                return AddFolderOutcome.Restored;
            }

            if (LocalDocument.IsInside(existing.DocumentKey, documentKey) &&
                !string.IsNullOrEmpty(existing.SystemUri) &&
                files.Exists(root.Path))
            {
                library.AddFolder(root.Path);
                return AddFolderOutcome.AlreadyAdded;
            }
        }

        if (grants.FindByDocument(LocalGrantKind.Folder, documentKey) is { } previous)
        {
            grants.Update(previous.Id, systemUri, documentKey, name);
            library.AddFolder(LocalFilePath.ForFolder(previous.Id, previous.DisplayName));
            return AddFolderOutcome.Restored;
        }

        var created = grants.Add(LocalGrantKind.Folder, systemUri, documentKey, name, clock.UtcNow);
        library.AddFolder(LocalFilePath.ForFolder(created.Id, name));
        return AddFolderOutcome.Added;
    }

    public bool Repick(long grantId, string systemUri, string documentKey, string name)
    {
        var current = grants.Find(grantId);
        if (current is null)
            return false;

        var allGrants = grants.List().ToDictionary(g => g.Id);
        LibraryRoot? matchingRoot = null;
        foreach (var root in repository.ListRoots())
        {
            if (!LocalFilePath.TryParse(root.Path, out var rootGrantId, out _))
                continue;
            if (rootGrantId == grantId)
            {
                matchingRoot = root;
                continue;
            }
            if (allGrants.TryGetValue(rootGrantId, out var other) &&
                string.Equals(other.DocumentKey, documentKey, StringComparison.Ordinal))
            {
                return false;
            }
        }

        grants.Update(grantId, systemUri, documentKey, name);
        if (matchingRoot is not null)
            library.AddFolder(matchingRoot.Path);
        return true;
    }

    public string? Remove(long rootId)
    {
        var root = repository.ListRoots().FirstOrDefault(r => r.Id == rootId);
        library.RemoveFolder(rootId);
        if (root is null || !LocalFilePath.TryParse(root.Path, out var grantId, out _))
            return null;

        var grant = grants.Find(grantId);
        if (grant is null)
            return null;

        var previousUri = grant.SystemUri;
        grants.Update(grant.Id, null, grant.DocumentKey, grant.DisplayName);
        return previousUri;
    }
}
