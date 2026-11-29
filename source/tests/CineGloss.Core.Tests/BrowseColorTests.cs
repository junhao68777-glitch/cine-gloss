using System.Text.RegularExpressions;

namespace CineGloss.Core.Tests;

public sealed partial class BrowseColorTests
{
    private static readonly string[] PageNames =
    [
        "ShellPage", "HomePage", "RecentPage", "LibraryWallPage", "TitleDetailPage", "SettingsPage"
    ];

    private static readonly string[] ControlNames =
    [
        "PosterCard", "WideCard", "LibrarySettingsPanel", "SearchFlyout", "RematchDialog",
        "AppearanceSettingsPanel", "CacheSettingsPanel", "AboutSettingsPanel"
    ];

    private static readonly (string FileName, string AllowedToken)[] Allowlist =
    [
        ("WideCard.xaml", "#66000000"),
        ("PosterCard.xaml", "#CC111113"),
        ("TitleDetailPage.xaml.cs", "Color.FromArgb(")
    ];

    [GeneratedRegex(@"#[0-9A-Fa-f]{6}(?:[0-9A-Fa-f]{2})?\b|Color\.FromArgb\(|Colors\.[A-Z]")]
    private static partial Regex HardcodedColorRegex();

    [Fact]
    public void Browse_views_use_theme_brushes()
    {
        var appRoot = Path.Combine(TestPaths.RepoRoot, "source", "CineGloss.App.Windows");
        var files = new List<string>();
        foreach (var page in PageNames)
        {
            files.Add(Path.Combine(appRoot, "Pages", $"{page}.xaml"));
            files.Add(Path.Combine(appRoot, "Pages", $"{page}.xaml.cs"));
        }
        foreach (var control in ControlNames)
        {
            files.Add(Path.Combine(appRoot, "Controls", $"{control}.xaml"));
            files.Add(Path.Combine(appRoot, "Controls", $"{control}.xaml.cs"));
        }

        var hits = new List<string>();
        foreach (var file in files)
        {
            if (!File.Exists(file))
                continue;

            var fileName = Path.GetFileName(file);
            var relative = Path.GetRelativePath(appRoot, file).Replace('\\', '/');
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                foreach (Match match in HardcodedColorRegex().Matches(line))
                {
                    var token = match.Value;
                    var allowed = Allowlist.Any(a =>
                        a.FileName.Equals(fileName, StringComparison.OrdinalIgnoreCase) &&
                        a.AllowedToken.Equals(token, StringComparison.OrdinalIgnoreCase));
                    if (!allowed)
                        hits.Add($"{relative}:{i + 1}: {line.Trim()}");
                }
            }
        }

        Assert.True(hits.Count == 0, "Hardcoded colors found in browse views:\n" + string.Join('\n', hits));
    }
}
