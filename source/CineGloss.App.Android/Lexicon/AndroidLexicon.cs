using System.Diagnostics;
using Android.Content;
using Android.OS;
using CineGloss.Core.Abstractions;
using CineGloss.Core.Lexicon;
using CineGloss.Infrastructure.Lexicon;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.Lexicon;

internal enum LexiconState { Preparing, Ready, Unavailable }

internal sealed class AndroidLexicon(
    Context context,
    string directory,
    IUiDispatcher dispatcher,
    IAppLog log) : IDisposable
{
    public const string PreparingText = "词典正在准备";
    public const string NotEnoughSpaceText = "存储空间不足，查词不可用";
    public const string FailedText = "词典解压失败，查词不可用";

    private readonly object gate = new();
    private CancellationTokenSource? cts;
    private Task? runningTask;
    private SqliteLexiconStore? store;
    private bool started;
    private bool disposed;

    public LexiconState State { get; private set; } = LexiconState.Preparing;
    public ILexicon? Lexicon { get; private set; }
    public string? UnavailableText { get; private set; } = PreparingText;
    public event EventHandler? Changed;

    public Task WhenSettledAsync()
    {
        if (State != LexiconState.Preparing)
            return Task.CompletedTask;

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler? handler = null;
        handler = (_, _) =>
        {
            if (State != LexiconState.Preparing)
            {
                Changed -= handler;
                tcs.TrySetResult();
            }
        };
        Changed += handler;
        if (State != LexiconState.Preparing)
        {
            Changed -= handler;
            tcs.TrySetResult();
        }
        return tcs.Task;
    }

    public void Start()
    {
        CancellationToken token;
        lock (gate)
        {
            if (started || disposed)
                return;
            started = true;
            cts = new CancellationTokenSource();
            token = cts.Token;
            runningTask = Task.Run(() => RunAsync(slow: false, token), token);
        }
    }

#if CINEGLOSS_SELFTEST
    public void RestartSlow()
    {
        CancellationToken token;
        Task? previousTask;
        SqliteLexiconStore? oldStore;
        lock (gate)
        {
            if (disposed)
                return;
            started = true;
            previousTask = runningTask;
            cts?.Cancel();
            cts?.Dispose();
            cts = new CancellationTokenSource();
            token = cts.Token;
            oldStore = store;
            store = null;
        }

        State = LexiconState.Preparing;
        Lexicon = null;
        UnavailableText = PreparingText;
        Changed?.Invoke(this, EventArgs.Empty);

        log.Write("lexicon.install", "started=slow");
        var next = Task.Run(async () =>
        {
            if (previousTask is not null)
            {
                try { await previousTask.ConfigureAwait(false); }
                catch { /* Previous attempt cancelled or failed. */ }
            }
            oldStore?.Dispose();
            TryDeleteAll();
            await RunAsync(slow: true, token).ConfigureAwait(false);
        }, token);
        lock (gate)
        {
            runningTask = next;
        }
    }

    private void TryDeleteAll()
    {
        try
        {
            if (!Directory.Exists(directory))
                return;
            foreach (var file in Directory.EnumerateFiles(directory))
                File.Delete(file);
        }
        catch
        {
            // Ignore cleanup errors during selftest restart.
        }
    }
#endif

    public void Dispose()
    {
        SqliteLexiconStore? toDispose;
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            cts?.Cancel();
            cts?.Dispose();
            cts = null;
            toDispose = store;
            store = null;
        }
        toDispose?.Dispose();
    }

    private async Task RunAsync(bool slow, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        PackedLexiconInfo info;
        try
        {
            var assets = context.Assets!;
            using var infoStream = assets.Open("dict/dict.info");
            using var reader = new StreamReader(infoStream);
            info = PackedLexiconInfo.Parse(await reader.ReadToEndAsync(ct).ConfigureAwait(false));
        }
        catch (System.OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            log.Write("lexicon.install", $"result=info_error ms={sw.ElapsedMilliseconds} bytes=0 reason={ex.GetType().Name}");
            Publish(LexiconState.Unavailable, null, null, FailedText, ct);
            return;
        }

        PackedLexiconResult result;
        try
        {
            result = await PackedLexiconInstaller.InstallAsync(
                info,
                () => OpenAssetStream(slow),
                directory,
                () => new StatFs(directory).AvailableBytes,
                ct).ConfigureAwait(false);
        }
        catch (System.OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }
        catch (IOException)
        {
            log.Write("lexicon.install", $"result=io_error ms={sw.ElapsedMilliseconds} bytes={info.Bytes}");
            Publish(LexiconState.Unavailable, null, null, FailedText, ct);
            return;
        }
        catch (Exception ex)
        {
            log.Write("lexicon.install", $"result=error ms={sw.ElapsedMilliseconds} bytes={info.Bytes} reason={ex.GetType().Name}");
            Publish(LexiconState.Unavailable, null, null, FailedText, ct);
            return;
        }

        var resultName = result switch
        {
            PackedLexiconResult.AlreadyInstalled => "already_installed",
            PackedLexiconResult.Installed => "installed",
            PackedLexiconResult.NotEnoughSpace => "not_enough_space",
            _ => "corrupt"
        };
        log.Write("lexicon.install", $"result={resultName} ms={sw.ElapsedMilliseconds} bytes={info.Bytes}");

        if (result is not (PackedLexiconResult.Installed or PackedLexiconResult.AlreadyInstalled))
        {
            var text = result == PackedLexiconResult.NotEnoughSpace ? NotEnoughSpaceText : FailedText;
            Publish(LexiconState.Unavailable, null, null, text, ct);
            return;
        }

        var opened = SqliteLexiconStore.TryOpen(Path.Combine(directory, info.FileName), log);
        if (opened is null)
        {
            Publish(LexiconState.Unavailable, null, null, FailedText, ct);
            return;
        }

        if (ct.IsCancellationRequested)
        {
            opened.Dispose();
            return;
        }

        Publish(LexiconState.Ready, opened, new StoreLexicon(opened), null, ct);
    }

    private Stream OpenAssetStream(bool slow)
    {
        var stream = context.Assets!.Open("dict/dict.bin");
#if CINEGLOSS_SELFTEST
        if (slow)
            return new ThrottledStream(stream, TimeSpan.FromSeconds(10));
#endif
        return stream;
    }

    private void Publish(LexiconState state, SqliteLexiconStore? opened, ILexicon? lexicon, string? unavailableText, CancellationToken ct)
    {
        dispatcher.Post(() =>
        {
            lock (gate)
            {
                if (disposed || ct.IsCancellationRequested)
                {
                    opened?.Dispose();
                    return;
                }
                store?.Dispose();
                store = opened;
            }
            State = state;
            Lexicon = lexicon;
            UnavailableText = unavailableText;
            Changed?.Invoke(this, EventArgs.Empty);
        });
    }

