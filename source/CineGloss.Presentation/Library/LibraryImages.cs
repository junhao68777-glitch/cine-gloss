using CineGloss.Core.Library;

namespace CineGloss.Presentation.Library;

public sealed class LibraryImages(string postersDirectory, string framesDirectory, Func<string, bool> fileExists)
{
    public string? Poster(LibraryTitleSummary title) =>
        Resolve(postersDirectory, title.PosterFile) ?? Resolve(framesDirectory, title.FrameFile);

    public string? Frame(string? frameFile) => Resolve(framesDirectory, frameFile);

    public string? Backdrop(string? backdropFile) => Resolve(postersDirectory, backdropFile);

    /// <summary>Title logos and cast photos are cached beside the posters.</summary>
    public string? Cached(string? fileName) => Resolve(postersDirectory, fileName);

    private string? Resolve(string directory, string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return null;
        var full = Path.Combine(directory, fileName);
        return fileExists(full) ? full : null;
    }
}
