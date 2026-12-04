using System.Globalization;

namespace StrongholdTracker.Web;

/// <summary>German number formatting. The app runs with invariant globalization, so the format is explicit.</summary>
public static class Format
{
    private static readonly NumberFormatInfo German = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ",",
        NegativeSign = "-",
    };

    public static string N0(double value) => value.ToString("N0", German);

    public static string F1(double value) => value.ToString("0.0", German);

    /// <summary>Invariant number for SVG attributes.</summary>
    public static string Svg(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
