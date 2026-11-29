using CineGloss.Core.Abstractions;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Recent;

public sealed class RecentViewModel(
    IWatchHistoryRepository history,
    Func<string, bool> fileExists,
    TimeZoneInfo timeZone,
    Func<string, string>? translationStatus = null,
    Func<string, string?>? frameImage = null)
{
    public IReadOnlyList<RecentItem> Items { get; private set; } = [];
    public bool IsEmpty => Items.Count == 0;

    public void Reload() => Items = history.List().Select(CreateItem).ToArray();

    public void Delete(string mediaId)
    {
        history.Delete(mediaId);
        Reload();
    }

    public void ClearAll()
    {
        history.Clear();
        Reload();
    }

    private RecentItem CreateItem(WatchHistoryEntry entry)
    {
        var (item, record) = entry;
        var localTime = TimeZoneInfo.ConvertTime(record.LastWatchedUtc, timeZone);
        var translationText = translationStatus?.Invoke(item.Id) ?? "未翻译";
        var detail = FormattableString.Invariant($"看到 {TimeText.Format(record.Position)} · {localTime:yyyy-MM-dd HH:mm} · {translationText}");
        var progress = record.Duration is { Ticks: > 0 } total ? Math.Clamp((double)record.Position.Ticks / total.Ticks, 0, 1) : 0;
        var imagePath = frameImage?.Invoke(item.Id);
        return new(item.Id, item.Path, item.Title, detail, progress, !fileExists(item.Path), translationText, imagePath);
    }
}
