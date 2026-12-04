using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace StrongholdTracker.Views;

/// <summary>Visible if the value is not null, otherwise collapsed.</summary>
public sealed class NotNullToVisibilityConverter : IValueConverter
{
    public static NotNullToVisibilityConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is null ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
