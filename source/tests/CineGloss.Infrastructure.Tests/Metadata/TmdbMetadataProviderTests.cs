using System.Net;
using System.Text;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Library;
using CineGloss.Infrastructure.Metadata;
using Xunit;

namespace CineGloss.Infrastructure.Tests.Metadata;

public sealed class TmdbMetadataProviderTests
{
    private const string V3Key = "0123456789abcdef0123456789abcdef";
    private const string V4Token = "eyJhbGciOiJIUzI1NiJ9.fake-v4-token";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Uses_query_key_for_v3_and_bearer_for_v4()
    {
        var handler = new FakeHandler(_ => JsonResponse(Fixture("tmdb-search-movie.json")));
        var secrets = new MemorySecretStore();
        var log = new RecordingLog();
        using var provider = new TmdbMetadataProvider(handler, secrets, new RecordingDelay(), log);

        secrets.Write(MetadataSecrets.TmdbKey, V3Key);
        await provider.SearchAsync(MediaKind.Movie, "Alpha", 2019, Token);
        var req1 = handler.Requests[0];
        Assert.Contains($"api_key={V3Key}", req1.Uri, StringComparison.Ordinal);
        Assert.Null(req1.Authorization);

        secrets.Write(MetadataSecrets.TmdbKey, V4Token);
        await provider.SearchAsync(MediaKind.Movie, "Alpha", 2019, Token);
        var req2 = handler.Requests[1];
        Assert.DoesNotContain("api_key=", req2.Uri, StringComparison.Ordinal);
        Assert.Equal($"Bearer {V4Token}", req2.Authorization);
    }

