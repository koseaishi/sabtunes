namespace Sabtunes.App.Controls;

/// <summary>A name beside a scroll bar as it is drawn in one frame.</summary>
/// <param name="Group">Which group, counted from 0.</param>
/// <param name="Y">Its middle, from the top of the bar.</param>
/// <param name="Opacity">How strongly it shows, from 0 to 1.</param>
internal sealed record GuideName(int Group, double Y, double Opacity);
