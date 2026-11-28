using System.Globalization;
using System.Text.RegularExpressions;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Computes the WCAG contrast ratio of two colors
/// </summary>
internal static partial class ContrastRatio
{
    #region Constants

    /// <summary>
    /// Offset the WCAG formula adds to both relative luminances
    /// </summary>
    private const double LuminanceOffset = 0.05;

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Match a color written as <c>#RRGGBB</c>
    /// </summary>
    /// <returns>Regular expression</returns>
    [GeneratedRegex("^#[0-9A-Fa-f]{6}$", RegexOptions.None, 5000)]
    private static partial Regex CreateColorPattern();

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Calculate the WCAG contrast ratio of two colors, from 1 (same color) to 21 (black on white)
    /// </summary>
    /// <param name="first">First color as <c>#RRGGBB</c></param>
    /// <param name="second">Second color as <c>#RRGGBB</c></param>
    /// <returns>Contrast ratio</returns>
    internal static double Calculate(string first, string second)
    {
        var firstLuminance = GetRelativeLuminance(first);
        var secondLuminance = GetRelativeLuminance(second);
        var lighter = Math.Max(firstLuminance, secondLuminance);
        var darker = Math.Min(firstLuminance, secondLuminance);

        return (lighter + LuminanceOffset) / (darker + LuminanceOffset);
    }

    /// <summary>
    /// Calculate the WCAG relative luminance of a color
    /// </summary>
    /// <param name="color">Color as <c>#RRGGBB</c></param>
    /// <returns>Relative luminance from 0 to 1</returns>
    private static double GetRelativeLuminance(string color)
    {
        if (CreateColorPattern().IsMatch(color) == false)
        {
            throw new ArgumentException($"The color '{color}' must be written as #RRGGBB", nameof(color));
        }

        var red = GetLinearChannel(color.Substring(1, 2));
        var green = GetLinearChannel(color.Substring(3, 2));
        var blue = GetLinearChannel(color.Substring(5, 2));

        return (0.2126 * red) + (0.7152 * green) + (0.0722 * blue);
    }

    /// <summary>
    /// Convert one sRGB channel to its linear value
    /// </summary>
    /// <param name="hexChannel">Two hexadecimal digits</param>
    /// <returns>Linear channel value from 0 to 1</returns>
    private static double GetLinearChannel(string hexChannel)
    {
        var channel = int.Parse(hexChannel, NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255d;

        return channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
    }

    #endregion // Methods
}