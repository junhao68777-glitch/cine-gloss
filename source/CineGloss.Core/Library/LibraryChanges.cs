namespace CineGloss.Core.Library;

public sealed class LibraryChanges
{
    public event EventHandler? Changed;

    public void Notify() => Changed?.Invoke(this, EventArgs.Empty);
}
