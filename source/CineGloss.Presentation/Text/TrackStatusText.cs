using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;

namespace CineGloss.Presentation.Text;

public enum TrackBadgeKind { None, Done, Partial, Running, Queued }

public static class TrackStatusText
{
    public static (string? Text, TrackBadgeKind Kind) Badge(VideoTranslationStatus status)
    {
        if (status.IsQueued)
            return ("排队中", TrackBadgeKind.Queued);
        var percent = status.Total > 0 ? (int)Math.Floor(100.0 * status.Done / status.Total) : 0;
        if (status.IsActive)
            return ($"翻译中 {percent}%", TrackBadgeKind.Running);
        return status.State switch
        {
            VideoTranslationState.Translated => ("已翻译", TrackBadgeKind.Done),
            VideoTranslationState.Partial => ($"{percent}%", TrackBadgeKind.Partial),
            _ => (null, TrackBadgeKind.None)
        };
    }
}
