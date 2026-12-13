namespace CineGloss.Presentation.Library;

public sealed record SourceCardItem(string Key, string Label, string Location, string Specification,
    bool IsSelected, bool IsAvailable)
{
    public bool IsLocal => Key == "local";
}
