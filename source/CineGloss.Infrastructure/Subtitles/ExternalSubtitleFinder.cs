using CineGloss.Core.Abstractions;
using CineGloss.Core.Subtitles;
using CineGloss.Infrastructure.Library;

namespace CineGloss.Infrastructure.Subtitles;

public static class ExternalSubtitleFinder
{
    public static IReadOnlyList<SubtitleTrack> Find(string videoPath) =>
        Find(videoPath, SystemLocalFileAccess.Instance);

    public static IReadOnlyList<SubtitleTrack> Find(string videoPath, ILocalFileAccess files)
    {
        var stem = Path.GetFileNameWithoutExtension(videoPath);
        if (string.IsNullOrEmpty(stem))
            return [];

        var matches = new List<(string FileName, string FullPath, SubtitleFormat Format, string ExtractorVersion)>();
        foreach (var sibling in files.ListSubtitles(videoPath))
        {
            var ext = Path.GetExtension(sibling.Name);
            SubtitleFormat format;
            string version;
            if (ext.Equals(".srt", StringComparison.OrdinalIgnoreCase))
            {
                format = SubtitleFormat.Srt;
                version = "srt-2";
            }
            else if (ext.Equals(".ass", StringComparison.OrdinalIgnoreCase))
            {
                format = SubtitleFormat.Ass;
                version = "ass-2";
            }
            else
            {
                continue;
            }

            var fileName = sibling.Name;
            var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
            if (!nameWithoutExt.Equals(stem, StringComparison.OrdinalIgnoreCase) &&
                !nameWithoutExt.StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase))
                continue;

            matches.Add((fileName, sibling.Path, format, version));
        }

        matches.Sort((a, b) => StringComparer.Ordinal.Compare(a.FileName, b.FileName));

        var result = new List<SubtitleTrack>(matches.Count);
        foreach (var (fileName, fullPath, format, version) in matches)
        {
            var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
            string? language = null;
            var isForced = false;

            if (nameWithoutExt.Length > stem.Length + 1)
            {
                var suffix = nameWithoutExt[(stem.Length + 1)..];
                foreach (var segment in suffix.Split('.', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (segment.Equals("en", StringComparison.OrdinalIgnoreCase) ||
                        segment.Equals("eng", StringComparison.OrdinalIgnoreCase) ||
                        segment.Equals("english", StringComparison.OrdinalIgnoreCase))
                    {
                        language = segment.Equals("english", StringComparison.OrdinalIgnoreCase) ? "en" : segment.ToLowerInvariant();
                    }
                    else if (segment.Equals("forced", StringComparison.OrdinalIgnoreCase))
                    {
                        isForced = true;
                    }
                }
            }

            result.Add(new SubtitleTrack($"file:{fileName}", language, fileName, isForced, format)
            {
                IsExternal = true,
                ExternalPath = fullPath,
                ExternalSuffix = fileName[stem.Length..],
                ExtractorVersion = version,
            });
        }

        return result;
    }
}
