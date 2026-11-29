using CineGloss.Core.Library;
using CineGloss.Presentation.Library;

namespace CineGloss.Presentation.Tests.Library;

public sealed class RematchViewModelTests
{
    [Fact]
    public async Task Search_lists_candidates_of_same_kind()
    {
        var service = new FakeMetadataService(results: [
            new MetadataCandidate(MediaKind.Tv, 1399, "权力的游戏", "Game of Thrones", 2015, "/got.jpg")
        ]);
        var vm = new RematchViewModel(1, MediaKind.Tv, "Game of Thrones", service);

        await vm.SearchAsync(TestContext.Current.CancellationToken);

        var item = Assert.Single(vm.Results);
        Assert.Equal("权力的游戏", item.Title);
        Assert.Equal("2015 · 电视剧", item.Detail);
        Assert.Equal("https://image.tmdb.org/t/p/w92/got.jpg", item.ThumbnailUrl);
        Assert.Equal(string.Empty, vm.StatusText);
    }

    [Fact]
    public async Task Empty_result_says_not_found()
    {
        var vm = new RematchViewModel(1, MediaKind.Movie, "Nothing", new FakeMetadataService(results: []));

        await vm.SearchAsync(TestContext.Current.CancellationToken);

        Assert.Empty(vm.Results);
        Assert.Equal("没有找到结果", vm.StatusText);
    }

    [Fact]
    public async Task Not_configured_says_so_without_calling()
    {
        var service = new FakeMetadataService(configured: false);
        var vm = new RematchViewModel(1, MediaKind.Movie, "Alpha", service);

        await vm.SearchAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, service.SearchCalls);
        Assert.Equal("还没有配置 TMDB Key", vm.StatusText);
    }

    [Fact]
    public async Task Choose_rematches_and_returns_true()
    {
        var service = new FakeMetadataService();
        var vm = new RematchViewModel(42, MediaKind.Tv, "Sample", service);
        var candidate = new MetadataCandidate(MediaKind.Tv, 202, "示例", "Sample", 2015, null);

        var ok = await vm.ChooseAsync(new CandidateItem(candidate, "示例", "2015 · 电视剧", null), TestContext.Current.CancellationToken);

        Assert.True(ok);
        Assert.Equal((42L, 202), service.LastRematch);
    }

    [Fact]
    public async Task Network_error_is_reported()
    {
        var service = new FakeMetadataService(throwNetwork: true);
        var vm = new RematchViewModel(1, MediaKind.Movie, "Alpha", service);

        await vm.SearchAsync(TestContext.Current.CancellationToken);

        Assert.Equal("无法连接 TMDB", vm.StatusText);
    }

    private sealed class FakeMetadataService(
        bool configured = true,
        IReadOnlyList<MetadataCandidate>? results = null,
        bool throwNetwork = false) : IMetadataService
    {
        public int SearchCalls { get; private set; }
        public (long TitleId, int TmdbId)? LastRematch { get; private set; }
        public bool IsConfigured => configured;

        public Task<IReadOnlyList<MetadataCandidate>> SearchCandidatesAsync(MediaKind kind, string query, CancellationToken ct)
        {
            SearchCalls++;
            if (throwNetwork)
                throw new MetadataException(MetadataErrorKind.Network);
            return Task.FromResult(results ?? []);
        }

        public Task RematchAsync(long titleId, MetadataCandidate candidate, CancellationToken ct)
        {
            if (throwNetwork)
                throw new MetadataException(MetadataErrorKind.Network);
            LastRematch = (titleId, candidate.TmdbId);
            return Task.CompletedTask;
        }

        public void KeyChanged() { }
        public Task<string> TestConnectionAsync(CancellationToken ct) => Task.FromResult("连接成功");
    }
}