    [Fact]
    public async Task Every_request_asks_for_simplified_chinese()
    {
        var handler = new FakeHandler(req => req.RequestUri!.AbsolutePath switch
        {
            var p when p.Contains("search/movie") => JsonResponse(Fixture("tmdb-search-movie.json")),
            var p when p.Contains("movie/101") => JsonResponse(Fixture("tmdb-movie.json")),
            var p when p.Contains("tv/202/season/5") => JsonResponse(Fixture("tmdb-season.json")),
            _ => JsonResponse("{}")
        });
        var secrets = new MemorySecretStore();
        secrets.Write(MetadataSecrets.TmdbKey, V4Token);
        using var provider = new TmdbMetadataProvider(handler, secrets, new RecordingDelay(), new RecordingLog());

        await provider.SearchAsync(MediaKind.Movie, "Alpha", 2019, Token);
        await provider.GetAsync(MediaKind.Movie, 101, Token);
        await provider.GetSeasonAsync(202, 5, Token);
        await provider.TestAsync(Token);

        Assert.Equal(4, handler.Requests.Count);
        Assert.All(handler.Requests, r => Assert.Contains("language=zh-CN", r.Uri, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Parses_movie_details_and_characters()
    {
        var handler = new FakeHandler(_ => JsonResponse(Fixture("tmdb-movie.json")));
        var secrets = new MemorySecretStore();
        secrets.Write(MetadataSecrets.TmdbKey, V3Key);
        using var provider = new TmdbMetadataProvider(handler, secrets, new RecordingDelay(), new RecordingLog());

        var meta = await provider.GetAsync(MediaKind.Movie, 101, Token);
        Assert.Equal("星际样本", meta.Title);
        Assert.Equal("Alpha Movie", meta.OriginalTitle);
        Assert.Equal("一部虚构的测试科幻电影。", meta.Overview);
        Assert.Equal(8.4, meta.Rating);
        Assert.Equal(["剧情", "科幻"], meta.Genres);
        Assert.Equal("2019-06-15", meta.ReleaseDate);
        Assert.Equal(130, meta.RuntimeMinutes);
        Assert.Equal("/alpha-poster.jpg", meta.PosterPath);
        Assert.Equal("/alpha-backdrop.jpg", meta.BackdropPath);
        Assert.Equal(20, meta.Characters.Count);
        Assert.Equal("Alice Vance", meta.Characters[0]);
        Assert.Equal("Bob Mercer", meta.Characters[1]);
    }

    [Fact]
    public async Task Parses_tv_details_and_season_names()
    {
        var handler = new FakeHandler(req => req.RequestUri!.AbsolutePath.Contains("season/5")
            ? JsonResponse(Fixture("tmdb-season.json"))
            : JsonResponse(Fixture("tmdb-tv.json")));
        var secrets = new MemorySecretStore();
        secrets.Write(MetadataSecrets.TmdbKey, V4Token);
        using var provider = new TmdbMetadataProvider(handler, secrets, new RecordingDelay(), new RecordingLog());

        var meta = await provider.GetAsync(MediaKind.Tv, 202, Token);
        Assert.Equal(5, meta.SeasonCount);
        Assert.Null(meta.Rating);
        Assert.Equal(["Jon Sample", "Arya Sample"], meta.Characters);

        var eps = await provider.GetSeasonAsync(202, 5, Token);
        Assert.Equal([new EpisodeName(5, 1, "风暴将至"), new EpisodeName(5, 2, "黑与白之屋")], eps);
    }

    [Fact]
    public async Task Detail_requests_images_ratings_and_translations()
    {
        var handler = new FakeHandler(_ => JsonResponse("{}"));
        var secrets = new MemorySecretStore();
        secrets.Write(MetadataSecrets.TmdbKey, V4Token);
        using var provider = new TmdbMetadataProvider(handler, secrets, new RecordingDelay(), new RecordingLog());

        await provider.GetAsync(MediaKind.Movie, 303, Token);
        await provider.GetAsync(MediaKind.Tv, 404, Token);

        Assert.Contains("append_to_response=credits,images,release_dates,translations", handler.Requests[0].Uri, StringComparison.Ordinal);
        Assert.Contains("append_to_response=aggregate_credits,images,content_ratings,translations", handler.Requests[1].Uri, StringComparison.Ordinal);
        Assert.All(handler.Requests, r => Assert.Contains("include_image_language=en,zh,null", r.Uri, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Parses_movie_logo_tagline_certification_crew_and_cast()
    {
        var handler = new FakeHandler(_ => JsonResponse(Fixture("tmdb-movie-full.json")));
        var secrets = new MemorySecretStore();
        secrets.Write(MetadataSecrets.TmdbKey, V4Token);
        using var provider = new TmdbMetadataProvider(handler, secrets, new RecordingDelay(), new RecordingLog());

        var meta = await provider.GetAsync(MediaKind.Movie, 303, Token);

        Assert.Equal("/logo-en-best.png", meta.LogoPath);
        Assert.Null(meta.Tagline);
        Assert.Equal("To fight monsters, we created monsters.", meta.TaglineEn);
        Assert.Equal("PG-13", meta.Certification);
        Assert.Equal("US", meta.CertificationRegion);
        Assert.Equal(14063, meta.VoteCount);
        Assert.Equal(["US"], meta.Countries);
        Assert.Equal(["导演甲"], meta.Directors);
        Assert.Equal(["编剧甲", "导演甲"], meta.Writers);
        Assert.Equal(["作曲甲"], meta.Composers);
        Assert.Empty(meta.Creators);
        Assert.Equal(10, meta.Cast.Count);
        Assert.Equal(new CastMember(1, "演员甲", "Raleigh Becket", "/p1.jpg"), meta.Cast[0]);
        Assert.Equal(new CastMember(2, "演员乙", "Mako Mori", null), meta.Cast[1]);
        Assert.Equal("A4", meta.Cast[2].Name);
    }

    [Fact]
    public async Task Parses_tv_creators_ratings_and_episode_overviews()
    {
        var handler = new FakeHandler(req => req.RequestUri!.AbsolutePath.Contains("season/5")
            ? JsonResponse(Fixture("tmdb-season-full.json"))
            : JsonResponse(Fixture("tmdb-tv-full.json")));
        var secrets = new MemorySecretStore();
        secrets.Write(MetadataSecrets.TmdbKey, V4Token);
        using var provider = new TmdbMetadataProvider(handler, secrets, new RecordingDelay(), new RecordingLog());

        var meta = await provider.GetAsync(MediaKind.Tv, 404, Token);
        Assert.Equal("/tv-logo-null.png", meta.LogoPath);
        Assert.Equal("凛冬将至", meta.Tagline);
        Assert.Equal("Winter is coming", meta.TaglineEn);
        Assert.Equal("TV-MA", meta.Certification);
        Assert.Equal("US", meta.CertificationRegion);
        Assert.Equal(["US"], meta.Countries);
        Assert.Equal(["主创甲", "主创乙"], meta.Creators);
        Assert.Equal(["作曲乙"], meta.Composers);
        Assert.Equal(new CastMember(21, "演员丙", "Jon Snow", "/p21.jpg"), Assert.Single(meta.Cast));

        var eps = await provider.GetSeasonAsync(404, 5, Token);
        Assert.Equal("第一集简介。", eps[0].Overview);
        Assert.Equal(53, eps[0].RuntimeMinutes);
        Assert.Null(eps[1].Overview);
        Assert.Null(eps[1].RuntimeMinutes);
    }

    [Fact]
    public async Task Retries_after_429_up_to_three_times()
    {
        var attempts = 0;
        var handler = new FakeHandler(_ =>
        {
            attempts++;
            if (attempts <= 3)
            {
                var resp = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                resp.Headers.TryAddWithoutValidation("Retry-After", "2");
                return resp;
            }
            return JsonResponse(Fixture("tmdb-search-movie.json"));
        });
        var delay = new RecordingDelay();
        var secrets = new MemorySecretStore();
        secrets.Write(MetadataSecrets.TmdbKey, V3Key);
        using var provider = new TmdbMetadataProvider(handler, secrets, delay, new RecordingLog());

        var results = await provider.SearchAsync(MediaKind.Movie, "Alpha", null, Token);
        Assert.Single(results);
        Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2)], delay.Delays);

        var always429 = new FakeHandler(_ =>
        {
            var resp = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            resp.Headers.TryAddWithoutValidation("Retry-After", "1");
            return resp;
        });
        using var failing = new TmdbMetadataProvider(always429, secrets, new RecordingDelay(), new RecordingLog());
        var ex = await Assert.ThrowsAsync<MetadataException>(() => failing.SearchAsync(MediaKind.Movie, "Alpha", null, Token));
        Assert.Equal(MetadataErrorKind.RateLimited, ex.Kind);
        Assert.Equal(4, always429.Requests.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, MetadataErrorKind.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound, MetadataErrorKind.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError, MetadataErrorKind.Server)]
    public async Task Maps_errors(HttpStatusCode status, MetadataErrorKind expected)
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(status));
        var secrets = new MemorySecretStore();
        secrets.Write(MetadataSecrets.TmdbKey, V3Key);
        using var provider = new TmdbMetadataProvider(handler, secrets, new RecordingDelay(), new RecordingLog());

        var ex = await Assert.ThrowsAsync<MetadataException>(() => provider.TestAsync(Token));
        Assert.Equal(expected, ex.Kind);
        Assert.Single(handler.Requests);

        var netHandler = new FakeHandler(_ => throw new HttpRequestException("offline"));
        using var netProvider = new TmdbMetadataProvider(netHandler, secrets, new RecordingDelay(), new RecordingLog());
        var netEx = await Assert.ThrowsAsync<MetadataException>(() => netProvider.TestAsync(Token));
        Assert.Equal(MetadataErrorKind.Network, netEx.Kind);
    }

    [Fact]
    public async Task Without_key_sends_nothing()
    {
        var handler = new FakeHandler(_ => JsonResponse("{}"));
        var secrets = new MemorySecretStore();
        using var provider = new TmdbMetadataProvider(handler, secrets, new RecordingDelay(), new RecordingLog());

        Assert.False(provider.IsConfigured);
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.SearchAsync(MediaKind.Movie, "Alpha", null, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.GetAsync(MediaKind.Movie, 1, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.GetSeasonAsync(1, 1, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.TestAsync(Token));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Logs_never_contain_url_or_key()
    {
        var handler = new FakeHandler(_ => JsonResponse(Fixture("tmdb-search-movie.json")));
        var secrets = new MemorySecretStore();
        var log = new RecordingLog();
        using var provider = new TmdbMetadataProvider(handler, secrets, new RecordingDelay(), log);

        secrets.Write(MetadataSecrets.TmdbKey, V3Key);
        await provider.SearchAsync(MediaKind.Movie, "Alpha", 2019, Token);
        secrets.Write(MetadataSecrets.TmdbKey, V4Token);
        await provider.SearchAsync(MediaKind.Movie, "Alpha", 2019, Token);

        Assert.NotEmpty(log.Entries);
        foreach (var entry in log.Entries)
        {
            Assert.DoesNotContain("api.themoviedb.org", entry, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("api_key", entry, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(V3Key, entry, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(V4Token, entry, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Metadata", "Fixtures", name));

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed record RecordedRequest(string Uri, string? Authorization);

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new RecordedRequest(request.RequestUri!.AbsoluteUri, request.Headers.Authorization?.ToString()));
            return Task.FromResult(respond(request));
        }
    }

    private sealed class RecordingDelay : IDelay
    {
        public List<TimeSpan> Delays { get; } = [];
        public Task DelayAsync(TimeSpan delay, CancellationToken ct)
        {
            Delays.Add(delay);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingLog : IAppLog
    {
        public List<string> Entries { get; } = [];
        public void Write(string eventName, string fields) => Entries.Add($"{eventName} {fields}");
    }

    private sealed class MemorySecretStore : ISecretStore
    {
        private readonly Dictionary<string, string> store = [];
        public string? Read(string key) => store.TryGetValue(key, out var val) ? val : null;
        public void Write(string key, string secret) => store[key] = secret;
        public void Delete(string key) => store.Remove(key);
    }
}
