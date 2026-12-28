namespace Sabtunes.Core.Application.Appearance;


/// <summary>
/// Describes one thing a theme can change: its key, where it sits in the Theme Studio, its kind and limits.
/// </summary>
public sealed record ThemeParameter
{
    /// <summary>Gets the key used in theme files, e.g. <c>color.accent</c>.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the Theme Studio section (rail button) it belongs to.</summary>
    public required string Section { get; init; }

    /// <summary>Gets the collapsible group inside the section.</summary>
    public required string Group { get; init; }

    /// <summary>Gets the label shown next to the editor.</summary>
    public required string Label { get; init; }

    /// <summary>Gets the kind of value.</summary>
    public required ThemeParameterKind Kind { get; init; }

    /// <summary>Gets the default value, in theme-file form.</summary>
    public required string DefaultValue { get; init; }

    /// <summary>Gets a short help text, shown behind the "?".</summary>
    public string Tip { get; init; } = "";

    /// <summary>Gets the smallest allowed number.</summary>
    public double Minimum { get; init; }

    /// <summary>Gets the largest allowed number.</summary>
    public double Maximum { get; init; }

    /// <summary>Gets the step numbers change by, and snap to unless <see cref="Precision"/> is set.</summary>
    public double Step { get; init; } = 1;

    /// <summary>Gets what values are rounded to when that is finer than <see cref="Step"/>.</summary>
    public double? Precision { get; init; }

    /// <summary>Gets the unit shown after numbers, e.g. "px".</summary>
    public string Unit { get; init; } = "";

    /// <summary>Gets the options of a choice parameter.</summary>
    public IReadOnlyList<ThemeChoice> Choices { get; init; } = [];
}
