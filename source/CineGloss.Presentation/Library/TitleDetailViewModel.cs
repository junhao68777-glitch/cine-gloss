using System.Globalization;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Core.MediaServers;
using CineGloss.Core.Playback;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Text;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CineGloss.Presentation.Library;

public sealed class TitleDetailViewModel(
    long titleId,
    ILibraryRepository library,
    IWatchHistoryRepository history,
    LibraryImages images,
    Func<string, VideoTranslationStatus> statusOf,
    IMediaAvailability? availability = null,
    MediaServerStates? states = null,
    Func<string, bool>? fileExists = null) : ObservableObject
{
    private LibraryTitleDetail? currentDetail;
    private bool exists;
    private MediaKind kind = MediaKind.Movie;
    private string title = string.Empty;
    private string? originalTitle;
    private IReadOnlyList<string> meta = [];
    private IReadOnlyList<SpecTag> specTags = [];
    private IReadOnlyList<FactItem> fileCells = [];
    private string translationLabel = string.Empty;
    private StatusTone translationTone;
    private string? overview;
    private string? posterPath;
    private string? backdropPath;
    private string? logoPath;
    private string? tagline;
    private string? taglineEn;
    private string? certification;
    private IReadOnlyList<CastItem> cast = [];
    private IReadOnlyList<FactItem> facts = [];
    private bool usesTmdb;
    private IReadOnlyList<string> techTags = [];
    private IReadOnlyList<int> seasons = [];
    private int? selectedSeason;
    private IReadOnlyList<WideCardItem> episodes = [];
    private IReadOnlyList<WideCardItem> files = [];
    private string rematchLabel = "手动匹配资料";
    private string primaryLabel = string.Empty;
    private PlayAction? primary;
    private PlayAction? fromStart;

    public long TitleId => titleId;
    public bool Exists { get => exists; private set => SetProperty(ref exists, value); }
    public MediaKind Kind { get => kind; private set => SetProperty(ref kind, value); }
    public string Title { get => title; private set => SetProperty(ref title, value); }
    /// <summary>The original name when it differs from <see cref="Title"/>; it is the large title (UX-BRW-05).</summary>
    public string? OriginalTitle { get => originalTitle; private set => SetProperty(ref originalTitle, value); }
    /// <summary>Year, "电影 · 时长" or "剧集 · n 季", genres and rating, joined by dots in the view.</summary>
    public IReadOnlyList<string> Meta { get => meta; private set => SetProperty(ref meta, value); }
    public IReadOnlyList<SpecTag> SpecTags { get => specTags; private set => SetProperty(ref specTags, value); }
    /// <summary>"文件" cells for the play target: 视频, 音频, 字幕 (UX-BRW-13).</summary>
    public IReadOnlyList<FactItem> FileCells { get => fileCells; private set => SetProperty(ref fileCells, value); }
    /// <summary>The translation button (UX-BRW-06): the movie's status, or "本季 x / y 集已翻译".</summary>
    public string TranslationLabel { get => translationLabel; private set => SetProperty(ref translationLabel, value); }
    public StatusTone TranslationTone { get => translationTone; private set => SetProperty(ref translationTone, value); }
    public string? Overview { get => overview; private set => SetProperty(ref overview, value); }
    public string? PosterPath { get => posterPath; private set => SetProperty(ref posterPath, value); }
    public string? BackdropPath { get => backdropPath; private set => SetProperty(ref backdropPath, value); }
    /// <summary>Cached TMDB title logo; null shows the title as text.</summary>
    public string? LogoPath { get => logoPath; private set => SetProperty(ref logoPath, value); }
    /// <summary>Chinese tagline, shown under the English one.</summary>
    public string? Tagline { get => tagline; private set => SetProperty(ref tagline, value); }
    public string? TaglineEn { get => taglineEn; private set => SetProperty(ref taglineEn, value); }
    /// <summary>Certification for the spec tags, e.g. "PG-13".</summary>
    public string? Certification { get => certification; private set => SetProperty(ref certification, value); }
    public IReadOnlyList<CastItem> Cast { get => cast; private set => SetProperty(ref cast, value); }
    public IReadOnlyList<FactItem> Facts { get => facts; private set => SetProperty(ref facts, value); }
    /// <summary>True when the page shows TMDB data, so the source note is needed (UX-BRW-13).</summary>
    public bool UsesTmdb { get => usesTmdb; private set => SetProperty(ref usesTmdb, value); }
    public IReadOnlyList<string> TechTags { get => techTags; private set => SetProperty(ref techTags, value); }
    public IReadOnlyList<int> Seasons { get => seasons; private set => SetProperty(ref seasons, value); }
    public int? SelectedSeason { get => selectedSeason; private set => SetProperty(ref selectedSeason, value); }
    public IReadOnlyList<WideCardItem> Episodes { get => episodes; private set => SetProperty(ref episodes, value); }
    public IReadOnlyList<WideCardItem> Files { get => files; private set => SetProperty(ref files, value); }
    public string RematchLabel { get => rematchLabel; private set => SetProperty(ref rematchLabel, value); }
    public string PrimaryLabel { get => primaryLabel; private set => SetProperty(ref primaryLabel, value); }
    public PlayAction? Primary { get => primary; private set => SetProperty(ref primary, value); }
    /// <summary>Nothing can be played because the server holding it is offline or its sign-in expired.</summary>
    public bool IsServerOffline { get; private set; }
    public PlayAction? FromStart { get => fromStart; private set => SetProperty(ref fromStart, value); }
    public IReadOnlyList<SourceCardItem> Sources { get; private set; } = [];
    public string? SourceHint { get; private set; }
    public string? ServerMetadataNote { get; private set; }
    /// <summary>Name of the server the title's data came from; null when it did not come from a server.</summary>
    public string? MetadataServerName { get; private set; }

    public void Reload()
    {
        var detail = library.GetTitle(titleId);
        currentDetail = detail;
        if (detail is null || detail.Files.Count == 0)
        {
            Exists = false;
            Title = string.Empty;
            OriginalTitle = null;
            Meta = [];
            SpecTags = [];
            FileCells = [];
            TranslationLabel = string.Empty;
            TranslationTone = StatusTone.None;
            Overview = null;
            PosterPath = null;
            BackdropPath = null;
            LogoPath = null;
            Tagline = null;
            TaglineEn = null;
            Certification = null;
            Cast = [];
            Facts = [];
            UsesTmdb = false;
            TechTags = [];
            Seasons = [];
            SelectedSeason = null;
            Episodes = [];
            Files = [];
            RematchLabel = "手动匹配资料";
            PrimaryLabel = string.Empty;
            Primary = null;
            FromStart = null;
            Sources = [];
            SourceHint = null;
            ServerMetadataNote = null;
            MetadataServerName = null;
            return;
        }

        Exists = true;
        Kind = detail.Summary.Kind;
        Title = detail.Summary.Title;
        OriginalTitle = string.IsNullOrWhiteSpace(detail.Summary.OriginalTitle) ||
                        string.Equals(detail.Summary.OriginalTitle, detail.Summary.Title, StringComparison.OrdinalIgnoreCase)
            ? null
            : detail.Summary.OriginalTitle;
        Overview = detail.Overview;
        PosterPath = images.Poster(detail.Summary);
        BackdropPath = images.Backdrop(detail.BackdropFile) ?? PosterPath;
        RematchLabel = detail.Summary.IsMatched ? "重新匹配" : "手动匹配资料";
        UsesTmdb = detail.Summary.IsMatched;
        MetadataServerName = detail.IsServerSource ? detail.ServerName ?? detail.Summary.ServerName : null;
        ServerMetadataNote = detail.IsServerSource ? $"资料来自服务器‘{MetadataServerName}’；要修改请在服务器上重新识别" : null;
        LogoPath = images.Cached(detail.LogoFile);
        Tagline = detail.Tagline;
        TaglineEn = detail.TaglineEn;
        Certification = detail.Certification;
        Cast = [.. detail.Cast.Select(c => new CastItem(c.Name, c.Character, images.Cached(c.ProfileFile)))];
        Facts = TitleFacts.Build(detail);

        Meta = BuildMeta(detail);
        var (target, _) = SelectPlayTarget(detail);

        if (detail.Summary.Kind == MediaKind.Tv)
        {
            Seasons = detail.Summary.Seasons;
            if (SelectedSeason is null || !Seasons.Contains(SelectedSeason.Value))
                SelectedSeason = target.Season ?? (Seasons.Count > 0 ? Seasons[0] : null);
            Files = [];
        }
        else
        {
            Seasons = [];
            SelectedSeason = null;
            Episodes = [];
            Files = detail.Files.Count > 1 && detail.Files.All(f => f.ServerId is null) ? BuildMovieFiles(detail.Files) : [];
        }
        RebuildPlayback(detail, target);
    }

    private LibraryFileEntry? playTarget;

    /// <summary>Movies show the play target's status; shows count the translated episodes of the selected season.</summary>
    private void UpdateTranslationLabel(LibraryTitleDetail detail)
    {
        if (detail.Summary.Kind != MediaKind.Tv)
        {
            var tag = playTarget is null ? null : TitleStatus.ForFile(statusOf(playTarget.MediaId));
            TranslationLabel = tag?.Text ?? "未翻译";
            TranslationTone = tag?.Tone ?? StatusTone.None;
            return;
        }
        var total = 0;
        var translated = 0;
        foreach (var card in Episodes)
        {
            total++;
            if (statusOf(card.MediaId).State == VideoTranslationState.Translated)
                translated++;
        }
        TranslationLabel = FormattableString.Invariant($"本季 {translated} / {total} 集已翻译");
        TranslationTone = translated == 0 ? StatusTone.None : translated == total ? StatusTone.Success : StatusTone.Warning;
    }

    public bool SelectSeason(int season)
    {
        if (currentDetail is null || !Seasons.Contains(season))
            return false;
        if (SelectedSeason == season)
            return true;
        SelectedSeason = season;
        RebuildPlayback(currentDetail, SelectPlayTarget(currentDetail).File);
        return true;
    }

    public bool SwitchSeason(int delta)
    {
        if (currentDetail is null || Seasons.Count < 2 || SelectedSeason is null)
            return false;
        var index = -1;
        for (var i = 0; i < Seasons.Count; i++)
        {
            if (Seasons[i] == SelectedSeason.Value)
            {
                index = i;
                break;
            }
        }
        var next = index + delta;
        if (index < 0 || next < 0 || next >= Seasons.Count)
            return false;
        SelectedSeason = Seasons[next];
        RebuildPlayback(currentDetail, SelectPlayTarget(currentDetail).File);
        return true;
    }

    private void RebuildEpisodes(LibraryTitleDetail detail)
    {
        if (SelectedSeason is null)
        {
            Episodes = [];
            return;
        }

        var list = new List<WideCardItem>();
        foreach (var group in EpisodeGroups(detail, SelectedSeason.Value))
        {
            var copies = group.ToArray();
            var choice = Pick(detail, copies);
            var file = FindCopy(copies, choice) ?? copies[0];
            var epNum = file.Episode ?? 0;
            var cardTitle = string.IsNullOrWhiteSpace(file.EpisodeName)
                ? string.Create(CultureInfo.InvariantCulture, $"第 {epNum} 集")
                : string.Create(CultureInfo.InvariantCulture, $"{epNum}. {file.EpisodeName}");
            var watch = history.Find(file.MediaId);
            var progress = ComputeProgress(watch);
            var translation = statusOf(file.MediaId);
            var cardDetail = choice.Reason.Kind is AvailabilityKind.ServerOffline or AvailabilityKind.ServerExpired
                ? "服务器离线"
                : BuildEpisodeDetail(file.Tech?.Duration, watch, translation is { IsActive: false, State: VideoTranslationState.NotTranslated });
            var imagePath = images.Frame(file.FrameFile);
            var status = TitleStatus.ForFile(translation);
            list.Add(new WideCardItem(file.MediaId, file.Path, cardTitle, cardDetail, progress, imagePath, status)
            {
                Overview = file.EpisodeOverview,
                IsOffline = choice.Reason.Kind is AvailabilityKind.ServerOffline or AvailabilityKind.ServerExpired
            });
        }
        Episodes = list;
    }

    private static IEnumerable<IGrouping<(int? Episode, string? UnknownId), LibraryFileEntry>> EpisodeGroups(
        LibraryTitleDetail detail, int season) => detail.Files.Where(file => file.Season == season)
        .GroupBy(file => (file.Episode, file.Episode is null ? file.MediaId : null))
        .OrderBy(group => group.Key.Episode);

    private bool LocalExists(string path) => fileExists?.Invoke(path)
        ?? (availability?.Check(path).Kind ?? AvailabilityKind.Available) == AvailabilityKind.Available;

    private CopyChoice Pick(LibraryTitleDetail detail, IReadOnlyList<LibraryFileEntry> entries) =>
        PlaybackCopyPicker.Pick(entries.Select(file => new PlaybackCopy(file.MediaId, file.Path, file.ServerId, file.IsMissing)).ToArray(),
            detail.PreferredSource, LocalExists, id => states?.Find(id));

    private static LibraryFileEntry? FindCopy(IReadOnlyList<LibraryFileEntry> entries, CopyChoice choice) =>
        choice.Copy is { } copy ? entries.First(file => file.MediaId == copy.MediaId) : null;

    public bool SelectSource(string key)
    {
        if (!Sources.Any(source => source.Key == key && source.IsAvailable))
            return false;
        library.SetPreferredSource(titleId, key);
        Reload();
        return true;
    }

    private void RebuildPlayback(LibraryTitleDetail detail, LibraryFileEntry fallback)
    {
        var hasServer = detail.Files.Any(file => file.ServerId.HasValue);
        IReadOnlyList<LibraryFileEntry> targetCopies = [fallback];
        if (detail.Summary.Kind == MediaKind.Tv)
        {
            RebuildEpisodes(detail);
            if (SelectedSeason is { } season && (hasServer || fallback.Season != season))
            {
                var seasonGroups = EpisodeGroups(detail, season).Select(group => group.ToArray()).ToArray();
                targetCopies = seasonGroups.FirstOrDefault(copies => copies.All(file => history.Find(file.MediaId)?.IsCompleted != true))
                    ?? seasonGroups.FirstOrDefault() ?? targetCopies;
            }
        }
        else if (hasServer)
        {
            targetCopies = detail.Files;
        }

        var choice = Pick(detail, targetCopies);
        var target = FindCopy(targetCopies, choice) ?? targetCopies[0];
        playTarget = target;
        TechTags = MediaTechText.Tags(target.Tech);
        SpecTags = MediaTechText.SpecTags(target.Tech, detail.Certification);
        FileCells = MediaTechText.FileCells(target.Tech);
        IsServerOffline = choice.Reason.Kind is AvailabilityKind.ServerOffline or AvailabilityKind.ServerExpired;
        if (choice.Copy is not null)
            BuildPlayActions(detail.Summary.Kind, target, history.Find(target.MediaId));
        else
        {
            PrimaryLabel = IsServerOffline ? "服务器离线" : LocalProblem(target.Path);
            Primary = null;
            FromStart = null;
        }
        SourceHint = choice.LocalFellBack ? "本地文件找不到了，改放服务器上的这一份" : null;
        Sources = detail.Files.GroupBy(file => file.ServerId).OrderBy(group => group.Key).Select(group =>
        {
            var file = group.First();
            var info = group.Key is { } id ? states?.Find(id) : null;
            var available = group.Key is null
                ? group.Any(entry => !entry.IsMissing && LocalExists(entry.Path))
                : info?.State == ServerState.Online && group.Any(entry => !entry.IsMissing);
            var label = group.Key is null ? "本地" : info is null ? detail.ServerName ?? "媒体服务器" : $"{info.Kind} · {info.Name}";
            var location = group.Key is null ? LocalFilePath.DisplayPath(file.Path) : $"{file.ServerAddress} · {file.ServerLibraryName}";
            var specification = available
                ? string.Join(" · ", MediaTechText.FileCells(file.Tech).Select(cell => cell.Value))
                : group.Key is null
                    ? LocalProblem(file.Path)
                    : "服务器离线";
            return new SourceCardItem(group.Key?.ToString(CultureInfo.InvariantCulture) ?? "local", label, location,
                specification, choice.Copy is not null && choice.Copy.ServerRowId == group.Key, available);
        }).ToArray();
        UpdateTranslationLabel(detail);
    }

    private string LocalProblem(string path) => availability?.Check(path).Kind switch
    {
        AvailabilityKind.FolderUnavailable => "文件夹无法访问",
        AvailabilityKind.NeedsRepick => "需要重新选择文件",
        _ => "找不到源文件"
    };

    private IReadOnlyList<WideCardItem> BuildMovieFiles(IReadOnlyList<LibraryFileEntry> entries)
    {
        var list = new List<WideCardItem>(entries.Count);
        foreach (var file in entries)
        {
            var fileName = Path.GetFileName(file.Path);
            var watch = history.Find(file.MediaId);
            var progress = ComputeProgress(watch);
            var cardDetail = BuildEpisodeDetail(file.Tech?.Duration, watch, untranslated: false);
            var imagePath = images.Frame(file.FrameFile);
            var status = TitleStatus.ForFile(statusOf(file.MediaId));
            list.Add(new WideCardItem(file.MediaId, file.Path, fileName, cardDetail, progress, imagePath, status));
        }
        return list;
    }

    /// <summary>"时长 · 剩 xx 分钟" (or "已看完"), plus "· 未翻译" for untranslated episodes (UX-BRW-07).</summary>
    private static string BuildEpisodeDetail(TimeSpan? duration, WatchRecord? watch, bool untranslated)
    {
        var parts = new List<string>(3);
        if (duration is { TotalMinutes: >= 1 })
            parts.Add(FormatDuration((int)Math.Round(duration.Value.TotalMinutes)));

        if (watch is { IsCompleted: true })
            parts.Add("已看完");
        else if (watch is { Position.Ticks: > 0 })
            parts.Add(HomeViewModel.RemainingText(watch) ?? $"看到 {TimeText.Format(watch.Position)}");
        if (untranslated)
            parts.Add("未翻译");

        return string.Join(" · ", parts);
    }

    private static double ComputeProgress(WatchRecord? watch)
    {
        if (watch is null)
            return 0;
        if (watch.IsCompleted)
            return 1;
        return watch.Duration is { Ticks: > 0 } total
            ? Math.Clamp((double)watch.Position.Ticks / total.Ticks, 0, 1)
            : 0;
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

    private void BuildPlayActions(MediaKind targetKind, LibraryFileEntry target, WatchRecord? watch)
    {
        var episodePrefix = targetKind == MediaKind.Tv && target.Season is { } s && target.Episode is { } e
            ? FormattableString.Invariant($" 第 {s} 季 第 {e} 集")
            : string.Empty;

        if (watch is { IsCompleted: false, Position.Ticks: > 0 })
        {
            var left = HomeViewModel.RemainingText(watch) ?? $"看到 {TimeText.Format(watch.Position)}";
            PrimaryLabel = $"继续播放{episodePrefix} · {left}";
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

    private static IReadOnlyList<string> BuildMeta(LibraryTitleDetail detail)
    {
        var parts = new List<string>(4);
        if (ResolveYear(detail.Summary) is { } year)
            parts.Add(year.ToString(CultureInfo.InvariantCulture));
        if (detail.Summary.Kind == MediaKind.Tv)
        {
            var seasonCount = detail.SeasonCount ?? detail.Summary.Seasons.Count;
            parts.Add(seasonCount > 0 ? FormattableString.Invariant($"剧集 · {seasonCount} 季") : "剧集");
        }
        else
        {
            parts.Add(detail.RuntimeMinutes is > 0 and var minutes ? $"电影 · {FormatDuration(minutes)}" : "电影");
        }
        if (detail.Genres.Count > 0)
            parts.Add(string.Join(" / ", detail.Genres.Take(3)));
        if (detail.Summary.Rating is { } rating)
            parts.Add("★ " + rating.ToString("0.0", CultureInfo.InvariantCulture));
        return parts;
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
