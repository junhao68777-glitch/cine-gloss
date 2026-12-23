using Android.Content;
using Android.Views;
using Android.Widget;
using CineGloss.App.Android.Playback;
using CineGloss.App.Android.Ui.Theme;

namespace CineGloss.App.Android.Player;

internal sealed class VideoSurfaceLayout : FrameLayout
{
    private readonly SurfaceView surface;
    private readonly View? assView;
    private readonly SurfaceCallback callback;
    private double aspect = 16d / 9;

    public VideoSurfaceLayout(Context context, Media3PlaybackEngine engine) : base(context)
    {
        SetBackgroundColor(Palette.Black);
        surface = new SurfaceView(context);
        AddView(surface, new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent, GravityFlags.Center));
        assView = engine.AssSubtitleView;
        if (assView.Parent is ViewGroup parent)
            parent.RemoveView(assView);
        AddView(assView, new LayoutParams(LayoutParams.MatchParent, LayoutParams.MatchParent, GravityFlags.Center));
        callback = new SurfaceCallback(engine);
        surface.Holder!.AddCallback(callback);
        var (width, height, pixelRatio) = engine.VideoSize;
        SetVideoSize(width, height, pixelRatio);
    }

    public bool Landscape { get; set; }

    public void SetVideoSize(int width, int height, float pixelRatio)
    {
        if (width <= 0 || height <= 0)
            return;

        var next = width * (double)(float.IsFinite(pixelRatio) && pixelRatio > 0 ? pixelRatio : 1) / height;
        if (Math.Abs(next - aspect) < 0.001)
            return;
        aspect = next;
        RequestLayout();
    }

    public void Release()
    {
        callback.Detach();
        surface.Holder?.RemoveCallback(callback);
        callback.Dispose();
        if (assView is not null && assView.Parent == this)
            RemoveView(assView);
    }

    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        var width = MeasureSpec.GetSize(widthMeasureSpec);
        var availableHeight = MeasureSpec.GetSize(heightMeasureSpec);
        var height = Landscape ? availableHeight : Math.Min(availableHeight, (int)Math.Round(width / aspect));
        base.OnMeasure(widthMeasureSpec, MeasureSpec.MakeMeasureSpec(height, MeasureSpecMode.Exactly));

        var videoWidth = Math.Min(width, (int)Math.Round(height * aspect));
        var videoHeight = Math.Min(height, (int)Math.Round(width / aspect));
        var vwSpec = MeasureSpec.MakeMeasureSpec(videoWidth, MeasureSpecMode.Exactly);
        var vhSpec = MeasureSpec.MakeMeasureSpec(videoHeight, MeasureSpecMode.Exactly);
        surface.Measure(vwSpec, vhSpec);
        assView?.Measure(vwSpec, vhSpec);
    }

    private sealed class SurfaceCallback(Media3PlaybackEngine engine) : Java.Lang.Object, ISurfaceHolderCallback
    {
        private bool attached;

        public void SurfaceCreated(ISurfaceHolder holder)
        {
            engine.AttachSurfaceHolder(holder);
            attached = true;
        }

        public void SurfaceChanged(ISurfaceHolder holder, global::Android.Graphics.Format format, int width, int height) { }
        public void SurfaceDestroyed(ISurfaceHolder holder) => Detach();

        public void Detach()
        {
            if (!attached)
                return;
            engine.AttachSurfaceHolder(null);
            attached = false;
        }
    }
}
