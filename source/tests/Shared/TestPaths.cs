internal static class TestPaths
{
    public static string RepoRoot { get; } = FindRepoRoot();
    public static string SamplesDir => Path.Combine(RepoRoot, "tmp", "samples");

    public static string NewTempDirectory() => Directory.CreateDirectory(
        Path.Combine(RepoRoot, "tmp", "test-runs", Guid.NewGuid().ToString("N"))).FullName;

    private static string FindRepoRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "source", "CineGloss.slnx")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("Could not locate the repository root from the test output directory.");
    }
}
