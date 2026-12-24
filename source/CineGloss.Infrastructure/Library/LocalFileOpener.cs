using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;

namespace CineGloss.Infrastructure.Library;

public sealed record LocalFileCandidate(
    string SystemUri,
    string? DocumentKey,
    string FileName,
    long Size,
    DateTimeOffset? LastWriteUtc);

public sealed class LocalFileOpener(
    IMediaItemRepository items,
    ILocalGrantStore grants,
    ILocalFileAccess files,
    IClock clock)
{
    public string Resolve(LocalFileCandidate file)
    {
        var allGrants = grants.List();

        // 1. Inside an accessible folder grant.
        if (!string.IsNullOrEmpty(file.DocumentKey))
        {
            foreach (var grant in allGrants)
            {
                if (grant.Kind != LocalGrantKind.Folder || string.IsNullOrEmpty(grant.SystemUri) ||
                    string.IsNullOrEmpty(grant.DocumentKey))
                {
                    continue;
                }

                var relative = LocalDocument.RelativePath(grant.DocumentKey, file.DocumentKey);
                if (relative is null)
                    continue;

                var folderFilePath = LocalFilePath.Combine(LocalFilePath.ForFolder(grant.Id, grant.DisplayName), relative);
                if (files.Exists(folderFilePath))
                    return folderFilePath;
            }

            // 2. Same document key as an existing single-file grant.
            if (grants.FindByDocument(LocalGrantKind.File, file.DocumentKey) is { } existingFileGrant)
            {
                grants.Update(existingFileGrant.Id, file.SystemUri, file.DocumentKey, existingFileGrant.DisplayName);
                return LocalFilePath.ForFile(existingFileGrant.Id, existingFileGrant.DisplayName);
            }
        }

        // 3. Match by name, size, and second (or unique name+size when time is absent).
        var grantsById = allGrants.ToDictionary(g => g.Id);
        var candidates = items.ListLocal(file.FileName, file.Size);
        IReadOnlyList<MediaItem> matched;
        if (file.LastWriteUtc is { } candidateTime)
        {
            var seconds = candidateTime.ToUnixTimeSeconds();
            matched = candidates.Where(item => item.LastWriteTimeUtc.ToUnixTimeSeconds() == seconds).ToArray();
        }
        else
        {
            matched = candidates.Count == 1 ? candidates : [];
        }

        if (matched.Count > 0)
        {
            MediaItem? inAccessibleFolder = null;
            foreach (var item in matched)
            {
                if (IsInAccessibleFolder(item.Path, grantsById))
                {
                    inAccessibleFolder = item;
                    break;
                }
            }

            if (inAccessibleFolder is not null)
                return inAccessibleFolder.Path;

            var chosen = matched[0];
            if (LocalFilePath.TryParse(chosen.Path, out var existingGrantId, out _) &&
                grantsById.TryGetValue(existingGrantId, out var existingGrant) &&
                existingGrant.Kind == LocalGrantKind.File)
            {
                grants.Update(existingGrant.Id, file.SystemUri, file.DocumentKey ?? existingGrant.DocumentKey, existingGrant.DisplayName);
                return chosen.Path;
            }

            // Original record was in an unreachable folder: move it to a new single-file grant.
            var movedGrant = grants.Add(LocalGrantKind.File, file.SystemUri, file.DocumentKey, file.FileName, clock.UtcNow);
            var movedPath = LocalFilePath.ForFile(movedGrant.Id, file.FileName);
            items.MoveTo(chosen.Id, movedPath);
            return movedPath;
        }

        // 4. New single-file grant.
        var created = grants.Add(LocalGrantKind.File, file.SystemUri, file.DocumentKey, file.FileName, clock.UtcNow);
        return LocalFilePath.ForFile(created.Id, file.FileName);
    }

    public bool Repick(string path, LocalFileCandidate file)
    {
        var item = items.FindByPath(path);
        if (item is null || item.Size != file.Size)
            return false;

        if (LocalFilePath.TryParse(path, out var grantId, out _) &&
            grants.Find(grantId) is { Kind: LocalGrantKind.File } existing)
        {
            grants.Update(existing.Id, file.SystemUri, file.DocumentKey ?? existing.DocumentKey, existing.DisplayName);
            return true;
        }

        var created = grants.Add(LocalGrantKind.File, file.SystemUri, file.DocumentKey, file.FileName, clock.UtcNow);
        items.MoveTo(item.Id, LocalFilePath.ForFile(created.Id, file.FileName));
        return true;
    }

    private bool IsInAccessibleFolder(string path, Dictionary<long, LocalGrant> grantsById) =>
        LocalFilePath.TryParse(path, out var grantId, out _) &&
        grantsById.TryGetValue(grantId, out var grant) &&
        grant.Kind == LocalGrantKind.Folder &&
        !string.IsNullOrEmpty(grant.SystemUri) &&
        files.Exists(path);
}
