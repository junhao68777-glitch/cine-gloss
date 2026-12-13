namespace CineGloss.Presentation.Library;

public sealed record PosterCardItem(
    long TitleId,
    string Title,
    string Subtitle,
    string? ImagePath,
    StatusTag? Status,
    string? RatingText)
{
    public bool IsOffline { get; init; }
}

public sealed record WideCardItem(
    string MediaId,
    string Path,
    string Title,
    string Detail,
    double Progress,
    string? ImagePath,
    StatusTag? Status)
{
    /// <summary>Episode cards: the TMDB episode overview, shown as two lines under the title.</summary>
    public string? Overview { get; init; }
    /// <summary>"继续观看" cards: the line under the image ("剩 xx 分钟"); Title and Detail sit on the image.</summary>
    public string? Footer { get; init; }
    public bool IsOffline { get; init; }
}

/// <summary>
/// One item of the home page's large rotating image (UX-BRW-01). Continue-watching items play from the saved
/// position; recently added items open the detail page.
/// </summary>
public sealed record HeroItem(
    long? TitleId,
    string? MediaId,
    string? Path,
    string Eyebrow,
    string BigTitle,
    string? LocalTitle,
    string? LogoPath,
    string? ImagePath,
    IReadOnlyList<string> Meta,
    StatusTag? Status,
    double Progress,
    string? Remaining)
{
    public bool CanPlay => Path is not null;
}

public enum PosterSort { AddedTime, Title, Year, Rating }

public sealed record PlayAction(string MediaId, string Path, bool FromStart);
