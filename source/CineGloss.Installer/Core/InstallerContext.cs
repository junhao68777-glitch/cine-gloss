namespace CineGloss.Installer.Core;

/// <summary>
/// <c>--silent [--installto DIR] [--no-desktop-shortcut] [--keep-legacy-data] [--log FILE] [--legacy-data-dir DIR]</c>.
/// <c>--installto</c>, <c>--log</c> and <c>--legacy-data-dir</c> also apply to the window.
/// </summary>
public sealed record InstallerArguments(
    bool Silent = false,
    string? InstallTo = null,
    bool NoDesktopShortcut = false,
    bool KeepLegacyData = false,
    string? LogFile = null,
    string? LegacyDataDir = null)
{
    /// <summary>Null when an argument is unknown or a value is missing.</summary>
    public static InstallerArguments? Parse(IReadOnlyList<string> args)
    {
        var result = new InstallerArguments();
        for (var i = 0; i < args.Count; i++)
        {
            string? Value() => i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[++i] : null;
            switch (args[i].ToLowerInvariant())
            {
                case "--silent": result = result with { Silent = true }; break;
                case "--no-desktop-shortcut": result = result with { NoDesktopShortcut = true }; break;
                case "--keep-legacy-data": result = result with { KeepLegacyData = true }; break;
                case "--installto": if (Value() is not { } to) return null; result = result with { InstallTo = to }; break;
                case "--log": if (Value() is not { } log) return null; result = result with { LogFile = log }; break;
                case "--legacy-data-dir": if (Value() is not { } legacy) return null; result = result with { LegacyDataDir = legacy }; break;
                default: return null;
            }
        }
        return result;
    }
}

/// <summary>Machine state and services shared by the window and silent mode.</summary>
public sealed class InstallerContext
{
    private InstallerContext(InstallerArguments arguments, SetupPayload? payload, ExistingInstall? existing,
        string legacyDataDir, IDiskProbe disk)
    {
        Arguments = arguments;
        Payload = payload;
        Existing = existing;
        LegacyDataDir = legacyDataDir;
        HasLegacyData = existing is null && LegacyData.HasFiles(legacyDataDir);
        LegacyDataBytes = HasLegacyData ? LegacyData.Measure(legacyDataDir) : 0;
        Log = InstallLog.Create(arguments.LogFile);
        var baseRequired = payload is null ? 0 : payload.SetupLength + payload.Manifest.InstalledBytes + InstallLocationRules.VelopackHeadroomBytes;
        var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CineGloss.App");
        Rules = new InstallLocationRules(disk, legacyDataDir, fallback, existing, baseRequired, LegacyDataBytes);
    }

    public InstallerArguments Arguments { get; }
    public SetupPayload? Payload { get; }
    public ExistingInstall? Existing { get; }
    public string LegacyDataDir { get; }

    /// <summary>Legacy data is only offered for a first install.</summary>
    public bool HasLegacyData { get; }

    public long LegacyDataBytes { get; }
    public InstallLog Log { get; }
    public InstallLocationRules Rules { get; }
    public IAppProcessProbe Processes { get; } = new AppProcessProbe();
    public bool IsReinstall => Existing is not null;

    public static InstallerContext Create(InstallerArguments arguments)
    {
        var self = Environment.ProcessPath;
        var payload = self is null ? null : SetupPayload.Read(self);
        var legacy = arguments.LegacyDataDir is null ? LegacyData.DefaultLocation : Path.GetFullPath(arguments.LegacyDataDir);
        return new InstallerContext(arguments, payload, ExistingInstallLocator.Find(), legacy, new SystemDiskProbe());
    }

    public InstallSession CreateSession() => new(
        Payload ?? throw new InvalidOperationException("No setup payload"),
        new VelopackSetupRunner(), new DataMover(), new DesktopShortcut(), Log);

    public InstallRequest CreateRequest(string root, bool moveLegacyData, bool desktopShortcut) => new(
        root, IsReinstall, HasLegacyData && moveLegacyData && !IsReinstall, LegacyDataDir, LegacyDataBytes, desktopShortcut);
}

public static class SilentInstall
{
    public const int Ok = 0, Failed = 1, BadArguments = 2, DataNotMoved = 3;

    public static async Task<int> RunAsync(InstallerContext context)
    {
        var args = context.Arguments;
        var log = context.Log;
        log.Write("silent install");
        if (context.Payload is null)
        {
            log.Write("payload missing");
            return Failed;
        }
        if (context.Existing is not null && args.InstallTo is not null &&
            !InstallLocationRules.SamePath(args.InstallTo, context.Existing.Location))
        {
            log.Write($"already installed at {context.Existing.Location}; uninstall first to change the location");
            return Failed;
        }

        var move = !args.KeepLegacyData && context.HasLegacyData;
        var check = context.Rules.Check(args.InstallTo ?? context.Rules.GetDefaultLocation(), move);
        log.Write($"location {check.Path} status={check.Status} {check.Message}");
        if (!check.CanInstall)
            return Failed;
        if (context.Processes.IsRunning())
        {
            log.Write(InstallerText.AppRunning);
            return Failed;
        }

        var request = context.CreateRequest(check.Path, move, !args.NoDesktopShortcut);
        var result = await context.CreateSession().RunAsync(request, new NoProgress(), CancellationToken.None);
        return result.Kind switch
        {
            InstallResultKind.Succeeded => Ok,
            InstallResultKind.SucceededDataNotMoved => DataNotMoved,
            _ => Failed,
        };
    }

    private sealed class NoProgress : IInstallProgress
    {
        public void Step(InstallStep step, StepState state) { }
        public void Copy(long copied, long total) { }
    }
}
