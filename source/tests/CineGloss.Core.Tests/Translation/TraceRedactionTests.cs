using CineGloss.Core.Translation.Tracing;
using Xunit;

namespace CineGloss.Core.Tests.Translation;

public sealed class TraceRedactionTests
{
    [Fact]
    public void Masks_secret_query_values()
    {
        Assert.Equal(
            "https://api.x.com/v1/chat/completions?api_key=••••&Token=••••&model=m",
            TraceRedaction.Url("https://user:pw@api.x.com/v1/chat/completions?api_key=abc&Token=t&model=m"));

        const string plain = "https://api.x.com/v1/chat/completions";
        Assert.Equal(plain, TraceRedaction.Url(plain));
    }

    [Fact]
    public void Keeps_only_allowed_headers()
    {
        var input = new TraceHeader[]
        {
            new("Authorization", "Bearer secret"),
            new("Content-Type", "application/json"),
            new("X-Api-Key", "k"),
            new("User-Agent", "CineGloss/1.0"),
            new("Accept", "text/event-stream")
        };

        var result = TraceRedaction.Headers(input);

        Assert.Equal(
            ["Content-Type", "User-Agent", "Accept"],
            result.Select(h => h.Name));
    }
}
