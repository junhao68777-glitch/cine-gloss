using CineGloss.Core.Library;

namespace CineGloss.Core.MediaServers;

public enum ServerKind { Jellyfin, Emby }
public enum ServerState { Online, Offline, Expired }
public enum ServerItemType { Movie, Series, Episode }

public sealed record MediaServerInfo(long Id, ServerKind Kind, string ServerId, string Name, string Address,
    string UserId, string UserName, DateTimeOffset AddedUtc)
{
    public DateTimeOffset? LastSyncUtc { get; init; }
    public ServerState State { get; init; } = ServerState.Online;
    public DateTimeOffset? StateUtc { get; init; }
    public int ItemCount { get; init; }
    public int SelectedLibraryCount { get; init; }
}

public sealed record ServerLibrary(string Id, string Name, MediaKind Kind, int ItemCount, bool IsSelected);
public sealed record ServerEndpoint(ServerKind Kind, string Address, string ServerId, string Name, string Version);
public sealed record DiscoveredServer(ServerKind Kind, string ServerId, string Name, string Address);
public sealed record ServerConnection(ServerKind Kind, string Address, string UserId, string AccessToken)
{
    public override string ToString() => nameof(ServerConnection);
}

public sealed record ServerSession(ServerEndpoint Endpoint, string UserId, string UserName, string AccessToken)
{
    public override string ToString() => nameof(ServerSession);
}

public sealed record ServerMediaStream(int Index, string Type, string? Codec, string? Language, string? Title,
    bool IsExternal, bool IsForced, int? Width, int? Height, string? VideoRange, string? VideoRangeType,
    int? Channels, string? Path);
public sealed record ServerMediaSource(string Id, string? Container, long? Size, IReadOnlyList<ServerMediaStream> Streams);
public sealed record ServerUserData(long PlaybackPositionTicks, bool Played, DateTimeOffset? LastPlayedDate);
public sealed record ServerImageTags(string? Primary, string? Backdrop, string? Logo)
{
    public string? Thumb { get; init; }
}

public sealed record ServerItem(string Id, ServerItemType Type, string Name)
{
    public string? OriginalTitle { get; init; }
    public string? Overview { get; init; }
    public int? ProductionYear { get; init; }
    public DateTimeOffset? PremiereDate { get; init; }
    public double? CommunityRating { get; init; }
    public IReadOnlyList<string> Genres { get; init; } = [];
    public string? Tagline { get; init; }
    public long? RunTimeTicks { get; init; }
    public int? TmdbId { get; init; }
    public string? SeriesId { get; init; }
    public string? SeriesName { get; init; }
    public int? SeasonNumber { get; init; }
    public int? EpisodeNumber { get; init; }
    public DateTimeOffset? DateCreated { get; init; }
    public IReadOnlyList<string> Cast { get; init; } = [];
    public ServerImageTags Images { get; init; } = new(null, null, null);
    public ServerMediaSource? MediaSource { get; init; }
    public ServerUserData? UserData { get; init; }
}

public sealed record ServerItemQuery(string LibraryId, ServerItemType Type, int StartIndex, int Limit);
public sealed record ServerItemPage(IReadOnlyList<ServerItem> Items, int TotalCount);

public enum PlaybackEvent { Started, Progress, Stopped }
public sealed record PlaybackReport(PlaybackEvent Event, string ItemId, string MediaSourceId, long PositionTicks,
    bool IsPaused, string PlaySessionId);

public enum MediaServerError { Unreachable, NotMediaServer, TooOld, BadCredentials, Unauthorized, Failed, LockedOut }
public sealed class MediaServerException(MediaServerError error, string? detail = null)
    : Exception(detail ?? error.ToString())
{
    public MediaServerError Error { get; } = error;
}

public sealed record ServerStatus(long Id, string ServerId, string Name, ServerKind Kind, ServerState State);

public sealed record ServerTitleWrite(ServerItem Item, MediaKind Kind);
public sealed record ServerMediaWrite(ServerItem Item, string? SeriesItemId, string LibraryId);
public sealed record ServerSyncBatch(IReadOnlyList<ServerTitleWrite> Titles, IReadOnlyList<ServerMediaWrite> Media);
public sealed record ServerTitleImages(long TitleId, string ItemId, ServerImageTags Tags);
public sealed record ServerFrameImage(string MediaId, string ItemId, string ImageType, string Tag);
public sealed record RemoteProgress(string MediaId, ServerUserData UserData, TimeSpan? Duration);
public sealed record ServerSyncApplied(int Added, int Updated, int Missing,
    IReadOnlyList<ServerTitleImages> ImagesToFetch, IReadOnlyList<RemoteProgress> Progress, IReadOnlyList<ServerFrameImage> FramesToFetch);
public sealed record PendingProgress(string MediaId, string ItemId, string MediaSourceId, TimeSpan Position,
    bool Completed, DateTimeOffset RecordedUtc);
public sealed record ServerMediaRef(string MediaId, long ServerRowId, string ItemId, string MediaSourceId,
    string? Container, long Size, DateTimeOffset Created);
