using Android.Content;
using Android.Database;
using Android.Provider;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Infrastructure.Library;
using Microsoft.Win32.SafeHandles;
using Uri = Android.Net.Uri;

namespace CineGloss.App.Android.LocalFiles;

internal sealed class SafLocalFileAccess(Context context, ILocalGrantStore grants) : ILocalFileAccess
{
    public const string ExternalStorageAuthority = "com.android.externalstorage.documents";

    private static readonly string[] Projection =
    [
        DocumentsContract.Document.ColumnDocumentId,
        DocumentsContract.Document.ColumnDisplayName,
        DocumentsContract.Document.ColumnMimeType,
        DocumentsContract.Document.ColumnSize,
        DocumentsContract.Document.ColumnLastModified
    ];

    public IReadOnlyList<MediaFileInfo>? ListVideos(string rootPath, IProgress<int>? checkedFiles, CancellationToken ct)
    {
        if (!LocalFilePath.TryParse(rootPath, out var grantId, out _))
            return null;

        var grant = grants.Find(grantId);
        if (grant is null || grant.Kind != LocalGrantKind.Folder || string.IsNullOrEmpty(grant.SystemUri))
            return null;

        var treeUri = Uri.Parse(grant.SystemUri);
        var authority = treeUri?.Authority;
        if (treeUri is null || string.IsNullOrEmpty(authority))
            return null;

        string? rootDocId;
        try
        {
            rootDocId = DocumentsContract.GetTreeDocumentId(treeUri);
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
        if (string.IsNullOrEmpty(rootDocId))
            return null;

        var otherFolderKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var other in grants.List())
        {
            if (other.Id != grantId && other.Kind == LocalGrantKind.Folder &&
                !string.IsNullOrEmpty(other.SystemUri) && !string.IsNullOrEmpty(other.DocumentKey))
            {
                otherFolderKeys.Add(other.DocumentKey);
            }
        }

        var results = new List<MediaFileInfo>();
        var pending = new Queue<(string DocId, string RelDir)>();
        pending.Enqueue((rootDocId, string.Empty));
        var count = 0;

        while (pending.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var (parentDocId, relDir) = pending.Dequeue();
            var childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, parentDocId);
            if (childrenUri is null)
                return null;

            ICursor? cursor;
            try
            {
                cursor = context.ContentResolver?.Query(childrenUri, Projection, null, null, null);
            }
            catch (Java.Lang.Exception)
            {
                return null;
            }
            if (cursor is null)
                return null;

            using (cursor)
            {
                while (cursor.MoveToNext())
                {
                    ct.ThrowIfCancellationRequested();
                    var docId = ReadString(cursor, 0);
                    var displayName = ReadString(cursor, 1);
                    var mimeType = ReadString(cursor, 2);
                    if (string.IsNullOrEmpty(docId) || string.IsNullOrEmpty(displayName) || displayName.StartsWith('.'))
                        continue;

                    var relPath = relDir.Length == 0 ? displayName : $"{relDir}/{displayName}";
                    var docKey = LocalDocument.Key(authority, docId);

                    if (string.Equals(mimeType, DocumentsContract.Document.MimeTypeDir, StringComparison.Ordinal))
                    {
                        if (!otherFolderKeys.Contains(docKey))
                            pending.Enqueue((docId, relPath));
                        continue;
                    }

                    if (++count % 100 == 0)
                        checkedFiles?.Report(count);

                    if (!LibraryScanner.IsSupportedVideo(Path.GetExtension(displayName)))
                        continue;

                    var size = ReadLong(cursor, 3);
                    var lastModMs = ReadLong(cursor, 4);
                    var lastWrite = lastModMs > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(lastModMs) : DateTimeOffset.UnixEpoch;
                    results.Add(new MediaFileInfo(LocalFilePath.Combine(rootPath, relPath), size, lastWrite)
                    {
                        DocumentKey = docKey
                    });
                }
            }
        }

