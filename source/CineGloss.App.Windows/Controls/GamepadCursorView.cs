using CineGloss.Presentation.Player.Lookup;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace CineGloss.App.Windows.Controls;

public sealed class GamepadCursorView : UserControl
{
    private const double Radius = 9;
    private readonly Ellipse circle;

    public GamepadCursorView()
    {
        Width = Height = Radius * 2;
        Content = circle = new Ellipse { Fill = new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF)), Stroke = new SolidColorBrush(Colors.Black), StrokeThickness = 1 };
        IsHitTestVisible = false;
        Visibility = Visibility.Collapsed;
    }

    public void Update(GamepadCursor? cursor)
    {
        if (cursor is not { IsVisible: true })
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        Canvas.SetLeft(this, cursor.X - Radius);
        Canvas.SetTop(this, cursor.Y - Radius);
        Visibility = Visibility.Visible;
    }
}
