namespace Sabtunes.App.Controls;

/// <summary>
/// What one notch of the wheel scrolls by. Both match what WPF does without smoothing.
/// </summary>
public enum ScrollWheelUnit
{
    /// <summary>A fixed distance, for free-form content and tiles.</summary>
    FixedDistance,

    /// <summary>Rows of the list being scrolled, as many as Windows is set to scroll lines.</summary>
    Row,
}
