using CineGloss.Presentation.Library;
using Xunit;

namespace CineGloss.Presentation.Tests.Library;

public sealed class ForegroundSyncPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Missing_completion_requires_sync() => Assert.True(ForegroundSyncPolicy.ShouldSync(null, Now, false));

    [Fact]
    public void Ten_minutes_is_still_fresh() => Assert.False(ForegroundSyncPolicy.ShouldSync(Now - TimeSpan.FromMinutes(10), Now, false));

    [Fact]
    public void More_than_ten_minutes_requires_sync() => Assert.True(ForegroundSyncPolicy.ShouldSync(Now - TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(1), Now, false));

    [Fact]
    public void Active_sync_suppresses_new_sync() => Assert.False(ForegroundSyncPolicy.ShouldSync(null, Now, true));
}
