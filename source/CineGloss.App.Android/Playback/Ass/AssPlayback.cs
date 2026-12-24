using Android.Content;
using Android.Runtime;
using Android.Views;
using AndroidX.Media3.DataSource;
using AndroidX.Media3.ExoPlayer;
using Java.Interop;

namespace CineGloss.App.Android.Playback.Ass;

internal enum AssRenderMode { OpenGl, Canvas }

internal sealed class AssPlayback : IDisposable
{
    private static readonly object InitGate = new();
    private static IntPtr bridgeClass;
    private static IntPtr createMethod;
    private static IntPtr playerMethod;
    private static IntPtr subtitleViewMethod;
    private static IntPtr redrawMethod;
    private static IntPtr releaseMethod;

    private IntPtr bridgeGlobal;
    private bool disposed;

    public IExoPlayer Player { get; }
    public View SubtitleView { get; }

    private AssPlayback(IntPtr bridgeGlobal, IExoPlayer player, View subtitleView)
    {
        this.bridgeGlobal = bridgeGlobal;
        Player = player;
        SubtitleView = subtitleView;
    }

    public static AssPlayback Create(
        Context context,
        AssRenderMode mode,
        IDataSourceFactory dataSource,
        IRenderersFactory renderers,
        ILoadControl loadControl)
    {
        EnsureMembers();
        var args = new JValue[5];
        args[0] = new JValue(context.Handle);
        args[1] = new JValue(mode == AssRenderMode.OpenGl);
        args[2] = new JValue(((IJavaObject)dataSource).Handle);
        args[3] = new JValue(((IJavaObject)renderers).Handle);
        args[4] = new JValue(((IJavaObject)loadControl).Handle);

        var localBridge = JNIEnv.CallStaticObjectMethod(bridgeClass, createMethod, args);
        if (localBridge == IntPtr.Zero)
            throw new InvalidOperationException("AssBridge.create returned null.");

        var globalBridge = JNIEnv.NewGlobalRef(localBridge);
        JNIEnv.DeleteLocalRef(localBridge);

        var localPlayer = JNIEnv.CallObjectMethod(globalBridge, playerMethod);
        var player = Java.Lang.Object.GetObject<IExoPlayer>(localPlayer, JniHandleOwnership.TransferLocalRef)
            ?? throw new InvalidOperationException("AssBridge.player returned null.");

        var localView = JNIEnv.CallObjectMethod(globalBridge, subtitleViewMethod);
        var view = Java.Lang.Object.GetObject<View>(localView, JniHandleOwnership.TransferLocalRef)
            ?? throw new InvalidOperationException("AssBridge.subtitleView returned null.");

        return new AssPlayback(globalBridge, player, view);
    }

    public void Redraw(long positionUs)
    {
        if (disposed || bridgeGlobal == IntPtr.Zero)
            return;
        JNIEnv.CallVoidMethod(bridgeGlobal, redrawMethod, new JValue(positionUs));
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (bridgeGlobal != IntPtr.Zero)
        {
            JNIEnv.CallVoidMethod(bridgeGlobal, releaseMethod);
            JNIEnv.DeleteGlobalRef(bridgeGlobal);
            bridgeGlobal = IntPtr.Zero;
        }
    }

    private static void EnsureMembers()
    {
        lock (InitGate)
        {
            if (bridgeClass != IntPtr.Zero)
                return;
            // JNIEnv.FindClass returns a global reference in .NET for Android; do not DeleteLocalRef it.
            bridgeClass = JNIEnv.FindClass("com/cinegloss/app/AssBridge");
            if (bridgeClass == IntPtr.Zero)
                throw new InvalidOperationException("AssBridge class not found.");
            createMethod = JNIEnv.GetStaticMethodID(
                bridgeClass,
                "create",
                "(Landroid/content/Context;ZLandroidx/media3/datasource/DataSource$Factory;Landroidx/media3/exoplayer/RenderersFactory;Landroidx/media3/exoplayer/LoadControl;)Lcom/cinegloss/app/AssBridge;");
            playerMethod = JNIEnv.GetMethodID(bridgeClass, "player", "()Landroidx/media3/exoplayer/ExoPlayer;");
            subtitleViewMethod = JNIEnv.GetMethodID(bridgeClass, "subtitleView", "()Landroidx/media3/ui/SubtitleView;");
            redrawMethod = JNIEnv.GetMethodID(bridgeClass, "redraw", "(J)V");
            releaseMethod = JNIEnv.GetMethodID(bridgeClass, "release", "()V");
        }
    }
}
