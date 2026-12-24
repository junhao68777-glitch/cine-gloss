using CineGloss.Core.Library;
using Xunit;

namespace CineGloss.Core.Tests.Library;

public sealed class LocalFilePathTests
{
    [Fact]
    public void Formats_combines_normalizes_and_parses_local_addresses()
    {
        var folder = LocalFilePath.ForFolder(12, "剧集");
        var path = LocalFilePath.Combine(folder, "狂飙/E01 100% #1.mkv");

        Assert.Equal("cinegloss-local://12/剧集/狂飙/E01 100% #1.mkv", path);
        Assert.Equal(path, LocalFilePath.Normalize(path));
        Assert.True(LocalFilePath.TryParse(path, out var id, out var name));
        Assert.Equal((12L, "剧集/狂飙/E01 100% #1.mkv"), (id, name));
        Assert.Equal("剧集/狂飙/E01 100% #1.mkv", LocalFilePath.DisplayPath(path));
        Assert.False(LocalFilePath.TryParse(@"D:\Movies\a.mkv", out _, out _));
        Assert.Equal(@"D:\Movies\a.mkv", LocalFilePath.DisplayPath(@"D:\Movies\a.mkv"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("cinegloss-local://0/a.mkv")]
    [InlineData("cinegloss-local://-1/a.mkv")]
    [InlineData("cinegloss-local://abc/a.mkv")]
    [InlineData("cinegloss-local://12")]
    [InlineData("cinegloss-local://12/")]
    [InlineData("cinegloss-local://12/   ")]
    public void Rejects_invalid_local_addresses(string path) =>
        Assert.False(LocalFilePath.TryParse(path, out _, out _));
}
