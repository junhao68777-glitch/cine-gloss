namespace CineGloss.Presentation.Library;

public sealed record PosterCardItem(
    long TitleId,
    string Title,
    string Subtitle,
    string? ImagePath,
    StatusTag? Status,
    string? RatingText);

public sealed record WideCardItem(
    string MediaId,
    string Path,
    string Title,
    string Detail,
    double Progress,
    string? ImagePath,
    StatusTag? Status);

public enum PosterSort { AddedTime, Title, Year, Rating }

public sealed record PlayAction(string MediaId, string Path, bool FromStart);
