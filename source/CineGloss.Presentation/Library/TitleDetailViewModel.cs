using System.Globalization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.Playback;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Text;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Library;

public sealed class TitleDetailViewModel(
    long titleId,
    ILibraryRepository library,
    IWatchHistoryRepository history,
    LibraryImages images,
    Func<string, VideoTranslationStatus> statusOf) : ObservableObject
{
    private bool exists;
    private string title = string.Empty;
    private string infoLine = string.Empty;
    private string? overview;
    private string? posterPath;
    private string primaryLabel = string.Empty;
    private PlayAction? primary;
    private PlayAction? fromStart;

    public bool Exists { get => exists; private set => SetProperty(ref exists, value); }
    public string Title { get => title; private set => SetProperty(ref title, value); }
    public string InfoLine { get => infoLine; private set => SetProperty(ref infoLine, value); }
    public string? Overview { get => overview; private set => SetProperty(ref overview, value); }
    public string? PosterPath { get => posterPath; private set => SetProperty(ref posterPath, value); }
    public string PrimaryLabel { get => primaryLabel; private set => SetProperty(ref primaryLabel, value); }
    public PlayAction? Primary { get => primary; private set => SetProperty(ref primary, value); }
    public PlayAction? FromStart { get => fromStart; private set => SetProperty(ref fromStart, value); }

    public void Reload()
    {
        var detail = library.GetTitle(titleId);
        if (detail is null || detail.Files.Count == 0)
        {
            Exists = false;
            Title = string.Empty;
            InfoLine = string.Empty;
            Overview = null;
            PosterPath = null;
            PrimaryLabel = string.Empty;
            Primary = null;
            FromStart = null;
            return;
        }

        Exists = true;
        Title = detail.Summary.Title;
        Overview = detail.Overview;
        PosterPath = images.Poster(detail.Summary);

        var (target, watch) = SelectPlayTarget(detail);
        BuildPlayActions(detail.Summary.Kind, target, watch);
        InfoLine = BuildInfoLine(detail, target);
    }

    private (LibraryFileEntry File, WatchRecord? Watch) SelectPlayTarget(LibraryTitleDetail detail)
    {
        LibraryFileEntry? latestFile = null;
        WatchRecord? latestWatch = null;

        foreach (var file in detail.Files)
        {
            var record = history.Find(file.MediaId);
            if (record is null)
                continue;
            if (latestWatch is null || record.LastWatchedUtc > latestWatch.LastWatchedUtc)
            {
                latestWatch = record;
                latestFile = file;
            }
        }

        return latestFile is not null ? (latestFile, latestWatch) : (detail.Files[0], null);
    }

    private void BuildPlayActions(MediaKind kind, LibraryFileEntry target, WatchRecord? watch)
    {
        var episodePrefix = kind == MediaKind.Tv && target.Season is { } s && target.Episode is { } e
            ? FormattableString.Invariant($" 第 {s} 季 第 {e} 集")
            : string.Empty;

        if (watch is { IsCompleted: false, Position.Ticks: > 0 })
        {
            PrimaryLabel = $"继续播放{episodePrefix} {TimeText.Format(watch.Position)}";
            Primary = new PlayAction(target.MediaId, target.Path, FromStart: false);
            FromStart = new PlayAction(target.MediaId, target.Path, FromStart: true);
        }
        else
        {
            PrimaryLabel = $"播放{episodePrefix}";
            Primary = new PlayAction(target.MediaId, target.Path, FromStart: true);
            FromStart = null;
        }
    }

    private string BuildInfoLine(LibraryTitleDetail detail, LibraryFileEntry target)
    {
        var parts = new List<string>();
        if (detail.Summary.Rating is { } rating)
            parts.Add(rating.ToString("0.0", CultureInfo.InvariantCulture));

        var year = ResolveYear(detail.Summary);
        if (year is not null)
            parts.Add(year.Value.ToString(CultureInfo.InvariantCulture));

        if (detail.Genres.Count > 0)
            parts.Add(string.Join("／", detail.Genres));

        if (detail.Summary.Kind == MediaKind.Tv)
        {
            var seasonCount = detail.SeasonCount ?? detail.Summary.Seasons.Count;
            if (seasonCount > 0)
                parts.Add(FormattableString.Invariant($"共 {seasonCount} 季"));
        }
        else if (detail.RuntimeMinutes is { } minutes && minutes > 0)
        {
            parts.Add(FormatDuration(minutes));
        }

        var statusText = TranslationText.VideoStatus(statusOf(target.MediaId));
        parts.Add(statusText);

        return string.Join(" · ", parts);
    }

    internal static string FormatDuration(int minutes)
    {
        if (minutes < 60)
            return FormattableString.Invariant($"{minutes} 分");
        var hours = minutes / 60;
        var rem = minutes % 60;
        return rem == 0
            ? FormattableString.Invariant($"{hours} 小时")
            : FormattableString.Invariant($"{hours} 小时 {rem} 分");
    }

    private static int? ResolveYear(LibraryTitleSummary summary)
    {
        if (summary.Year is { } year)
            return year;
        if (summary.ReleaseDate is { Length: >= 4 } date &&
            int.TryParse(date.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return null;
    }
}
