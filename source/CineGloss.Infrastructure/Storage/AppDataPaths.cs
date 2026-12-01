namespace CineGloss.Infrastructure.Storage;

/// <summary>Folder the app was installed or extracted to; data lives in its <c>data</c> subfolder.</summary>
public sealed record InstallRoot(string Path, bool IsPortable);

public enum LegacyMigration
{
    NotNeeded,
    Moved,
    Failed,
}

public sealed class AppDataPaths(string root)
{
    public const string EnvironmentVariable = "CINEGLOSS_DATA_DIR";
    public const string LegacyFolderName = "CineGloss";
    public const string InstallDataFolderName = "data";

    public string Root { get; } = Path.GetFullPath(root);
    public string DatabaseFile => Path.Combine(Root, "Data", "cinegloss.db");
    public string SettingsFile => Path.Combine(Root, "Settings", "settings.json");
    public string LogsDirectory => Path.Combine(Root, "Logs");
    public string PostersDirectory => Path.Combine(Root, "Cache", "posters");
    public string FramesDirectory => Path.Combine(Root, "Cache", "frames");
    public string RequestTracesDirectory => Path.Combine(Root, "Cache", "request-traces");

    /// <summary>
    /// Data root priority: <c>CINEGLOSS_DATA_DIR</c>, then <c>{install root}\data</c>, then the v1.0 folder
    /// <c>%LOCALAPPDATA%\CineGloss</c> (development runs have no install root).
    /// </summary>
    public static AppDataPaths Resolve(Func<string, string?> getEnvironmentVariable, string localApplicationData,
        InstallRoot? installRoot = null)
    {
        var configured = getEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrEmpty(configured))
            return new AppDataPaths(configured);
        return installRoot is null
            ? new AppDataPaths(LegacyRoot(localApplicationData))
            : new AppDataPaths(Path.Combine(installRoot.Path, InstallDataFolderName));
    }

    /// <summary>
    /// Like <see cref="Resolve"/>, but an installed (not portable) build that has no <c>data</c> folder yet moves the
    /// v1.0 data folder into it. When the move fails the v1.0 folder keeps being used and the move is retried next start.
    /// </summary>
    public static AppDataPaths ResolveAndMigrate(Func<string, string?> getEnvironmentVariable, string localApplicationData,
        InstallRoot? installRoot, out LegacyMigration migration)
    {
        migration = LegacyMigration.NotNeeded;
        var resolved = Resolve(getEnvironmentVariable, localApplicationData, installRoot);
        if (installRoot is null || installRoot.IsPortable || !string.IsNullOrEmpty(getEnvironmentVariable(EnvironmentVariable)))
            return resolved;

        var legacy = LegacyRoot(localApplicationData);
        if (Directory.Exists(resolved.Root) || !Directory.Exists(legacy) ||
            !Directory.EnumerateFiles(legacy, "*", SearchOption.AllDirectories).Any())
            return resolved;

        try
        {
            Directory.Move(legacy, resolved.Root);
            migration = LegacyMigration.Moved;
            return resolved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            migration = LegacyMigration.Failed;
            return new AppDataPaths(legacy);
        }
    }

    public static AppDataPaths ResolveForCurrentUser(InstallRoot? installRoot, out LegacyMigration migration) =>
        ResolveAndMigrate(Environment.GetEnvironmentVariable,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), installRoot, out migration);

    private static string LegacyRoot(string localApplicationData) => Path.Combine(localApplicationData, LegacyFolderName);

    public void EnsureCreated()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabaseFile)!);
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(PostersDirectory);
        Directory.CreateDirectory(FramesDirectory);
        Directory.CreateDirectory(RequestTracesDirectory);
    }
}
