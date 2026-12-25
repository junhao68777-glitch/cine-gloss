using CineGloss.Core.Playback;

namespace CineGloss.Core.MediaServers;

public interface IMediaServerRepository
{
    IReadOnlyList<MediaServerInfo> List();
    MediaServerInfo? Find(long id);
    MediaServerInfo Upsert(ServerSession session, DateTimeOffset utc);
    void Remove(long id);
    IReadOnlyList<ServerLibrary> ListLibraries(long serverRowId);
    void SaveLibraries(long serverRowId, IReadOnlyList<ServerLibrary> libraries);
    void SetState(long serverRowId, ServerState state, DateTimeOffset utc);
    ServerSyncApplied ApplySync(long serverRowId, ServerSyncBatch batch, DateTimeOffset utc);
    void SaveTitleImages(long titleId, string? posterFile, string? backdropFile, string? logoFile, string tagsSignature);
    void SaveMediaFrame(string mediaId, string frameFile);
    string? GetTitleImageSignature(long titleId);
    void ApplyRemoteProgress(string mediaId, WatchRecord record);
    DateTimeOffset? GetPushedUtc(string mediaId);
    DateTimeOffset? GetHistoryDeletedUtc(string mediaId);
    void MarkPushed(string mediaId, DateTimeOffset utc);
    void SavePending(PendingProgress pending);
    IReadOnlyList<PendingProgress> ListPending(long serverRowId);
    void DeletePending(string mediaId);
    ServerMediaRef? FindMedia(string path);
    ServerMediaRef? FindMediaById(string mediaId);
}
