using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Sabtunes.App.Controls;

/// <summary>
/// Centres the digits of a text by what is seen of them. Centring the text itself centres its line, in which a font leaves more
/// room above than below: beside a thin bar the digits then look too low, by another amount in every font.
/// </summary>
public sealed class CentredDigits : Decorator
{
    public CentredDigits()
    {
        // The baseline is put on a whole pixel of the screen below; rounding the text's box as well would move it off again.
        UseLayoutRounding = false;
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        if (Child is not TextBlock text)
        {
            throw new InvalidOperationException($"{nameof(CentredDigits)} needs a text.");
        }

        // Digits are as high as capitals.
        var typeface = new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch);
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
        var baseline = Math.Round((arrangeSize.Height + (typeface.CapsHeight * text.FontSize)) / 2 * scale) / scale;
        text.Arrange(new Rect(0, baseline - text.BaselineOffset, arrangeSize.Width, text.DesiredSize.Height));
        return arrangeSize;
    }
}
