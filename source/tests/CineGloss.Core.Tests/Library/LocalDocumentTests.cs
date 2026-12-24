using CineGloss.Core.Library;
using Xunit;

namespace CineGloss.Core.Tests.Library;

public sealed class LocalDocumentTests
{
    [Fact]
    public void Computes_containment_and_relative_paths()
    {
        const string movies = "com.android.externalstorage.documents|primary:Movies";
        Assert.Equal(movies, LocalDocument.Key("com.android.externalstorage.documents", "primary:Movies"));
        Assert.Equal("a/b.mkv", LocalDocument.RelativePath(movies, movies + "/a/b.mkv"));
        Assert.True(LocalDocument.IsInside(movies, movies + "/a/b.mkv"));
        Assert.Null(LocalDocument.RelativePath(movies, movies + "2/b.mkv"));
        Assert.False(LocalDocument.IsInside(movies, movies));
        Assert.False(LocalDocument.IsInside(movies, "other.provider|primary:Movies/a.mkv"));
    }
}
