#:sdk Microsoft.NET.Sdk.Web
#:property TargetFramework=net10.0
#:property Nullable=enable
#:property ImplicitUsings=enable
#:property PublishAot=false

using System.Globalization;
using System.Text.Json;

var port = 8098;
string? logPath = null;

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--port" when i + 1 < args.Length && int.TryParse(args[++i], out var p):
            port = p;
            break;
        case "--log" when i + 1 < args.Length:
            logPath = Path.GetFullPath(args[++i]);
            break;
    }
}

if (logPath is not null)
    Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);

var logLock = new object();
void LogReq(string category, int status)
{
    var line = $"{DateTimeOffset.Now:HH:mm:ss.fff} {category} {status}";
    Console.WriteLine(line);
    if (logPath is not null)
    {
        lock (logLock)
            File.AppendAllText(logPath, line + Environment.NewLine);
    }
}

// Valid 92x138 JPEG bytes for fake poster/backdrop/profile images.
var jpegBytes = Convert.FromBase64String(
    "/9j/4AAQSkZJRgABAgAAAQABAAD//gAQTGF2YzYzLjI0LjEwMAD/2wBDAAgUFBcUFxsbGxsbGyAeICEhISAgICAhISEkJCQqKiokJCQhISQkKCgqKi4vLisrKisvLzIyMjw8OTlGRkhWVmf/xABNAAEBAAAAAAAAAAAAAAAAAAAABgEBAQEAAAAAAAAAAAAAAAAAAAQFEAEAAAAAAAAAAAAAAAAAAAAAEQEAAAAAAAAAAAAAAAAAAAAA/8AAEQgAigBcAwEiAAIRAAMRAP/aAAwDAQACEQMRAD8AiAFjJAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAf/9k=");

var builder = WebApplication.CreateSlimBuilder();
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(options => options.ListenAnyIP(port));
var app = builder.Build();

app.MapGet("/3/authentication", (HttpContext ctx) =>
{
    LogReq("auth", 200);
    return Results.Json(new { success = true });
});

