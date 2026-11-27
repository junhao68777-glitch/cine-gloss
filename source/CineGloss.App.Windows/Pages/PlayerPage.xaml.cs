using System.Diagnostics;
using System.Text.Json;
using CineGloss.App.Windows.Video;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Playback;
using CineGloss.Infrastructure.Mpv;
using CineGloss.Infrastructure.Storage;
using CineGloss.Presentation.Playback;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace CineGloss.App.Windows.Pages;

public sealed partial class PlayerPage : Page
{
    private PlayerSession? session;
    private MpvPlaybackEngine? engine;
    private SwapChainBinder? binder;
    private DisplayHdrMonitor? hdrMonitor;
    private IDisposable? startupObservation;
    private Task? closing;

    public PlayerPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e) => session = (PlayerSession)e.Parameter;

    private void OnPanelLoaded(object sender, RoutedEventArgs e) => StartIfReady();
    private void OnPanelSizeChanged(object sender, SizeChangedEventArgs e) => StartIfReady();

    private async void StartIfReady()
    {
        if (session is not { } opening || engine is not null || !VideoPanel.IsLoaded || VideoPanel.ActualWidth <= 0 || VideoPanel.ActualHeight <= 0)
            return;

        var app = (App)Application.Current;
        var services = app.Services.Provider;
        var log = services.GetRequiredService<IAppLog>();
        var (width, height) = SwapChainBinder.PixelSize(VideoPanel);
        hdrMonitor = new DisplayHdrMonitor(app.MainWindow);
        var active = new MpvPlaybackEngine(WindowsMpvOptions.Create(width, height, hdrMonitor.Current.TargetPeakNits), CreateMpvLog(services));
        engine = active;
        binder = new SwapChainBinder(VideoPanel, active, DispatcherQueue);
        hdrMonitor.Changed += ApplyHdrState;
        ApplyHdrState(hdrMonitor.Current);

        var queue = DispatcherQueue;
        var startup = new StartupObserver(elapsedMs => queue.TryEnqueue(() =>
        {
            if (engine != active)
                return;
            startupObservation?.Dispose();
            startupObservation = null;
            LogStartup(log, active, elapsedMs);
        }));
        startupObservation = active.State.Subscribe(startup);

        try
        {
            startup.Begin();
            await active.OpenAsync(opening.Source, opening.StartAt, CancellationToken.None);
        }
        catch (PlaybackOpenException error) when (engine == active)
        {
            var reason = error.Message.Replace(opening.Source.Identity.Path, "<file>", StringComparison.OrdinalIgnoreCase);
            log.Write("playback.failed", $"reason={reason}");
            var dialog = new ContentDialog { Title = "无法播放这个文件", Content = error.Message, CloseButtonText = "确定", XamlRoot = XamlRoot };
            await dialog.ShowAsync();
            if (engine == active)
                Frame.Navigate(typeof(StartPage));
        }
        catch (PlaybackOpenException) when (engine != active) { }
    }

    private void ApplyHdrState(DisplayHdrState state)
    {
        if (engine is not { } active)
            return;
        active.SetTargetPeak(state.TargetPeakNits);
        var log = ((App)Application.Current).Services.Provider.GetRequiredService<IAppLog>();
        var peak = state.TargetPeakNits is { } nits ? FormattableString.Invariant($"{nits}") : "auto";
        log.Write("display.hdr", FormattableString.Invariant($"enabled={state.IsHdrEnabled} peak={peak} scale={VideoPanel.CompositionScaleX}"));
    }

    private static Action<string, string>? CreateMpvLog(IServiceProvider services)
    {
        if (Environment.GetEnvironmentVariable("CINEGLOSS_MPV_LOG") != "1")
            return null;

        var directory = services.GetRequiredService<AppDataPaths>().LogsDirectory;
        var path = Path.Combine(directory, $"mpv-{DateTime.Now:yyyyMMdd-HHmmss}.log");
        return (prefix, message) =>
        {
            try { File.AppendAllText(path, $"[{prefix}] {message}"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        };
    }

    private static void LogStartup(IAppLog log, MpvPlaybackEngine active, long elapsedMs)
    {
        // Property notifications can arrive after PLAYBACK_RESTART. Query the active video directly.
        var codec = active.GetPropertyString("current-tracks/video/codec") ?? "unknown";
        var width = active.GetPropertyString("video-params/w") ?? "0";
        var height = active.GetPropertyString("video-params/h") ?? "0";
        var hwdec = active.GetPropertyString("hwdec-current") ?? "unknown";
        log.Write("playback.started", FormattableString.Invariant($"ms={elapsedMs} codec={codec} width={width} height={height} hwdec={hwdec}"));
        var (transfer, peak) = ReadTarget(active.GetPropertyString("video-target-params"));
        log.Write("video.target", $"trc={transfer} peak={peak}");
    }

    private static (string Transfer, string Peak) ReadTarget(string? value)
    {
        if (value is null)
            return ("unknown", "unknown");
        try
        {
            using var json = JsonDocument.Parse(value);
            if (json.RootElement.ValueKind == JsonValueKind.Object)
            {
                var transfer = json.RootElement.TryGetProperty("gamma", out var gamma) && gamma.ValueKind == JsonValueKind.String
                    ? gamma.GetString() : null;
                var peak = json.RootElement.TryGetProperty("max-luma", out var luma) && luma.ValueKind == JsonValueKind.Number
                    ? luma.GetRawText() : "unknown";
                return (transfer ?? "unknown", peak);
            }
        }
        catch (JsonException) { }
        return ("unknown", "unknown");
    }

    protected override async void OnNavigatedFrom(NavigationEventArgs e) => await CloseAsync();

    internal Task CloseAsync() => closing ??= CloseCoreAsync();

    private async Task CloseCoreAsync()
    {
        session = null;
        var active = engine;
        engine = null;
        startupObservation?.Dispose();
        startupObservation = null;
        hdrMonitor?.Dispose();
        hdrMonitor = null;
        binder?.Detach();
        binder = null;
        if (active is not null)
            await active.DisposeAsync();
    }

    private sealed class StartupObserver(Action<long> onStarted) : IObserver<PlaybackState>
    {
        private long start;
        private bool reported;

        public void Begin() => Volatile.Write(ref start, Stopwatch.GetTimestamp());
        public void OnNext(PlaybackState state)
        {
            if (reported || !state.HasStarted)
                return;
            reported = true;
            onStarted((long)Stopwatch.GetElapsedTime(Volatile.Read(ref start)).TotalMilliseconds);
        }
        public void OnError(Exception error) { }
        public void OnCompleted() { }
    }
}
