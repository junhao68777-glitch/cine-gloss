namespace CineGloss.Core.Abstractions;

public enum LocalGrantKind { Folder, File }

public sealed record LocalGrant(
    long Id,
    LocalGrantKind Kind,
    string? SystemUri,
    string? DocumentKey,
    string DisplayName,
    DateTimeOffset AddedUtc);

public interface ILocalGrantStore
{
    IReadOnlyList<LocalGrant> List();
    LocalGrant? Find(long id);
    LocalGrant? FindByDocument(LocalGrantKind kind, string documentKey);
    LocalGrant Add(LocalGrantKind kind, string? systemUri, string? documentKey, string displayName, DateTimeOffset utc);
    void Update(long id, string? systemUri, string? documentKey, string displayName);
    void Delete(long id);
    IReadOnlyList<LocalGrant> DeleteUnusedFileGrants();
}