app.MapGet("/3/search/movie", (string? query) =>
{
    var q = (query ?? string.Empty).Trim();
    if (Contains(q, "zzz"))
    {
        LogReq("search/movie", 200);
        return Results.Json(new { results = Array.Empty<object>() });
    }
    if (Contains(q, "Mad Max Fury Road"))
    {
        LogReq("search/movie", 200);
        return Results.Json(new
        {
            results = new object[]
            {
                new
                {
                    id = 76341,
                    title = "Mad Max Fury Road",
                    original_title = "Mad Max Fury Road",
                    release_date = "2015-05-15",
                    poster_path = "/fake-madmax.jpg"
                },
                new
                {
                    id = 990000001,
                    title = "Mad Max Fury Road (Alt)",
                    original_title = "Mad Max Fury Road Alt",
                    release_date = "2016-01-01",
                    poster_path = "/fake-madmax-alt.jpg"
                }
            }
        });
    }
    if (Contains(q, "Loopcue"))
    {
        LogReq("search/movie", 200);
        return Results.Json(new
        {
            results = new object[]
            {
                new
                {
                    id = 990000002,
                    title = "Loopcue Test Movie",
                    original_title = "Loopcue",
                    release_date = "2026-01-01",
                    poster_path = "/fake-loopcue.jpg"
                }
            }
        });
    }

    LogReq("search/movie", 503);
    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

app.MapGet("/3/search/tv", (string? query) =>
{
    var q = (query ?? string.Empty).Trim();
    if (Contains(q, "zzz"))
    {
        LogReq("search/tv", 200);
        return Results.Json(new { results = Array.Empty<object>() });
    }
    if (Contains(q, "Game of Thrones") || Contains(q, "权力的游戏"))
    {
        LogReq("search/tv", 200);
        return Results.Json(new
        {
            results = new object[]
            {
                new
                {
                    id = 1399,
                    name = "权力的游戏 Game of Thrones",
                    original_name = "Game of Thrones",
                    first_air_date = "2011-04-17",
                    poster_path = "/fake-got.jpg"
                }
            }
        });
    }

    LogReq("search/tv", 503);
    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

app.MapGet("/3/movie/{id:int}", (int id) =>
{
    if (id == 76341)
    {
        LogReq("movie/detail", 200);
        return Results.Json(MovieDetail(76341, "Mad Max Fury Road", "Mad Max Fury Road", "2015-05-15",
            "[selftest] Mad Max Fury Road 测试简介。", "/fake-madmax.jpg", "/fake-madmax-bg.jpg"));
    }
    if (id == 990000001)
    {
        LogReq("movie/detail", 200);
        return Results.Json(MovieDetail(990000001, "Mad Max Fury Road (Alt)", "Mad Max Fury Road Alt", "2016-01-01",
            "[selftest] Mad Max Fury Road 备用结果简介。", "/fake-madmax-alt.jpg", "/fake-madmax-alt-bg.jpg"));
    }
    if (id == 990000002)
    {
        LogReq("movie/detail", 200);
        return Results.Json(MovieDetail(990000002, "Loopcue Test Movie", "Loopcue", "2026-01-01",
            "[selftest] Loopcue 测试简介。", "/fake-loopcue.jpg", "/fake-loopcue-bg.jpg"));
    }
    LogReq("movie/detail", 503);
    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

app.MapGet("/3/tv/{id:int}", (int id) =>
{
    if (id == 1399)
    {
        LogReq("tv/detail", 200);
        return Results.Json(new
        {
            id = 1399,
            name = "权力的游戏 Game of Thrones",
            original_name = "Game of Thrones",
            overview = "[selftest] 权力的游戏测试简介。",
            first_air_date = "2011-04-17",
            vote_average = 8.4,
            vote_count = 1000,
            number_of_seasons = 8,
            episode_run_time = new[] { 60 },
            poster_path = "/fake-got.jpg",
            backdrop_path = "/fake-got-bg.jpg",
            genres = new[] { new { id = 10765, name = "Sci-Fi & Fantasy" } },
            aggregate_credits = new { cast = Array.Empty<object>(), crew = Array.Empty<object>() },
            images = new { logos = Array.Empty<object>() },
            content_ratings = new { results = Array.Empty<object>() },
            translations = new { translations = Array.Empty<object>() }
        });
    }
    LogReq("tv/detail", 503);
    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

app.MapGet("/3/tv/{id:int}/season/{season:int}", (int id, int season) =>
{
    if (id == 1399)
    {
        LogReq("tv/season", 200);
        return Results.Json(new
        {
            season_number = season,
            episodes = new[]
            {
                new { episode_number = 4, name = $"[selftest] 第 {season} 季第 4 集", overview = "[selftest] 测试集简介。", runtime = 50 }
            }
        });
    }
    LogReq("tv/season", 503);
    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

app.MapGet("/t/p/{size}/{file}", (string size, string file) =>
{
    LogReq("image", 200);
    return Results.Bytes(jpegBytes, "image/jpeg");
});

Console.WriteLine($"fake-tmdb listening 0.0.0.0:{port} log={logPath ?? "none"}");
await app.RunAsync();

static bool Contains(string haystack, string needle) =>
    haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);

static object MovieDetail(int id, string title, string originalTitle, string releaseDate,
    string overview, string poster, string backdrop) => new
{
    id,
    title,
    original_title = originalTitle,
    overview,
    release_date = releaseDate,
    runtime = 120,
    vote_average = 8.1,
    vote_count = 500,
    poster_path = poster,
    backdrop_path = backdrop,
    genres = new[] { new { id = 28, name = "Action" } },
    credits = new { cast = Array.Empty<object>(), crew = Array.Empty<object>() },
    images = new { logos = Array.Empty<object>() },
    release_dates = new { results = Array.Empty<object>() },
    translations = new { translations = Array.Empty<object>() }
};
