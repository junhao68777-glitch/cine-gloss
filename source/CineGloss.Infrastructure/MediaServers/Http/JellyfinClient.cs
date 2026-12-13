using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.MediaServers.Http;

public sealed class JellyfinClient(MediaServerHttp http, MediaBrowserClientOptions options, IAppLog log)
    : MediaBrowserClient(http, options, log)
{
    public override ServerKind Kind => ServerKind.Jellyfin;
    protected override string ViewsRoute(string userId) => $"/UserViews?userId={userId}";
    protected override string ItemsRoute(string userId, string libraryId, ServerItemType type, int start, int limit) =>
        FormattableString.Invariant($"/Items?userId={userId}&parentId={libraryId}&includeItemTypes={type}&recursive=true&fields={FieldsQuery}&startIndex={start}&limit={limit}&enableUserData=true&enableImageTypes=Primary,Backdrop,Logo&imageTypeLimit=1");
    protected override string ItemRoute(string userId, string itemId) => $"/Items/{itemId}?userId={userId}&fields=MediaSources";
    protected override string PlayedRoute(string userId, string itemId) => $"/UserPlayedItems/{itemId}?userId={userId}";
    public override async Task<ServerUserData?> GetUserDataAsync(ServerConnection c, string itemId, CancellationToken ct) =>
        MapUserData(await GetAsync(c, $"/UserItems/{Escape(itemId)}/UserData?userId={Escape(c.UserId)}", "userdata",
            MediaServerJson.Default.UserDataDto, ct).ConfigureAwait(false));
}
