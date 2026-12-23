using System.Globalization;

namespace Sabtunes.Core.Application.Appearance;

/// <summary>
/// An sRGB colour with alpha, as theme files store it.
/// </summary>
/// <param name="A">Alpha, 0 (clear) to 255 (solid).</param>
/// <param name="R">Red, 0 to 255.</param>
/// <param name="G">Green, 0 to 255.</param>
/// <param name="B">Blue, 0 to 255.</param>
public readonly record struct ThemeColor(byte A, byte R, byte G, byte B)
{
    private const double MaxChannel = 255;
    private const double DegreesPerTurn = 360;
    private const double DegreesPerSector = 60;

    /// <summary>
    /// Reads <c>#RGB</c>, <c>#RRGGBB</c>, <c>#AARRGGBB</c>, <c>rgb(r, g, b)</c> or <c>rgba(r, g, b, a)</c>
    /// (alpha 0 to 1). The leading <c>#</c> is optional.
    /// </summary>
    /// <param name="text">The colour text.</param>
    /// <param name="color">The colour read.</param>
    /// <returns><see langword="true"/> when the text is a colour.</returns>
    public static bool TryParse(string? text, out ThemeColor color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var value = text.Trim();
        return value.StartsWith("rgb", StringComparison.OrdinalIgnoreCase)
            ? TryParseFunction(value, out color)
            : TryParseHex(value.TrimStart('#'), out color);
    }

    /// <summary>Creates a colour from hue, saturation and value (brightness).</summary>
    /// <param name="hue">Hue in degrees, 0 to 360.</param>
    /// <param name="saturation">Saturation, 0 to 1.</param>
    /// <param name="value">Brightness, 0 to 1.</param>
    /// <param name="alpha">Alpha, 0 to 255.</param>
    /// <returns>The colour.</returns>
    public static ThemeColor FromHsv(double hue, double saturation, double value, byte alpha = byte.MaxValue)
    {
        hue = ((hue % DegreesPerTurn) + DegreesPerTurn) % DegreesPerTurn;
        saturation = Math.Clamp(saturation, 0, 1);
        value = Math.Clamp(value, 0, 1);

        var chroma = value * saturation;
        var x = chroma * (1 - Math.Abs((hue / DegreesPerSector % 2) - 1));
        var m = value - chroma;
        var (r, g, b) = (int)(hue / DegreesPerSector) switch
        {
            0 => (chroma, x, 0d),
            1 => (x, chroma, 0d),
            2 => (0d, chroma, x),
            3 => (0d, x, chroma),
            4 => (x, 0d, chroma),
            _ => (chroma, 0d, x),
        };

        return new ThemeColor(alpha, ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    /// <summary>Gets the colour as hue (degrees), saturation and value (0 to 1).</summary>
    /// <returns>The hue, saturation and value.</returns>
    public (double Hue, double Saturation, double Value) ToHsv()
    {
        var r = R / MaxChannel;
        var g = G / MaxChannel;
        var b = B / MaxChannel;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;

        double hue;
        if (delta == 0)
        {
            hue = 0;
        }
        else if (max == r)
        {
            hue = DegreesPerSector * (((g - b) / delta) % 6);
        }
        else if (max == g)
        {
            hue = DegreesPerSector * (((b - r) / delta) + 2);
        }
        else
        {
            hue = DegreesPerSector * (((r - g) / delta) + 4);
        }

        return ((hue + DegreesPerTurn) % DegreesPerTurn, max == 0 ? 0 : delta / max, max);
    }

    /// <summary>Gets the same colour with another alpha.</summary>
    /// <param name="alpha">The new alpha, 0 to 255.</param>
    /// <returns>The colour.</returns>
    public ThemeColor WithAlpha(byte alpha) => this with { A = alpha };

    /// <summary>Formats the colour as <c>#RRGGBB</c>, or <c>#AARRGGBB</c> when it is not solid.</summary>
    /// <returns>The hex text.</returns>
    public override string ToString() =>
        A == byte.MaxValue
            ? string.Create(CultureInfo.InvariantCulture, $"#{R:X2}{G:X2}{B:X2}")
            : string.Create(CultureInfo.InvariantCulture, $"#{A:X2}{R:X2}{G:X2}{B:X2}");

    private static byte ToByte(double channel) => (byte)Math.Round(Math.Clamp(channel, 0, 1) * MaxChannel);

    private static bool TryParseHex(string hex, out ThemeColor color)
    {
        color = default;
        if (!uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        switch (hex.Length)
        {
            case 3:
                // #RGB doubles each digit: #F80 is #FF8800.
                color = new ThemeColor(
                    byte.MaxValue,
                    (byte)(((number >> 8) & 0xF) * 0x11),
                    (byte)(((number >> 4) & 0xF) * 0x11),
                    (byte)((number & 0xF) * 0x11));
                return true;
            case 6:
                color = new ThemeColor(byte.MaxValue, (byte)(number >> 16), (byte)(number >> 8), (byte)number);
                return true;
            case 8:
                color = new ThemeColor((byte)(number >> 24), (byte)(number >> 16), (byte)(number >> 8), (byte)number);
                return true;
            default:
                return false;
        }
    }

    private static bool TryParseFunction(string text, out ThemeColor color)
    {
        color = default;
        var open = text.IndexOf('(', StringComparison.Ordinal);
        var close = text.LastIndexOf(')');
        if (open < 0 || close <= open)
        {
            return false;
        }

        var parts = text[(open + 1)..close].Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length is not (3 or 4)
            || !TryChannel(parts[0], out var r)
            || !TryChannel(parts[1], out var g)
            || !TryChannel(parts[2], out var b))
        {
            return false;
        }

        var alpha = byte.MaxValue;
        if (parts.Length == 4)
        {
            if (!double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var a) || a is < 0 or > 1)
            {
                return false;
            }

            alpha = ToByte(a);
        }

        color = new ThemeColor(alpha, r, g, b);
        return true;
    }

    private static bool TryChannel(string text, out byte channel) =>
        byte.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out channel);
}
