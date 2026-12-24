using System.Text.Json;
using Android.Content;
using Android.Runtime;
using CineGloss.App.Android.LocalFiles;
using CineGloss.Core.Library;

namespace CineGloss.App.Android.Playback.Probe;

internal sealed class Media3MediaProber(Context context, SafLocalFileAccess files) : IMediaProber
{
    private const long StageTimeoutMs = 30_000;
    private const int MaxFrameHeight = 540;
    private const int TrackTypeAudio = 1;
    private const int TrackTypeVideo = 2;
    private const int TrackTypeText = 3;

    public int Version => 1;

    public Task<MediaProbeResult?> ProbeAsync(string path, string frameFile, CancellationToken ct) =>
        Task.Run(() => ProbeSync(path, frameFile, ct), ct);

    public Task<long?> CaptureFrameTimestampAsync(string path, string frameFile, long positionMs, int height, CancellationToken ct) =>
        Task.Run(() => CaptureTimestampSync(path, frameFile, positionMs, height, ct), ct);

    private MediaProbeResult? ProbeSync(string path, string frameFile, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var uri = files.ResolveUri(path) ?? throw new MediaUnavailableException();
        EnsureReadable(path);

        using var bridge = ProbeBridgeHandle.Create(context, uri.ToString()!);
        using var registration = ct.Register(bridge.Cancel);

        string tracksJson;
        try
        {
            tracksJson = bridge.Tracks(StageTimeoutMs);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            if (ct.IsCancellationRequested)
                throw new OperationCanceledException(ct);
            if (files.Find(path) is null)
                throw new MediaUnavailableException();
            return null;
        }

        var (tracks, duration) = ParseTracks(tracksJson);
        var tech = ContainerTracks.ToTechInfo(tracks, duration);
        if (tech is null)
            return null;

        ct.ThrowIfCancellationRequested();

        var positionMs = tech.Duration is { TotalMilliseconds: > 0 } d
            ? (long)(d.TotalMilliseconds * 0.1)
            : 0L;
        var targetHeight = tech.Height is > 0 and < MaxFrameHeight
            ? tech.Height.Value
            : MaxFrameHeight;

        var fullFrame = Path.GetFullPath(frameFile);
        Directory.CreateDirectory(Path.GetDirectoryName(fullFrame)!);
        var tempFile = FormattableString.Invariant($"{fullFrame}.{Guid.NewGuid():N}.tmp");
        var frameWritten = false;
        try
        {
            _ = bridge.Frame(positionMs, targetHeight, tempFile, StageTimeoutMs);
            if (ct.IsCancellationRequested)
                throw new OperationCanceledException(ct);
            if (File.Exists(tempFile) && new FileInfo(tempFile).Length > 0)
            {
                File.Move(tempFile, fullFrame, overwrite: true);
                frameWritten = true;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            if (ct.IsCancellationRequested)
                throw new OperationCanceledException(ct);
            if (files.Find(path) is null)
                throw new MediaUnavailableException();
            frameWritten = false;
        }
        finally
        {
            TryDelete(tempFile);
        }

        return new MediaProbeResult(tech, frameWritten);
    }

    private long? CaptureTimestampSync(string path, string frameFile, long positionMs, int height, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var uri = files.ResolveUri(path) ?? throw new MediaUnavailableException();
        EnsureReadable(path);

        using var bridge = ProbeBridgeHandle.Create(context, uri.ToString()!);
        using var registration = ct.Register(bridge.Cancel);
        var tempFile = FormattableString.Invariant($"{Path.GetFullPath(frameFile)}.{Guid.NewGuid():N}.tmp");
        Directory.CreateDirectory(Path.GetDirectoryName(tempFile)!);
        try
        {
            var actualMs = bridge.Frame(positionMs, height, tempFile, StageTimeoutMs);
            if (ct.IsCancellationRequested)
                throw new OperationCanceledException(ct);
            if (File.Exists(tempFile) && new FileInfo(tempFile).Length > 0)
                File.Move(tempFile, frameFile, overwrite: true);
            return actualMs;
        }
        finally
        {
            TryDelete(tempFile);
        }
    }

    private void EnsureReadable(string path)
    {
        try
        {
            using var stream = files.OpenRead(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or IOException or UnauthorizedAccessException or Java.Lang.Exception)
        {
            throw new MediaUnavailableException();
        }
    }

    internal static (IReadOnlyList<ContainerTrack> Tracks, TimeSpan? Duration) ParseTracks(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return ([], null);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        TimeSpan? duration = null;
        if (root.TryGetProperty("durationMs", out var durationEl) && durationEl.TryGetInt64(out var durationMs) && durationMs > 0)
            duration = TimeSpan.FromMilliseconds(durationMs);

        var list = new List<ContainerTrack>();
        if (root.TryGetProperty("tracks", out var tracksEl) && tracksEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in tracksEl.EnumerateArray())
            {
                var type = ReadInt(item, "type") ?? -1;
                var kind = type switch
                {
                    TrackTypeVideo => ContainerTrackKind.Video,
                    TrackTypeAudio => ContainerTrackKind.Audio,
                    TrackTypeText => ContainerTrackKind.Text,
                    _ => ContainerTrackKind.Other
                };
                var mime = ReadString(item, "mime");
                var width = PositiveOrNull(ReadInt(item, "width"));
                var height = PositiveOrNull(ReadInt(item, "height"));
                var transfer = ReadInt(item, "transfer");
                if (transfer is < 0)
                    transfer = null;
                var channels = PositiveOrNull(ReadInt(item, "channels"));
                var language = ReadString(item, "language");
                list.Add(new ContainerTrack(kind, mime, width, height, transfer, channels, language));
            }
        }

        return (list, duration);
    }

    private static int? PositiveOrNull(int? value) => value is > 0 ? value : null;

    private static int? ReadInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out var value)
            ? value
            : null;

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed class ProbeBridgeHandle : IDisposable
    {
        private static readonly object InitGate = new();
        private static IntPtr bridgeClass;
        private static IntPtr ctorMethod;
        private static IntPtr tracksMethod;
        private static IntPtr frameMethod;
        private static IntPtr cancelMethod;

        private IntPtr instance;
        private bool disposed;

        private ProbeBridgeHandle(IntPtr instance) => this.instance = instance;

        public static ProbeBridgeHandle Create(Context context, string uri)
        {
            EnsureMembers();
            var uriRef = JNIEnv.NewString(uri);
            try
            {
                var args = new JValue[2];
                args[0] = new JValue(context.Handle);
                args[1] = new JValue(uriRef);
                var local = JNIEnv.NewObject(bridgeClass, ctorMethod, args);
                ThrowIfJavaException("create");
                if (local == IntPtr.Zero)
                    throw new InvalidOperationException("ProbeBridge constructor returned null.");
                var global = JNIEnv.NewGlobalRef(local);
                JNIEnv.DeleteLocalRef(local);
                return new ProbeBridgeHandle(global);
            }
            finally
            {
                JNIEnv.DeleteLocalRef(uriRef);
            }
        }

        public string Tracks(long timeoutMs)
        {
            var local = JNIEnv.CallObjectMethod(instance, tracksMethod, new JValue(timeoutMs));
            ThrowIfJavaException("tracks");
            if (local == IntPtr.Zero)
                throw new InvalidOperationException("ProbeBridge.tracks returned null.");
            try
            {
                return JNIEnv.GetString(local, JniHandleOwnership.DoNotTransfer) ?? string.Empty;
            }
            finally
            {
                JNIEnv.DeleteLocalRef(local);
            }
        }

        public long Frame(long positionMs, int height, string jpegPath, long timeoutMs)
        {
            var pathRef = JNIEnv.NewString(jpegPath);
            try
            {
                var args = new JValue[4];
                args[0] = new JValue(positionMs);
                args[1] = new JValue(height);
                args[2] = new JValue(pathRef);
                args[3] = new JValue(timeoutMs);
                var result = JNIEnv.CallLongMethod(instance, frameMethod, args);
                ThrowIfJavaException("frame");
                return result;
            }
            finally
            {
                JNIEnv.DeleteLocalRef(pathRef);
            }
        }

        public void Cancel()
        {
            if (disposed || instance == IntPtr.Zero)
                return;
            JNIEnv.CallVoidMethod(instance, cancelMethod);
            var ex = JNIEnv.ExceptionOccurred();
            if (ex != IntPtr.Zero)
            {
                JNIEnv.ExceptionClear();
                JNIEnv.DeleteLocalRef(ex);
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            if (instance != IntPtr.Zero)
            {
                JNIEnv.DeleteGlobalRef(instance);
                instance = IntPtr.Zero;
            }
        }

        private static void ThrowIfJavaException(string stage)
        {
            var ex = JNIEnv.ExceptionOccurred();
            if (ex == IntPtr.Zero)
                return;
            JNIEnv.ExceptionClear();
            JNIEnv.DeleteLocalRef(ex);
            throw new IOException($"ProbeBridge.{stage} failed.");
        }

        private static void EnsureMembers()
        {
            lock (InitGate)
            {
                if (bridgeClass != IntPtr.Zero)
                    return;
                // JNIEnv.FindClass returns a global reference in .NET for Android; do not DeleteLocalRef it.
                bridgeClass = JNIEnv.FindClass("com/cinegloss/app/ProbeBridge");
                if (bridgeClass == IntPtr.Zero)
                    throw new InvalidOperationException("ProbeBridge class not found.");
                ctorMethod = JNIEnv.GetMethodID(bridgeClass, "<init>", "(Landroid/content/Context;Ljava/lang/String;)V");
                tracksMethod = JNIEnv.GetMethodID(bridgeClass, "tracks", "(J)Ljava/lang/String;");
                frameMethod = JNIEnv.GetMethodID(bridgeClass, "frame", "(JILjava/lang/String;J)J");
                cancelMethod = JNIEnv.GetMethodID(bridgeClass, "cancel", "()V");
            }
        }
    }
}
