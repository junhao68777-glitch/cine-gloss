using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Queue;
using CineGloss.Presentation.Text;

namespace CineGloss.Presentation.Library;

public enum StatusTone { None, Success, Warning, Accent }

public sealed record StatusTag(string Text, StatusTone Tone);

public static class TitleStatus
{
    public static StatusTag? ForMovie(IEnumerable<VideoTranslationStatus> files)
    {
        VideoTranslationStatus? best = null;
        var bestRank = 0;

        foreach (var status in files)
        {
            var rank = Rank(status);
            if (rank > bestRank)
            {
                bestRank = rank;
                best = status;
                if (rank == 3)
                    break;
            }
        }

        return best is null ? null : ForFile(best);
    }

    public static StatusTag? ForShow(IEnumerable<VideoTranslationStatus> episodes)
    {
        foreach (var status in episodes)
        {
            if (status.IsActive)
                return new StatusTag(TranslationText.VideoStatus(status), StatusTone.Accent);
        }
        return null;
    }

    public static StatusTag? ForFile(VideoTranslationStatus status)
    {
        if (status.IsActive)
            return new StatusTag(TranslationText.VideoStatus(status), StatusTone.Accent);

        return status.State switch
        {
            VideoTranslationState.Translated => new StatusTag("已翻译", StatusTone.Success),
            VideoTranslationState.Partial => new StatusTag("部分翻译", StatusTone.Warning),
            _ => null
        };
    }

    private static int Rank(VideoTranslationStatus status)
    {
        if (status.IsActive)
            return 3;
        return status.State switch
        {
            VideoTranslationState.Translated => 2,
            VideoTranslationState.Partial => 1,
            _ => 0
        };
    }
}
