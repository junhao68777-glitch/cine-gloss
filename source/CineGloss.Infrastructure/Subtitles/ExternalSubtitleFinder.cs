using CineGloss.Core.Subtitles;

namespace CineGloss.Infrastructure.Subtitles;

public static class ExternalSubtitleFinder
{
    public static IReadOnlyList<SubtitleTrack> Find(string videoPath)
    {
        var directory = Path.GetDirectoryName(videoPath);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            return [];

        var stem = Path.GetFileNameWithoutExtension(videoPath);
        if (string.IsNullOrEmpty(stem))
            return [];

        var matches = new List<(string FileName, string FullPath, SubtitleFormat Format, string ExtractorVersion)>();
        foreach (var fullPath in Directory.EnumerateFiles(directory))
        {
            var ext = Path.GetExtension(fullPath);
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

            var fileName = Path.GetFileName(fullPath);
            var nameWithoutExt = Path.GetFileNameWithoutExtension(fullPath);
            if (!nameWithoutExt.Equals(stem, StringComparison.OrdinalIgnoreCase) &&
                !nameWithoutExt.StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase))
                continue;

            matches.Add((fileName, Path.GetFullPath(fullPath), format, version));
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
