using System.Xml.Linq;

namespace CineGloss.Core.Tests;

public sealed class ProjectDependencyTests
{
    private static readonly Dictionary<string, string[]> AllowedProjectReferences = new()
    {
        ["CineGloss.Core"] = [],
        ["CineGloss.Presentation"] = ["CineGloss.Core"],
        ["CineGloss.Infrastructure"] = ["CineGloss.Core"],
        ["CineGloss.DictBuilder"] = ["CineGloss.Core"],
        ["CineGloss.App.Android"] = ["CineGloss.Core", "CineGloss.Infrastructure", "CineGloss.Presentation"],
        ["CineGloss.App.Windows"] = ["CineGloss.Core", "CineGloss.Infrastructure", "CineGloss.Presentation"],
        // The installer ships alone inside Setup.exe, so it must not pull in app code.
        ["CineGloss.Installer"] = [],
    };

    private static readonly string[] PlatformProjects =
        ["CineGloss.App.Android", "CineGloss.App.Windows", "CineGloss.Installer"];

    private static readonly IReadOnlyDictionary<string, XDocument> Projects = ReadProjects();

    public static TheoryData<string> ProjectNames => new(AllowedProjectReferences.Keys);

    public static TheoryData<string> PortableProjectNames => new(
        AllowedProjectReferences.Keys.Where(name => !PlatformProjects.Contains(name)));

    [Fact]
    public void Every_source_project_has_a_rule() =>
        Assert.Equal(AllowedProjectReferences.Keys.Order(StringComparer.Ordinal), Projects.Keys.Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(ProjectNames))]
    public void Project_references_stay_within_allowed_set(string project)
    {
        var violations = ReadReferences(project, "ProjectReference")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(reference => !AllowedProjectReferences[project].Contains(reference, StringComparer.OrdinalIgnoreCase))
            .Select(reference => $"{project} -> {reference}");

        Assert.Empty(violations);
    }

    [Fact]
    public void Core_has_no_package_references() => Assert.Empty(ReadReferences("CineGloss.Core", "PackageReference"));

    [Fact]
    public void Presentation_packages_are_limited_to_mvvm() =>
        Assert.DoesNotContain(ReadReferences("CineGloss.Presentation", "PackageReference"),
            reference => !reference.Equals("CommunityToolkit.Mvvm", StringComparison.OrdinalIgnoreCase));

    [Theory]
    [MemberData(nameof(PortableProjectNames))]
    public void Portable_projects_target_plain_net10(string project)
    {
        // Project presence is checked separately, so a missing project yields one useful failure.
        if (!Projects.TryGetValue(project, out var document))
        {
            return;
        }

        Assert.Equal("net10.0", Assert.Single(document.Descendants("TargetFramework")).Value.Trim());
        foreach (var property in new[] { "UseWinUI", "UseWPF", "UseWindowsForms" })
        {
            Assert.DoesNotContain(document.Descendants(property),
                element => element.Value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase));
        }
    }

    private static IEnumerable<string> ReadReferences(string project, string itemName) =>
        Projects.TryGetValue(project, out var document)
            ? document.Descendants(itemName).Attributes("Include").Select(attribute => attribute.Value)
            : [];

    private static Dictionary<string, XDocument> ReadProjects()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CineGloss.slnx")))
            {
                return Directory.EnumerateDirectories(directory.FullName)
                    .SelectMany(path => Directory.EnumerateFiles(path, "*.csproj"))
                    .ToDictionary(path => Path.GetFileNameWithoutExtension(path), path => XDocument.Load(path), StringComparer.Ordinal);
            }
        }

        throw new DirectoryNotFoundException($"CineGloss.slnx was not found above {AppContext.BaseDirectory}.");
    }
}
