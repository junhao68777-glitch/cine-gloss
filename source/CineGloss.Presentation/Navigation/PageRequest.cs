namespace CineGloss.Presentation.Navigation;

public sealed record PageRequest(PageKey Page, long? TitleId = null)
{
    public bool OpenLibrarySettings { get; init; }
}
