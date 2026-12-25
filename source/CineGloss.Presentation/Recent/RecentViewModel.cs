using CineGloss.Core.Abstractions;
using CineGloss.Core.MediaServers;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Recent;

public sealed class RecentViewModel(
    IWatchHistoryRepository history,
    IMediaAvailability availability,
    TimeZoneInfo timeZone,
    Func<string, string>? translationStatus = null,
    Func<string, string?>? frameImage = null,
    MediaServerStates? states = null,
    IClock? clock = null)
{
    public IReadOnlyList<RecentItem> Items { get; private set; } = [];
    public bool IsEmpty => Items.Count == 0;

    public void Reload() => Items = history.List().Select(CreateItem).ToArray();

    public void Delete(string mediaId)
    {
        history.Delete(mediaId, Now);
        Reload();
    }

    public void ClearAll()
    {
        history.Clear(Now);
        Reload();
    }

    public string ClearText(string deviceName)
    {
        const string text = "所有观看记录和播放位置都会被删除，翻译缓存不受影响";
        return states is { All.Count: > 0 } ? $"{text}。只删除{deviceName}上的记录，服务器上的进度不变。" : text;
    }

    private DateTimeOffset Now => clock?.UtcNow ?? DateTimeOffset.UtcNow;

    private RecentItem CreateItem(WatchHistoryEntry entry)
    {
        var (item, record) = entry;
        var localTime = TimeZoneInfo.ConvertTime(record.LastWatchedUtc, timeZone);
        var translationText = translationStatus?.Invoke(item.Id) ?? "未翻译";
        var available = availability.Check(item.Path);
        var server = item.ServerId is { } id ? states?.Find(id)?.Name ?? available.ServerName : null;
        var date = server is not null && clock is not null
            ? RelativeTimeText.Format(localTime, TimeZoneInfo.ConvertTime(clock.UtcNow, timeZone))
            : FormattableString.Invariant($"{localTime:yyyy-MM-dd HH:mm}");
        var detail = $"看到 {TimeText.Format(record.Position)} · {date} · {translationText}";
        if (entry.FromOtherDevice) detail += " · 在其他设备上观看";
        var progress = record.Duration is { Ticks: > 0 } total ? Math.Clamp((double)record.Position.Ticks / total.Ticks, 0, 1) : 0;
        var imagePath = frameImage?.Invoke(item.Id);
        return new(item.Id, item.Path, item.Title, detail, progress, available.Kind == AvailabilityKind.MissingFile, translationText, imagePath)
        {
            ServerName = server,
            IsOffline = available.Kind is AvailabilityKind.ServerOffline or AvailabilityKind.ServerExpired
        };
    }
}
