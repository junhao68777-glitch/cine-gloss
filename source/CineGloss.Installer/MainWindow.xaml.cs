using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CineGloss.Installer.Core;
using CineGloss.Installer.Ui;
using Microsoft.Win32;

namespace CineGloss.Installer;

public partial class MainWindow : Window
{
    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmCaptionColor = 35;

    private readonly InstallerContext context;
    private readonly bool dark;
    private readonly ObservableCollection<StepItem> steps = [];
    private bool installing;
    private Action? primaryAction;
    private Action? secondaryAction;

    public MainWindow(InstallerContext context, bool dark)
    {
        this.context = context;
        this.dark = dark;
        InitializeComponent();
        HeaderIcon.Source = LoadLargestIconFrame();
        StepList.ItemsSource = steps;

        SourceInitialized += (_, _) => ApplyTitleBarColors();
        Closing += (_, e) => e.Cancel = installing;
        CancelButton.Click += (_, _) => Close();
        BrowseButton.Click += (_, _) => Browse();
        InstallButton.Click += async (_, _) => await StartFromSetupAsync();
        PathBox.LostKeyboardFocus += (_, _) => RunCheck();
        MoveDataCheck.Checked += (_, _) => RunCheck();
        MoveDataCheck.Unchecked += (_, _) => RunCheck();
        OpenLogButton.Click += (_, _) => OpenWithShell(context.Log.Path);
        ResultPrimary.Click += (_, _) => primaryAction?.Invoke();
        ResultSecondary.Click += (_, _) => secondaryAction?.Invoke();

        if (context.Payload is null)
        {
            ShowIncompletePackage();
            return;
        }

        VersionText.Text = InstallerText.Version(context.Payload.Manifest.Version);
        if (context.Existing is { } existing)
        {
            InstalledNotice.Visibility = Visibility.Visible;
            InstalledText.Text = InstallerText.Installed(existing.Version, existing.Location);
            PathBox.IsEnabled = false;
            BrowseButton.IsEnabled = false;
            InstallButton.Content = "重新安装";
        }
        if (context.HasLegacyData)
            MoveDataDetail.Text = InstallerText.LegacyFound(context.LegacyDataDir, context.LegacyDataBytes);
        else
            MoveDataCheck.Visibility = Visibility.Collapsed;

        PathBox.Text = context.Arguments.InstallTo ?? context.Rules.GetDefaultLocation();
        RunCheck();
        ShowPage(SetupPage);
    }

    private LocationCheck RunCheck()
    {
        var check = context.Rules.Check(PathBox.Text, context.HasLegacyData && MoveDataCheck.IsChecked == true);
        if (check.CanInstall && PathBox.Text != check.Path)
            PathBox.Text = check.Path;

        PathHint.Text = check.Message;
        PathHint.SetResourceReference(TextBlock.ForegroundProperty, check.Status switch
        {
            LocationStatus.Warning => "WarnBrush",
            LocationStatus.Error => "BadBrush",
            _ => "SubBrush",
        });

        if (check.Drive is { TotalBytes: > 0 } drive)
        {
            DiskRow.Visibility = Visibility.Visible;
            DiskName.Text = InstallerText.DiskName(drive.Letter);
            DiskMeter.Value = (double)(drive.TotalBytes - drive.FreeBytes) / drive.TotalBytes;
            DiskText.Text = InstallerText.DiskSpace(drive.FreeBytes, check.RequiredBytes);
        }
        else
        {
            DiskRow.Visibility = Visibility.Hidden;
        }

        InstallButton.IsEnabled = check.CanInstall;
        FooterNote.Text = InstallerText.DefaultFooter;
        FooterNote.SetResourceReference(TextBlock.ForegroundProperty, "DimBrush");
        return check;
    }

