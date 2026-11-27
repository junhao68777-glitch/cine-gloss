namespace CineGloss.Presentation.Threading;

public interface IUiDispatcher
{
    void Post(Action action);
}
