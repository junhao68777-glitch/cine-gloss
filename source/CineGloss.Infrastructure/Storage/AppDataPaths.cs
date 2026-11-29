namespace CineGloss.Infrastructure.Storage;

public sealed class AppDataPaths(string root)
{
    public string Root { get; } = Path.GetFullPath(root);
    public string DatabaseFile => Path.Combine(Root, "Data", "cinegloss.db");
    public string SettingsFile => Path.Combine(Root, "Settings", "settings.json");
    public string LogsDirectory => Path.Combine(Root, "Logs");
    public string PostersDirectory => Path.Combine(Root, "Cache", "posters");
    public string FramesDirectory => Path.Combine(Root, "Cache", "frames");

    public static AppDataPaths Resolve(Func<string, string?> getEnvironmentVariable, string localApplicationData)
    {
        var configured = getEnvironmentVariable("CINEGLOSS_DATA_DIR");
        return new AppDataPaths(string.IsNullOrEmpty(configured) ? Path.Combine(localApplicationData, "CineGloss") : configured);
    }

    public static AppDataPaths ResolveForCurrentUser() => Resolve(Environment.GetEnvironmentVariable,
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    public void EnsureCreated()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabaseFile)!);
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(PostersDirectory);
        Directory.CreateDirectory(FramesDirectory);
    }
}
