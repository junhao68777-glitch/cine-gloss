using System.Text.Json.Serialization;

namespace CineGloss.Infrastructure.MediaServers.Http;

internal sealed record PublicInfo(string? Id, string? ServerName, string? ProductName, string? Version);
internal sealed record Credentials(string Username, string Pw);
internal sealed record AuthResult(string? AccessToken, ServerUser? User);
internal sealed record ServerUser(string? Id, string? Name);
internal sealed record ItemList(ItemDto[]? Items, int TotalRecordCount);
internal sealed record UserDataDto(long PlaybackPositionTicks, bool Played, DateTimeOffset? LastPlayedDate);
internal sealed record PersonDto(string? Name, string? Type);
internal sealed record SourceDto(string? Id, string? Container, long? Size, StreamDto[]? MediaStreams);
internal sealed record StreamDto(int Index, string? Type, string? Codec, string? Language,
    string? DisplayTitle, string? Title, bool IsExternal, bool IsForced, int? Width, int? Height,
    string? VideoRange, string? VideoRangeType, int? Channels, string? Path);
internal sealed record PlayingBody(string ItemId, string MediaSourceId, long PositionTicks, bool IsPaused,
    string PlayMethod, string PlaySessionId, bool CanSeek);
internal sealed record DiscoveryReply(string? Address, string? Id, string? Name);

internal sealed class ItemDto
{
    public string? Id { get; init; }
    public string? Type { get; init; }
    public string? Name { get; init; }
    public string? CollectionType { get; init; }
    public string? OriginalTitle { get; init; }
    public string? Overview { get; init; }
    public int? ProductionYear { get; init; }
    public DateTimeOffset? PremiereDate { get; init; }
    public double? CommunityRating { get; init; }
    public string[]? Genres { get; init; }
    public string[]? Taglines { get; init; }
    public long? RunTimeTicks { get; init; }
    public Dictionary<string, string>? ProviderIds { get; init; }
    public string? SeriesId { get; init; }
    public string? SeriesName { get; init; }
    public int? ParentIndexNumber { get; init; }
    public int? IndexNumber { get; init; }
    public DateTimeOffset? DateCreated { get; init; }
    public PersonDto[]? People { get; init; }
    public Dictionary<string, string>? ImageTags { get; init; }
    public string[]? BackdropImageTags { get; init; }
    public SourceDto[]? MediaSources { get; init; }
    public UserDataDto? UserData { get; init; }
}

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(PublicInfo))]
[JsonSerializable(typeof(Credentials))]
[JsonSerializable(typeof(AuthResult))]
[JsonSerializable(typeof(ItemList))]
[JsonSerializable(typeof(ItemDto))]
[JsonSerializable(typeof(UserDataDto))]
[JsonSerializable(typeof(PlayingBody))]
[JsonSerializable(typeof(DiscoveryReply))]
internal sealed partial class MediaServerJson : JsonSerializerContext;
