using Windows.Foundation;

namespace CineGloss.App.Windows.Input;

/// <summary>
/// A page that reacts to pointer movement itself (control bar reveal, word hover). The test input pipe calls it
/// with points in window coordinates (device-independent pixels), because it cannot raise XAML pointer events.
/// </summary>
internal interface ITestPointerHandler
{
    void TestPointerAt(Point inWindow, bool pressed);
    void TestPointerLeft();
}
