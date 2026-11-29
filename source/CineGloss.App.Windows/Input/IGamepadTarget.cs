using Microsoft.UI.Xaml;

namespace CineGloss.App.Windows.Input;

internal interface IGamepadTarget
{
    bool TryConfirm(DependencyObject focused);
    bool TryMore(DependencyObject focused);
}
