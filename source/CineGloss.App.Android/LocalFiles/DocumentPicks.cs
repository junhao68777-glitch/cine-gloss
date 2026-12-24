using Android.App;
using Android.Content;
using Android.Database;
using Android.Provider;
using CineGloss.Core.Library;
using CineGloss.Infrastructure.Library;
using Uri = Android.Net.Uri;

namespace CineGloss.App.Android.LocalFiles;

internal sealed record PickedFolder(string SystemUri, string DocumentKey, string DisplayName);

internal static class DocumentPicks
{
    public const int OpenVideo = 4210;
    public const int AddFolder = 4211;
    public const int RepickFolder = 4212;
    public const int AddSubtitle = 4213;
    public const int RepickFile = 4214;

    private static readonly string[] FileProjection =
    [
        DocumentsContract.Document.ColumnDocumentId,
        DocumentsContract.Document.ColumnDisplayName,
        DocumentsContract.Document.ColumnSize,
        DocumentsContract.Document.ColumnLastModified
    ];

    public static bool PickVideo(Activity activity, int requestCode = OpenVideo)
    {
        using var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("video/*");
        intent.PutExtra(Intent.ExtraLocalOnly, true);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantPersistableUriPermission);
        return TryLaunch(activity, intent, requestCode);
    }

    public static bool PickFolder(Activity activity, int requestCode = AddFolder)
    {
        using var intent = new Intent(Intent.ActionOpenDocumentTree);
        intent.PutExtra(Intent.ExtraLocalOnly, true);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantPersistableUriPermission);
        return TryLaunch(activity, intent, requestCode);
    }

    public static bool PickSubtitle(Activity activity, int requestCode = AddSubtitle)
    {
        using var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        intent.PutExtra(Intent.ExtraLocalOnly, true);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission);
        return TryLaunch(activity, intent, requestCode);
    }

    public static bool TryTakePersistablePermission(Context context, Uri uri)
    {
        try
        {
            context.ContentResolver?.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission);
            return true;
        }
        catch (Java.Lang.Exception)
        {
            return false;
        }
    }

    public static void TryReleasePersistablePermission(Context context, string? systemUri)
    {
        if (string.IsNullOrEmpty(systemUri))
            return;
        try
        {
            var uri = Uri.Parse(systemUri);
            if (uri is not null)
                context.ContentResolver?.ReleasePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission);
        }
        catch (Java.Lang.Exception)
        {
            // Ignore when the URI was not persisted or already revoked.
        }
    }

    public static LocalFileCandidate? ReadFile(Context context, Uri uri)
    {
        try
        {
            using var cursor = context.ContentResolver?.Query(uri, FileProjection, null, null, null);
            string? docId = null;
            string? displayName = null;
            long size = -1;
            long lastModMs = 0;

            if (cursor is not null && cursor.MoveToFirst())
            {
                docId = ReadString(cursor, cursor.GetColumnIndex(DocumentsContract.Document.ColumnDocumentId));
                displayName = ReadString(cursor, cursor.GetColumnIndex(DocumentsContract.Document.ColumnDisplayName));
                size = ReadLong(cursor, cursor.GetColumnIndex(DocumentsContract.Document.ColumnSize), -1);
                lastModMs = ReadLong(cursor, cursor.GetColumnIndex(DocumentsContract.Document.ColumnLastModified), 0);
            }

            if (string.IsNullOrEmpty(displayName))
                displayName = uri.LastPathSegment;
            if (string.IsNullOrEmpty(displayName))
                return null;

            string? docKey = null;
            if (DocumentsContract.IsDocumentUri(context, uri) && !string.IsNullOrEmpty(uri.Authority))
            {
                var id = docId ?? DocumentsContract.GetDocumentId(uri);
                if (!string.IsNullOrEmpty(id))
                    docKey = LocalDocument.Key(uri.Authority, id);
            }

            if (size < 0)
            {
                using var pfd = context.ContentResolver?.OpenFileDescriptor(uri, "r");
                if (pfd is not null && pfd.StatSize >= 0)
                    size = pfd.StatSize;
            }
            if (size < 0)
                return null;

            DateTimeOffset? lastWrite = lastModMs > 0
                ? DateTimeOffset.FromUnixTimeMilliseconds(lastModMs)
                : null;

            return new LocalFileCandidate(uri.ToString()!, docKey, displayName, size, lastWrite);
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
    }

    public static PickedFolder? ReadFolder(Context context, Uri treeUri)
    {
        try
        {
            var authority = treeUri.Authority;
            var rootDocId = DocumentsContract.GetTreeDocumentId(treeUri);
            if (string.IsNullOrEmpty(authority) || string.IsNullOrEmpty(rootDocId))
                return null;

            var docUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, rootDocId);
            string? displayName = null;
            if (docUri is not null)
            {
                using var cursor = context.ContentResolver?.Query(docUri,
                    [DocumentsContract.Document.ColumnDisplayName], null, null, null);
                if (cursor is not null && cursor.MoveToFirst())
                    displayName = ReadString(cursor, 0);
            }

            if (string.IsNullOrEmpty(displayName))
            {
                var sep = rootDocId.LastIndexOfAny(['/', ':']);
                displayName = sep >= 0 && sep < rootDocId.Length - 1 ? rootDocId[(sep + 1)..] : rootDocId;
            }

            return new PickedFolder(treeUri.ToString()!, LocalDocument.Key(authority, rootDocId), displayName);
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
    }

    private static bool TryLaunch(Activity activity, Intent intent, int requestCode)
    {
        try
        {
#pragma warning disable CS0618
            activity.StartActivityForResult(intent, requestCode);
#pragma warning restore CS0618
            return true;
        }
        catch (ActivityNotFoundException)
        {
            return false;
        }
        catch (Java.Lang.Exception)
        {
            return false;
        }
    }

    private static string? ReadString(ICursor cursor, int index) =>
        index < 0 || cursor.IsNull(index) ? null : cursor.GetString(index);

    private static long ReadLong(ICursor cursor, int index, long fallback) =>
        index < 0 || cursor.IsNull(index) ? fallback : cursor.GetLong(index);
}
