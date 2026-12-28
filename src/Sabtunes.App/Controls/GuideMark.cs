namespace Sabtunes.App.Controls;

/// <summary>A group's name beside a scroll bar.</summary>
/// <param name="Group">Which group, counted from 0.</param>
/// <param name="Y">Where the group starts, from the top of the bar.</param>
internal readonly record struct GuideMark(int Group, double Y);
