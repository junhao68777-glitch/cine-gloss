using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace CineGloss.Installer.Core;

public interface ISetupRunner
{
    /// <summary>Runs the Velopack setup silently into <paramref name="installRoot"/> and returns its exit code.</summary>
    Task<int> RunAsync(string setupExe, string installRoot, string logFile, CancellationToken ct);
}

public sealed class VelopackSetupRunner : ISetupRunner
{
    public async Task<int> RunAsync(string setupExe, string installRoot, string logFile, CancellationToken ct)
    {
        var start = new ProcessStartInfo(setupExe) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in new[] { "--silent", "--installto", installRoot, "--log", logFile })
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Setup.exe did not start");
        await process.WaitForExitAsync(ct);
        return process.ExitCode;
    }
}

public interface IDesktopShortcut
{
    void Create(string targetExe);
}

/// <summary><c>%Desktop%\CineGloss.lnk</c>; Velopack removes it on uninstall because it points into the install root.</summary>
public sealed class DesktopShortcut : IDesktopShortcut
{
    public void Create(string targetExe)
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var link = (IShellLinkW)new ShellLink();
        try
        {
            link.SetPath(targetExe);
            link.SetWorkingDirectory(Path.GetDirectoryName(targetExe)!);
            link.SetIconLocation(targetExe, 0);
            link.SetDescription("CineGloss");
            ((IPersistFile)link).Save(Path.Combine(desktop, "CineGloss.lnk"), true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, int fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, int fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }
}

public sealed class InstallLog
{
    private readonly object gate = new();

    private InstallLog(string path)
    {
        Path = path;
        VelopackLogPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!,
            System.IO.Path.GetFileNameWithoutExtension(path) + "-velopack.log");
    }

    public string Path { get; }
    public string VelopackLogPath { get; }

    /// <summary>Default: <c>%TEMP%\CineGloss-Setup-{yyyyMMdd-HHmmss}.log</c>.</summary>
    public static InstallLog Create(string? path) => new(System.IO.Path.GetFullPath(path ??
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"CineGloss-Setup-{DateTime.Now:yyyyMMdd-HHmmss}.log")));

    public void Write(string message)
    {
        lock (gate)
        {
            try
            {
                File.AppendAllText(Path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Logging must never stop the install.
            }
        }
    }
}
