namespace CineGloss.Installer.Core;

public enum InstallStep
{
    StashData,
    InstallFiles,
    MoveLegacyData,
    RestoreData,
    DesktopShortcut,
}

public enum StepState
{
    Pending,
    Running,
    Done,
    Failed,
}

/// <param name="MoveLegacyData">Only true when legacy data exists, the box is ticked and this is not a reinstall.</param>
public sealed record InstallRequest(
    string Root,
    bool IsReinstall,
    bool MoveLegacyData,
    string LegacyDataDir,
    long LegacyDataBytes,
    bool DesktopShortcut)
{
    public string DataDir => Path.Combine(Root, "data");
    public string AppExe => Path.Combine(Root, "current", "CineGloss.exe");
}

public enum InstallResultKind
{
    Succeeded,
    SucceededDataNotMoved,
    Failed,
}

/// <param name="Reason">Failed: full first line of the error page. DataNotMoved: reason without full stop.</param>
public sealed record InstallResult(InstallResultKind Kind, string? Reason = null);

public interface IInstallProgress
{
    void Step(InstallStep step, StepState state);
    void Copy(long copied, long total);
}

public sealed class InstallSession(
    SetupPayload payload,
    ISetupRunner runner,
    DataMover mover,
    IDesktopShortcut shortcut,
    InstallLog log)
{
    public static IReadOnlyList<InstallStep> PlanSteps(InstallRequest request)
    {
        var steps = new List<InstallStep>();
        if (request.IsReinstall)
            steps.Add(InstallStep.StashData);
        steps.Add(InstallStep.InstallFiles);
        if (!request.IsReinstall && request.MoveLegacyData)
            steps.Add(InstallStep.MoveLegacyData);
        if (request.IsReinstall)
            steps.Add(InstallStep.RestoreData);
        if (request.DesktopShortcut)
            steps.Add(InstallStep.DesktopShortcut);
        return steps;
    }

    public async Task<InstallResult> RunAsync(InstallRequest request, IInstallProgress progress, CancellationToken ct)
    {
        log.Write($"install version={payload.Manifest.Version} root={request.Root} reinstall={request.IsReinstall} " +
                  $"move={request.MoveLegacyData} legacy={request.LegacyDataDir} desktop={request.DesktopShortcut}");
        string? stash = null;
        if (request.IsReinstall)
        {
            progress.Step(InstallStep.StashData, StepState.Running);
            try
            {
                if (Directory.Exists(request.DataDir))
                {
                    stash = SiblingPath(request.Root, "data");
                    Directory.Move(request.DataDir, stash);
                    log.Write($"data stashed to {stash}");
                }
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                log.Write($"stash failed: {ex}");
                progress.Step(InstallStep.StashData, StepState.Failed);
                return new InstallResult(InstallResultKind.Failed, InstallerText.Describe(ex) + "。");
            }
            progress.Step(InstallStep.StashData, StepState.Done);
        }

        progress.Step(InstallStep.InstallFiles, StepState.Running);
        var filesError = await InstallFilesAsync(request.Root, ct);
        if (filesError is not null)
        {
            progress.Step(InstallStep.InstallFiles, StepState.Failed);
            if (stash is not null)
                RestoreStash(stash, request.DataDir);
            return new InstallResult(InstallResultKind.Failed, filesError);
        }
        progress.Step(InstallStep.InstallFiles, StepState.Done);

        string? dataNotMoved = null;
        if (!request.IsReinstall && request.MoveLegacyData)
        {
            progress.Step(InstallStep.MoveLegacyData, StepState.Running);
            try
            {
                var sourceRemoved = await mover.MoveAsync(request.LegacyDataDir, request.DataDir, progress.Copy, ct);
                log.Write($"legacy data moved sourceRemoved={sourceRemoved}");
                progress.Step(InstallStep.MoveLegacyData, StepState.Done);
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                log.Write($"legacy data move failed: {ex}");
                dataNotMoved = InstallerText.Describe(ex);
                progress.Step(InstallStep.MoveLegacyData, StepState.Failed);
            }
        }
        else if (!request.IsReinstall)
        {
            // An empty data folder tells the app not to pick up the v1.0 data folder.
            Directory.CreateDirectory(request.DataDir);
        }

        if (request.IsReinstall)
        {
            progress.Step(InstallStep.RestoreData, StepState.Running);
            if (stash is not null && !RestoreStash(stash, request.DataDir))
            {
                progress.Step(InstallStep.RestoreData, StepState.Failed);
                return new InstallResult(InstallResultKind.Failed, $"无法恢复已有数据，数据暂存在 {stash}。");
            }
            progress.Step(InstallStep.RestoreData, StepState.Done);
        }

        if (request.DesktopShortcut)
        {
            progress.Step(InstallStep.DesktopShortcut, StepState.Running);
            try
            {
                shortcut.Create(request.AppExe);
                progress.Step(InstallStep.DesktopShortcut, StepState.Done);
            }
            catch (Exception ex)
            {
                // The app is installed; a missing desktop shortcut is not worth failing the install.
                log.Write($"desktop shortcut failed: {ex}");
                progress.Step(InstallStep.DesktopShortcut, StepState.Failed);
            }
        }

        log.Write(dataNotMoved is null ? "install succeeded" : "install succeeded, data not moved");
        return dataNotMoved is null
            ? new InstallResult(InstallResultKind.Succeeded)
            : new InstallResult(InstallResultKind.SucceededDataNotMoved, dataNotMoved);
    }

    /// <returns>Null on success, otherwise the first line of the error page.</returns>
    private async Task<string?> InstallFilesAsync(string root, CancellationToken ct)
    {
        var work = SiblingPath(root, "setup");
        var setupExe = Path.Combine(work, "Setup.exe");
        try
        {
            Directory.CreateDirectory(work);
            await payload.ExtractSetupAsync(setupExe, ct);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            log.Write($"extract failed: {ex}");
            TryDeleteFolder(work);
            return InstallerText.ExtractFailed(InstallerText.Describe(ex));
        }

        try
        {
            var code = await runner.RunAsync(setupExe, root, log.VelopackLogPath, ct);
            log.Write($"setup exit={code}");
            return code == 0 ? null : InstallerText.SetupExitCode(code);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.Write($"setup failed: {ex}");
            return InstallerText.Describe(ex) + "。";
        }
        finally
        {
            TryDeleteFolder(work);
        }
    }

    private bool RestoreStash(string stash, string dataDir)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dataDir)!);
            if (Directory.Exists(dataDir))
            {
                if (Directory.EnumerateFileSystemEntries(dataDir).Any())
                {
                    log.Write($"restore skipped: {dataDir} is not empty, data kept in {stash}");
                    return false;
                }
                Directory.Delete(dataDir);
            }
            Directory.Move(stash, dataDir);
            log.Write("data restored");
            return true;
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            log.Write($"restore failed, data kept in {stash}: {ex}");
            return false;
        }
    }

    private void TryDeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            log.Write($"could not delete {folder}: {ex.Message}");
        }
    }

    /// <summary><c>{root}.{tag}-{8 hex}</c>, next to the root so it stays on the chosen drive.</summary>
    private static string SiblingPath(string root, string tag) => $"{root}.{tag}-{Guid.NewGuid().ToString("N")[..8]}";

    private static bool IsFileError(Exception ex) => ex is IOException or UnauthorizedAccessException;
}
