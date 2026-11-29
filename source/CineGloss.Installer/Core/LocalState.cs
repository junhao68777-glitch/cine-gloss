using System.Diagnostics;
using Microsoft.Win32;

namespace CineGloss.Installer.Core;

public sealed record ExistingInstall(string Location, string? Version);

public static class ExistingInstallLocator
{
    public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CineGloss.App";

    /// <summary>The Velopack uninstall entry; counts only when its <c>Update.exe</c> still exists.</summary>
    public static ExistingInstall? Find()
    {
        using var key = Registry.CurrentUser.OpenSubKey(UninstallKey);
        if (key?.GetValue("InstallLocation") is not string location || string.IsNullOrWhiteSpace(location))
            return null;
        location = InstallLocationRules.Normalize(location);
        if (!File.Exists(Path.Combine(location, "Update.exe")))
            return null;
        return new ExistingInstall(location, key.GetValue("DisplayVersion") as string);
    }
}

public static class LegacyData
{
    /// <summary>The v1.0 data folder <c>%LOCALAPPDATA%\CineGloss</c>.</summary>
    public static string DefaultLocation =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CineGloss");

    /// <summary>Total size of all files; 0 when the folder is missing or has no files.</summary>
    public static long Measure(string folder)
    {
        if (!Directory.Exists(folder))
            return 0;
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 };
        return new DirectoryInfo(folder).EnumerateFiles("*", options).Sum(f => f.Length);
    }

    public static bool HasFiles(string folder) =>
        Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Any();
}

public interface IAppProcessProbe
{
    bool IsRunning();
}

public sealed class AppProcessProbe : IAppProcessProbe
{
    public bool IsRunning()
    {
        var processes = Process.GetProcessesByName("CineGloss");
        foreach (var process in processes)
            process.Dispose();
        return processes.Length > 0;
    }
}
