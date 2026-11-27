using CineGloss.Presentation.Threading;

namespace CineGloss.Presentation.Tests.Fakes;

internal sealed class ImmediateDispatcher : IUiDispatcher
{
    public void Post(Action action) => action();
}
