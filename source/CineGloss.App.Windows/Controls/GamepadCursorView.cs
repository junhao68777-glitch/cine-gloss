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
    private readonly SolidColorBrush free = new(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF));
    private readonly SolidColorBrush snapped = new(Color.FromArgb(0xFF, 0x4C, 0x7D, 0xFF));

    public GamepadCursorView()
    {
        Width = Height = Radius * 2;
        Content = circle = new Ellipse { Stroke = new SolidColorBrush(Colors.Black), StrokeThickness = 1 };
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

        circle.Fill = cursor.Snapped is null ? free : snapped;
        Canvas.SetLeft(this, cursor.X - Radius);
        Canvas.SetTop(this, cursor.Y - Radius);
        Visibility = Visibility.Visible;
    }
}
