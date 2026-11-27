using CineGloss.Core.Playback;
using Xunit;

namespace CineGloss.Core.Tests.Playback;

public sealed class ResumePolicyTests
{
    [Theory]
    [InlineData(1800, 3, false)]
    [InlineData(3540, 3, true)]
    [InlineData(3492, 3, false)]
    [InlineData(3420, 10, true)]
    [InlineData(3420, 5, false)]
    public void Completion_is_strictly_below_remaining_threshold(int seconds, int percent, bool completed) =>
        Assert.Equal(completed, ResumePolicy.IsCompleted(TimeSpan.FromSeconds(seconds), TimeSpan.FromHours(1), percent));

    [Fact]
    public void Unknown_duration_is_never_completed() =>
        Assert.False(ResumePolicy.IsCompleted(TimeSpan.FromHours(1), null, 3));

    [Fact]
    public void Only_unfinished_history_resumes()
    {
        var record = new WatchRecord("media", DateTimeOffset.UnixEpoch, TimeSpan.FromMinutes(30), TimeSpan.FromHours(1), false);
        Assert.Equal(record.Position, ResumePolicy.GetStartPosition(record));
        Assert.Null(ResumePolicy.GetStartPosition(record with { IsCompleted = true }));
        Assert.Null(ResumePolicy.GetStartPosition(null));
    }
}
