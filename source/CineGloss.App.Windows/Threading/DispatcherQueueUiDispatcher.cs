using CineGloss.Presentation.Threading;
using Microsoft.UI.Dispatching;

namespace CineGloss.App.Windows.Threading;

internal sealed class DispatcherQueueUiDispatcher(DispatcherQueue queue) : IUiDispatcher
{
    public void Post(Action action)
    {
        if (queue.HasThreadAccess)
            action();
        else
            queue.TryEnqueue(() => action());
    }
}
