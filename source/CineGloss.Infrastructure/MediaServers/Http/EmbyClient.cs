using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;

namespace CineGloss.Infrastructure.MediaServers.Http;

public sealed class EmbyClient(MediaServerHttp http, MediaBrowserClientOptions options, IAppLog log)
    : MediaBrowserClient(http, options, log)
{
    public override ServerKind Kind => ServerKind.Emby;
    protected override string Prefix => "/emby";
    protected override string AuthName => "X-Emby-Authorization";
    protected override string AuthScheme => "Emby";
    protected override string ViewsRoute(string userId) => $"/Users/{userId}/Views";
    protected override string ItemsRoute(string userId, string libraryId, ServerItemType type, int start, int limit) =>
        FormattableString.Invariant($"/Users/{userId}/Items?ParentId={libraryId}&IncludeItemTypes={type}&Recursive=true&Fields={FieldsQuery}&StartIndex={start}&Limit={limit}&EnableUserData=true&EnableImageTypes=Primary,Backdrop,Logo&ImageTypeLimit=1");
    protected override string ItemRoute(string userId, string itemId) => $"/Users/{userId}/Items/{itemId}?Fields=MediaSources";
    protected override string PlayedRoute(string userId, string itemId) => $"/Users/{userId}/PlayedItems/{itemId}";
}
