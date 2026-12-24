using CineGloss.Core.Library;

namespace CineGloss.Presentation.Text;

public static class VideoNameText
{
    public static string For(MediaItem? item, string fallback)
    {
        var title = !string.IsNullOrWhiteSpace(item?.Binding?.Title)
            ? item.Binding.Title.Trim()
            : !string.IsNullOrWhiteSpace(item?.Identification?.Title)
                ? item.Identification.Title.Trim()
                : !string.IsNullOrWhiteSpace(item?.Title)
                    ? item.Title.Trim()
                    : fallback;

        if (item?.Identification is { Season: { } season, Episode: { } episode })
            return $"{title} 第 {season} 季 第 {episode} 集";

        return title;
    }
}