    private void Browse()
    {
        var dialog = new OpenFolderDialog();
        var current = InstallLocationRules.Normalize(PathBox.Text);
        if (Path.IsPathFullyQualified(current))
        {
            var start = context.Rules.NearestExistingDirectory(current);
            if (Directory.Exists(start))
                dialog.InitialDirectory = start;
        }
        if (dialog.ShowDialog(this) != true)
            return;
        PathBox.Text = dialog.FolderName;
        RunCheck();
    }

    private async Task StartFromSetupAsync()
    {
        ShowPage(SetupPage);
        var check = RunCheck();
        if (!check.CanInstall)
            return;
        if (context.Processes.IsRunning())
        {
            FooterNote.Text = InstallerText.AppRunning;
            FooterNote.SetResourceReference(TextBlock.ForegroundProperty, "BadBrush");
            return;
        }

        var request = context.CreateRequest(check.Path, MoveDataCheck.IsChecked == true, DesktopCheck.IsChecked == true);
        await InstallAsync(request, LaunchCheck.IsChecked == true);
    }

    private async Task InstallAsync(InstallRequest request, bool launch)
    {
        steps.Clear();
        foreach (var step in InstallSession.PlanSteps(request))
            steps.Add(new StepItem(step, InstallerText.StepTitle(step, request.LegacyDataBytes)));
        ProgressTitle.Text = request.IsReinstall ? "正在重新安装…" : "正在安装…";
        ProgressPath.Text = $"安装到 {request.Root}";
        InstallBar.IsIndeterminate = true;
        StatusText.Text = "";
        ShowPage(ProgressPage);

        SetInstalling(true);
        InstallResult result;
        try
        {
            var session = context.CreateSession();
            var progress = new WindowProgress(this);
            result = await Task.Run(() => session.RunAsync(request, progress, CancellationToken.None));
        }
        catch (Exception ex)
        {
            context.Log.Write($"unexpected failure: {ex}");
            result = new InstallResult(InstallResultKind.Failed, InstallerText.Describe(ex) + "。");
        }
        finally
        {
            SetInstalling(false);
        }
        await ShowResultAsync(request, result, launch);
    }

    private async Task ShowResultAsync(InstallRequest request, InstallResult result, bool launch)
    {
        switch (result.Kind)
        {
            case InstallResultKind.Succeeded when launch:
                SetResult("OkBrush", check: true, "安装完成，正在启动 CineGloss…", "此窗口会自动关闭。", showLog: false);
                SetButtons(null, null, null, null);
                ShowPage(ResultPage);
                Launch(request);
                await Task.Delay(TimeSpan.FromSeconds(1.5));
                Close();
                return;
            case InstallResultKind.Succeeded:
                SetResult("OkBrush", check: true, "安装完成",
                    request.DesktopShortcut ? $"已安装到 {request.Root}，桌面已有快捷方式。" : $"已安装到 {request.Root}。", showLog: false);
                SetButtons("启动 CineGloss", () => { Launch(request); Close(); }, "关闭", Close);
                break;
            case InstallResultKind.SucceededDataNotMoved:
                SetResult("WarnBrush", check: false, "安装完成，但旧数据没有移过来",
                    $"复制到 {request.DataDir} 时出错：{result.Reason}。\nCineGloss 会继续使用原来的数据：{request.LegacyDataDir}", showLog: true);
                SetButtons("启动 CineGloss", () => { Launch(request); Close(); }, "关闭", Close);
                break;
            default:
                SetResult("BadBrush", check: false, "安装失败", $"{result.Reason}\n已有数据没有改动。", showLog: true);
                SetButtons("重试", () => _ = StartFromSetupAsync(), "关闭", Close);
                break;
        }
        ShowPage(ResultPage);
    }

    private void ShowIncompletePackage()
    {
        SetResult("BadBrush", check: false, "安装包不完整", "请重新下载安装包。", showLog: false);
        SetButtons("关闭", Close, null, null);
        ShowPage(ResultPage);
    }

