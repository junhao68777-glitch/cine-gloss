using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Tests.Text;

public sealed class TrackStatusTextTests
{
    [Theory]
    [InlineData(VideoTranslationState.Translated, 670, 670, false, false, "已翻译", TrackBadgeKind.Done)]
    [InlineData(VideoTranslationState.Partial, 300, 670, false, false, "44%", TrackBadgeKind.Partial)]
    [InlineData(VideoTranslationState.Partial, 300, 670, true, false, "翻译中 44%", TrackBadgeKind.Running)]
    [InlineData(VideoTranslationState.Partial, 0, 0, true, false, "翻译中 0%", TrackBadgeKind.Running)]
    [InlineData(VideoTranslationState.Partial, 300, 670, true, true, "排队中", TrackBadgeKind.Queued)]
    [InlineData(VideoTranslationState.NotTranslated, 0, 0, false, false, null, TrackBadgeKind.None)]
    public void Badges(VideoTranslationState state, int done, int total, bool active, bool queued, string? text, TrackBadgeKind kind)
    {
        var status = new VideoTranslationStatus(state, done, total, active) { IsQueued = queued };
        Assert.Equal((text, kind), TrackStatusText.Badge(status));
    }
}