#if CINEGLOSS_SELFTEST
    private sealed class ThrottledStream(Stream inner, TimeSpan targetDuration) : Stream
    {
        private readonly Stopwatch elapsed = Stopwatch.StartNew();
        private long totalRead;
        private const long EstimatedCompressedBytes = 22L * 1024 * 1024;

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => totalRead; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = inner.Read(buffer, offset, count);
            Throttle(read);
            return read;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read > 0)
            {
                totalRead += read;
                var expectedMs = (double)totalRead / EstimatedCompressedBytes * targetDuration.TotalMilliseconds;
                var delayMs = (int)(expectedMs - elapsed.ElapsedMilliseconds);
                if (delayMs > 0)
                    await Task.Delay(Math.Min(delayMs, 250), cancellationToken).ConfigureAwait(false);
            }
            return read;
        }

        private void Throttle(int read)
        {
            if (read <= 0)
                return;
            totalRead += read;
            var expectedMs = (double)totalRead / EstimatedCompressedBytes * targetDuration.TotalMilliseconds;
            var delayMs = (int)(expectedMs - elapsed.ElapsedMilliseconds);
            if (delayMs > 0)
                Thread.Sleep(Math.Min(delayMs, 250));
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                inner.Dispose();
            base.Dispose(disposing);
        }
    }
#endif
}