    private void SetResult(string brushKey, bool check, string title, string body, bool showLog)
    {
        ResultCircle.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, brushKey);
        ResultCheck.Visibility = check ? Visibility.Visible : Visibility.Collapsed;
        ResultBang.Visibility = check ? Visibility.Collapsed : Visibility.Visible;
        ResultTitle.Text = title;
        ResultBody.Text = body;
        OpenLogButton.Visibility = showLog ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetButtons(string? primary, Action? onPrimary, string? secondary, Action? onSecondary)
    {
        ResultPrimary.Content = primary;
        ResultPrimary.Visibility = primary is null ? Visibility.Collapsed : Visibility.Visible;
        primaryAction = onPrimary;
        ResultSecondary.Content = secondary;
        ResultSecondary.Visibility = secondary is null ? Visibility.Collapsed : Visibility.Visible;
        secondaryAction = onSecondary;
    }

    private void ShowPage(Grid page)
    {
        foreach (var candidate in new[] { SetupPage, ProgressPage, ResultPage })
            candidate.Visibility = candidate == page ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.IsCancel = page == SetupPage;
        InstallButton.IsDefault = page == SetupPage;
        ResultPrimary.IsDefault = page == ResultPage;
    }

    private void Launch(InstallRequest request)
    {
        try
        {
            Process.Start(new ProcessStartInfo(request.AppExe)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(request.AppExe)!,
            })?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            context.Log.Write($"launch failed: {ex.Message}");
        }
    }

    private void OpenWithShell(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            context.Log.Write($"open log failed: {ex.Message}");
        }
    }

    private static ImageSource LoadLargestIconFrame()
    {
        var decoder = new IconBitmapDecoder(new Uri("pack://application:,,,/Assets/AppIcon.ico"),
            BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        return decoder.Frames.OrderByDescending(frame => frame.PixelWidth).First();
    }

    private void ApplyTitleBarColors()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var darkMode = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref darkMode, sizeof(int));
        if (TryFindResource("WinBrush") is SolidColorBrush brush)
        {
            var color = brush.Color.R | brush.Color.G << 8 | brush.Color.B << 16;
            // Windows 10 does not support the caption color attribute; the failure is ignored.
            _ = DwmSetWindowAttribute(hwnd, DwmCaptionColor, ref color, sizeof(int));
        }
    }

    /// <summary>Blocks closing and greys out the title bar close button while installing (UX-INS-04).</summary>
    private void SetInstalling(bool value)
    {
        installing = value;
        const uint ScClose = 0xF060, MfGrayed = 0x1;
        var menu = GetSystemMenu(new WindowInteropHelper(this).Handle, false);
        if (menu != IntPtr.Zero)
            _ = EnableMenuItem(menu, ScClose, value ? MfGrayed : 0);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr GetSystemMenu(IntPtr hwnd, bool revert);

    [DllImport("user32.dll")]
    private static extern int EnableMenuItem(IntPtr menu, uint item, uint flags);

    /// <summary>Marshals session progress (raised on worker threads) to the window.</summary>
    private sealed class WindowProgress(MainWindow window) : IInstallProgress
    {
        private readonly Stopwatch sinceCopyUpdate = Stopwatch.StartNew();

        public void Step(InstallStep step, StepState state) => window.Dispatcher.BeginInvoke(() =>
        {
            if (window.steps.FirstOrDefault(s => s.Step == step) is { } item)
                item.State = state;
            if (state == StepState.Running)
            {
                window.InstallBar.IsIndeterminate = true;
                window.StatusText.Text = InstallerText.StepStatus(step);
            }
        });

        public void Copy(long copied, long total)
        {
            if (copied != 0 && copied != total && sinceCopyUpdate.ElapsedMilliseconds < 80)
                return;
            sinceCopyUpdate.Restart();
            window.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                window.InstallBar.IsIndeterminate = false;
                window.InstallBar.Value = total == 0 ? 1 : (double)copied / total;
                window.StatusText.Text = InstallerText.CopyStatus(copied, total);
            });
        }
    }
}
