using Android.OS;
using CineGloss.Presentation.Threading;

namespace CineGloss.App.Android.Threading;

internal sealed class MainThreadUiDispatcher : IUiDispatcher, IDisposable
{
    private readonly Handler handler = new(Looper.MainLooper!);

    public void Post(Action action)
    {
        if (Looper.MyLooper() == Looper.MainLooper)
            action();
        else
            handler.Post(action);
    }

    public void Dispose() => handler.Dispose();
}
