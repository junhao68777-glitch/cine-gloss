using CineGloss.Installer.Core;

namespace CineGloss.Installer.Tests;

public sealed class InstallSessionTests : IDisposable
{
    private readonly string dir = TestPaths.NewTempDirectory();
    private readonly FakeShortcut shortcut = new();

    public void Dispose() => Directory.Delete(dir, recursive: true);

    private string Root => Path.Combine(dir, "Apps", "CineGloss");
    private string Legacy => Path.Combine(dir, "legacy");

    private InstallSession Session(ISetupRunner runner, DataMover? mover = null, IDesktopShortcut? link = null) =>
        new(PayloadFile.Create(dir), runner, mover ?? new DataMover(), link ?? shortcut,
            InstallLog.Create(Path.Combine(dir, "setup.log")));

    private InstallRequest Request(bool reinstall = false, bool move = false, bool desktop = true) =>
        new(Root, reinstall, move, Legacy, 3, desktop);

    [Fact]
    public void Plans_steps_in_fixed_order()
    {
        Assert.Equal([InstallStep.InstallFiles, InstallStep.MoveLegacyData, InstallStep.DesktopShortcut],
            InstallSession.PlanSteps(Request(move: true)));
        Assert.Equal([InstallStep.StashData, InstallStep.InstallFiles, InstallStep.RestoreData],
            InstallSession.PlanSteps(Request(reinstall: true, move: true, desktop: false)));
    }

    [Fact]
    public async Task Fresh_install_creates_empty_data_folder_and_shortcut()
    {
        var runner = new FakeSetupRunner();
        var progress = new RecordingProgress();

        var result = await Session(runner).RunAsync(Request(), progress, CancellationToken.None);

        Assert.Equal(InstallResultKind.Succeeded, result.Kind);
        Assert.Equal([Root], runner.Roots);
        Assert.True(Directory.Exists(Path.Combine(Root, "data")));
        Assert.Equal([Path.Combine(Root, "current", "CineGloss.exe")], shortcut.Targets);
        Assert.Equal([(InstallStep.InstallFiles, StepState.Running), (InstallStep.InstallFiles, StepState.Done),
            (InstallStep.DesktopShortcut, StepState.Running), (InstallStep.DesktopShortcut, StepState.Done)], progress.Events);
        Assert.Single(Directory.GetDirectories(Path.Combine(dir, "Apps")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Moves_legacy_data(bool sameVolume)
    {
        WriteFile(Path.Combine(Legacy, "Data", "cinegloss.db"), "db!");
        var progress = new RecordingProgress();

        var result = await Session(new FakeSetupRunner(), new DataMover((_, _) => sameVolume))
            .RunAsync(Request(move: true), progress, CancellationToken.None);

        Assert.Equal(InstallResultKind.Succeeded, result.Kind);
        Assert.Equal("db!", File.ReadAllText(Path.Combine(Root, "data", "Data", "cinegloss.db")));
        Assert.False(Directory.Exists(Legacy));
        Assert.Equal(!sameVolume, progress.Copies.Count > 0);
    }

    [Fact]
    public async Task Failed_copy_keeps_legacy_data_and_creates_no_data_folder()
    {
        var locked = Path.Combine(Legacy, "Data", "cinegloss.db");
        WriteFile(locked, "db!");
        InstallResult result;
        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            result = await Session(new FakeSetupRunner(), new DataMover((_, _) => false))
                .RunAsync(Request(move: true), new RecordingProgress(), CancellationToken.None);

        Assert.Equal(InstallResultKind.SucceededDataNotMoved, result.Kind);
        Assert.Equal("有文件正被其他程序使用", result.Reason);
        Assert.False(Directory.Exists(Path.Combine(Root, "data")));
        Assert.False(Directory.Exists(Path.Combine(Root, "data.partial")));
        Assert.Equal("db!", File.ReadAllText(locked));
    }

    [Fact]
    public async Task Reinstall_keeps_existing_data()
    {
        WriteFile(Path.Combine(Root, "Update.exe"), "");
        WriteFile(Path.Combine(Root, "data", "marker.txt"), "keep");

        var result = await Session(new FakeSetupRunner()).RunAsync(Request(reinstall: true), new RecordingProgress(), CancellationToken.None);

        Assert.Equal(InstallResultKind.Succeeded, result.Kind);
        Assert.Equal("keep", File.ReadAllText(Path.Combine(Root, "data", "marker.txt")));
        Assert.True(File.Exists(Path.Combine(Root, "current", "CineGloss.exe")));
        Assert.Single(Directory.GetDirectories(Path.Combine(dir, "Apps")));
    }

    [Fact]
    public async Task Setup_failure_restores_stashed_data()
    {
        WriteFile(Path.Combine(Root, "data", "marker.txt"), "keep");

        var result = await Session(new FakeSetupRunner(exitCode: 7)).RunAsync(Request(reinstall: true), new RecordingProgress(), CancellationToken.None);

        Assert.Equal(InstallResultKind.Failed, result.Kind);
        Assert.Equal("安装程序出错（代码 7）。", result.Reason);
        Assert.Equal("keep", File.ReadAllText(Path.Combine(Root, "data", "marker.txt")));
        Assert.Empty(shortcut.Targets);
        Assert.Single(Directory.GetDirectories(Path.Combine(dir, "Apps")));
    }

    [Fact]
    public async Task Shortcut_failure_does_not_fail_install()
    {
        var progress = new RecordingProgress();
        var result = await Session(new FakeSetupRunner(), link: new FakeShortcut(fail: true))
            .RunAsync(Request(), progress, CancellationToken.None);

        Assert.Equal(InstallResultKind.Succeeded, result.Kind);
        Assert.Contains((InstallStep.DesktopShortcut, StepState.Failed), progress.Events);
    }

    private static void WriteFile(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
