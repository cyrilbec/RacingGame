using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace RacingGame.Launcher;

/// <summary>Petits constructeurs de contrôles partagés par la page Commandes (aucune règle).</summary>
internal static class ControlsUi
{
    public static Button Btn(string text, Action click)
    {
        Button b = new() { Content = text };
        b.Click += (_, _) => click();
        return b;
    }

    public static TextBlock Title(string text) =>
        new() { Text = text, FontSize = 15, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 10, 0, 2) };

    public static StackPanel Row(params Control[] children)
    {
        StackPanel row = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.AddRange(children);
        return row;
    }

    public static TextBlock Label(string text, double width = 0) =>
        new() { Text = text, Width = width > 0 ? width : double.NaN, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
}