        if (count == 0 || count % 100 != 0)
            checkedFiles?.Report(count);
        return results;
    }

    public bool Exists(string path)
    {
        if (LocalFilePath.TryParse(path, out var grantId, out var name) && !name.Contains('/'))
        {
            var grant = grants.Find(grantId);
            if (grant is { Kind: LocalGrantKind.Folder })
                return IsFolderAccessible(grant);
            // A file manager's provider still answers queries after the file was moved or deleted.
            if (grant is { Kind: LocalGrantKind.File })
                return Find(path) is not null && CanOpen(path);
        }
        return Find(path) is not null;
    }

    private bool CanOpen(string path)
    {
        try
        {
            using var stream = OpenRead(path);
            return true;
        }
        catch (Exception exception) when (exception is Java.Lang.Exception or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public MediaFileInfo? Find(string path)
    {
        var uri = ResolveUri(path);
        if (uri is null)
            return null;

        try
        {
            using var cursor = context.ContentResolver?.Query(uri, Projection, null, null, null);
            if (cursor is null || !cursor.MoveToFirst())
                return null;

            // Providers outside the storage framework may return only some of the requested columns.
            var docId = ReadString(cursor, DocumentsContract.Document.ColumnDocumentId);
            var mimeType = ReadString(cursor, DocumentsContract.Document.ColumnMimeType);
            if (string.Equals(mimeType, DocumentsContract.Document.MimeTypeDir, StringComparison.Ordinal))
                return null;

            var size = ReadLong(cursor, DocumentsContract.Document.ColumnSize) ?? ReadOpenedSize(uri);
            var lastModMs = ReadLong(cursor, DocumentsContract.Document.ColumnLastModified) ?? 0L;
            var lastWrite = lastModMs > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(lastModMs) : DateTimeOffset.UnixEpoch;
            var docKey = !string.IsNullOrEmpty(uri.Authority) && !string.IsNullOrEmpty(docId)
                ? LocalDocument.Key(uri.Authority, docId)
                : null;
            return new MediaFileInfo(path, size, lastWrite) { DocumentKey = docKey };
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
    }

    public Stream OpenRead(string path)
    {
        var uri = ResolveUri(path) ?? throw new FileNotFoundException("Local document could not be resolved.");
        var pfd = context.ContentResolver?.OpenFileDescriptor(uri, "r")
            ?? throw new FileNotFoundException("Local document could not be opened.");
        try
        {
            var fd = pfd.DetachFd();
            var handle = new SafeFileHandle((nint)fd, ownsHandle: true);
            try
            {
                return new FileStream(handle, FileAccess.Read, bufferSize: 4096, isAsync: false);
            }
            catch
            {
                handle.Dispose();
                throw;
            }
        }
        finally
        {
            pfd.Dispose();
        }
    }

    public IReadOnlyList<LocalSiblingFile> ListSubtitles(string videoPath)
    {
        if (!LocalFilePath.TryParse(videoPath, out var grantId, out var name))
            return [];

        var grant = grants.Find(grantId);
        if (grant is null || grant.Kind != LocalGrantKind.Folder || string.IsNullOrEmpty(grant.SystemUri))
            return [];

        var firstSlash = name.IndexOf('/');
        if (firstSlash <= 0)
            return [];

        var folderRoot = LocalFilePath.ForFolder(grantId, name[..firstSlash]);
        var lastSlash = name.LastIndexOf('/');
        var parentRel = lastSlash > firstSlash ? name[(firstSlash + 1)..lastSlash] : string.Empty;

        var treeUri = Uri.Parse(grant.SystemUri);
        if (treeUri is null)
            return [];

        var parentDocId = ResolveDirectoryDocId(treeUri, parentRel);
        if (string.IsNullOrEmpty(parentDocId))
            return [];

        var childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, parentDocId);
        if (childrenUri is null)
            return [];

        var siblings = new List<LocalSiblingFile>();
        try
        {
            using var cursor = context.ContentResolver?.Query(childrenUri, Projection, null, null, null);
            if (cursor is null)
                return [];

            while (cursor.MoveToNext())
            {
                var displayName = ReadString(cursor, 1);
                var mimeType = ReadString(cursor, 2);
                if (string.IsNullOrEmpty(displayName) || displayName.StartsWith('.') ||
                    string.Equals(mimeType, DocumentsContract.Document.MimeTypeDir, StringComparison.Ordinal))
                {
                    continue;
                }

                var ext = Path.GetExtension(displayName);
                if (!ext.Equals(".srt", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".ass", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var childRel = parentRel.Length == 0 ? displayName : $"{parentRel}/{displayName}";
                siblings.Add(new LocalSiblingFile(displayName, LocalFilePath.Combine(folderRoot, childRel)));
            }
        }
        catch (Java.Lang.Exception)
        {
            return [];
        }

        return siblings;
    }

    public Uri? ResolveUri(string path)
    {
        if (!LocalFilePath.TryParse(path, out var grantId, out var name))
            return null;

        var grant = grants.Find(grantId);
        if (grant is null || string.IsNullOrEmpty(grant.SystemUri))
            return null;

        var baseUri = Uri.Parse(grant.SystemUri);
        if (baseUri is null)
            return null;

        if (grant.Kind == LocalGrantKind.File)
            return baseUri;

        var slash = name.IndexOf('/');
        var relPath = slash < 0 ? string.Empty : name[(slash + 1)..];
        var docId = ResolveDocumentId(baseUri, relPath);
        if (string.IsNullOrEmpty(docId))
            return null;

        try
        {
            return DocumentsContract.BuildDocumentUriUsingTree(baseUri, docId);
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
    }

    public bool IsFolderAccessible(LocalGrant grant)
    {
        if (grant.Kind != LocalGrantKind.Folder || string.IsNullOrEmpty(grant.SystemUri))
            return false;

        var treeUri = Uri.Parse(grant.SystemUri);
        if (treeUri is null)
            return false;

        try
        {
            var rootDocId = DocumentsContract.GetTreeDocumentId(treeUri);
            if (string.IsNullOrEmpty(rootDocId))
                return false;
            var docUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, rootDocId);
            if (docUri is null)
                return false;
            using var cursor = context.ContentResolver?.Query(docUri, [DocumentsContract.Document.ColumnDocumentId], null, null, null);
            return cursor is not null && cursor.MoveToFirst();
        }
        catch (Java.Lang.Exception)
        {
            return false;
        }
    }

    private string? ResolveDirectoryDocId(Uri treeUri, string relDir) =>
        ResolveDocumentId(treeUri, relDir);

    private string? ResolveDocumentId(Uri treeUri, string relPath)
    {
        string? rootDocId;
        try
        {
            rootDocId = DocumentsContract.GetTreeDocumentId(treeUri);
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
        if (string.IsNullOrEmpty(rootDocId))
            return null;
        if (string.IsNullOrEmpty(relPath))
            return rootDocId;

        if (string.Equals(treeUri.Authority, ExternalStorageAuthority, StringComparison.Ordinal))
            return CombineExternalDocId(rootDocId, relPath);

        var currentDocId = rootDocId;
        foreach (var segment in relPath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var childDocId = FindChildDocId(treeUri, currentDocId, segment);
            if (string.IsNullOrEmpty(childDocId))
                return null;
            currentDocId = childDocId;
        }
        return currentDocId;
    }

    private string? FindChildDocId(Uri treeUri, string parentDocId, string name)
    {
        var childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, parentDocId);
        if (childrenUri is null)
            return null;

        try
        {
            using var cursor = context.ContentResolver?.Query(childrenUri,
                [DocumentsContract.Document.ColumnDocumentId, DocumentsContract.Document.ColumnDisplayName], null, null, null);
            if (cursor is null)
                return null;

            while (cursor.MoveToNext())
            {
                var displayName = ReadString(cursor, 1);
                if (string.Equals(displayName, name, StringComparison.Ordinal))
                    return ReadString(cursor, 0);
            }
            return null;
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
    }

    private static string CombineExternalDocId(string rootDocId, string relPath) =>
        rootDocId.EndsWith(':') || rootDocId.EndsWith('/')
            ? rootDocId + relPath
            : $"{rootDocId}/{relPath}";

    private long ReadOpenedSize(Uri uri)
    {
        using var pfd = context.ContentResolver?.OpenFileDescriptor(uri, "r");
        return pfd is { StatSize: > 0 } ? pfd.StatSize : 0L;
    }

    private static string? ReadString(ICursor cursor, string column)
    {
        var index = cursor.GetColumnIndex(column);
        return index < 0 ? null : ReadString(cursor, index);
    }

    private static long? ReadLong(ICursor cursor, string column)
    {
        var index = cursor.GetColumnIndex(column);
        return index < 0 || cursor.IsNull(index) ? null : cursor.GetLong(index);
    }

    private static string? ReadString(ICursor cursor, int index) =>
        cursor.IsNull(index) ? null : cursor.GetString(index);

    private static long ReadLong(ICursor cursor, int index) =>
        cursor.IsNull(index) ? 0L : cursor.GetLong(index);
}
