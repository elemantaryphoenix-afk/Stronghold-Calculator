using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace StrongholdTracker.Views;

/// <summary>
/// Ring colors based on the colorblind-safe Okabe-Ito palette, brightened for a dark background.
/// Neighbouring rings never share a hue family; rings are additionally labelled with their number.
/// </summary>
public static class RingPalette
{
    private static readonly Color[] Colors =
    [
        Color.FromRgb(0xE6, 0x9F, 0x00), // 1 orange
        Color.FromRgb(0x56, 0xB4, 0xE9), // 2 sky blue
        Color.FromRgb(0xF0, 0xE4, 0x42), // 3 yellow
        Color.FromRgb(0xCC, 0x79, 0xA7), // 4 reddish purple
        Color.FromRgb(0x2E, 0xC4, 0xA0), // 5 bluish green
        Color.FromRgb(0xF0, 0x7F, 0x3C), // 6 vermillion
        Color.FromRgb(0x8F, 0xA8, 0xFF), // 7 periwinkle
        Color.FromRgb(0xC8, 0xC8, 0xC8), // 8 light grey
    ];

    public static Color ColorOf(int ringNumber) => Colors[(ringNumber - 1) % Colors.Length];

    public static Color WithAlpha(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);
}

/// <summary>Converts a ring number to its brush.</summary>
public sealed class RingBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var brush = new SolidColorBrush(value is int n ? RingPalette.ColorOf(n) : System.Windows.Media.Colors.Gray);
        brush.Freeze();
        return brush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
