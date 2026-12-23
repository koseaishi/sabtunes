using System.Globalization;

namespace Sabtunes.Core.Application.Appearance;

/// <summary>
/// A named set of values for every <see cref="ThemeCatalog"/> parameter. Immutable: edits return a new theme.
/// </summary>
public sealed class Theme
{
    /// <summary>The name of the theme made of catalog defaults.</summary>
    public const string DefaultName = "Sabtunes Dark";

    private readonly Dictionary<string, string> _values;

    /// <summary>Initializes a new instance of the <see cref="Theme"/> class.</summary>
    /// <param name="name">The theme's name.</param>
    /// <param name="values">
    /// Values by parameter key. Missing keys take the default, unknown keys are dropped and every value is
    /// normalized (see <see cref="ThemeCatalog.Normalize"/>).
    /// </param>
    public Theme(string name, IReadOnlyDictionary<string, string>? values = null)
    {
        Name = string.IsNullOrWhiteSpace(name) ? DefaultName : name.Trim();
        _values = new Dictionary<string, string>(ThemeCatalog.Parameters.Count, StringComparer.Ordinal);
        foreach (var parameter in ThemeCatalog.Parameters)
        {
            string? value = null;
            values?.TryGetValue(parameter.Key, out value);
            _values[parameter.Key] = ThemeCatalog.Normalize(parameter, value);
        }
    }

    private Theme(string name, Dictionary<string, string> values)
    {
        Name = name;
        _values = values;
    }

    /// <summary>Gets the theme made of catalog defaults.</summary>
    public static Theme Default { get; } = new(DefaultName);

    /// <summary>Gets the theme's name.</summary>
    public string Name { get; }

    /// <summary>Gets every value by parameter key, in canonical form.</summary>
    public IReadOnlyDictionary<string, string> Values => _values;

    /// <summary>Gets a value in canonical form.</summary>
    /// <param name="key">The parameter key.</param>
    /// <returns>The value.</returns>
    /// <exception cref="KeyNotFoundException">The key is not a theme parameter.</exception>
    public string GetValue(string key) =>
        _values.TryGetValue(key, out var value) ? value : throw new KeyNotFoundException($"'{key}' is not a theme parameter.");

    /// <summary>Gets a colour value.</summary>
    /// <param name="key">The parameter key.</param>
    /// <returns>The colour.</returns>
    public ThemeColor GetColor(string key) =>
        ThemeColor.TryParse(GetValue(key), out var color) ? color : default;

    /// <summary>Gets a number value.</summary>
    /// <param name="key">The parameter key.</param>
    /// <returns>The number.</returns>
    public double GetNumber(string key) => double.Parse(GetValue(key), NumberStyles.Float, CultureInfo.InvariantCulture);

    /// <summary>Gets a toggle value.</summary>
    /// <param name="key">The parameter key.</param>
    /// <returns>The toggle state.</returns>
    public bool GetToggle(string key) => bool.Parse(GetValue(key));

    /// <summary>Returns a copy with one value changed (normalized).</summary>
    /// <param name="key">The parameter key.</param>
    /// <param name="value">The new value.</param>
    /// <returns>The changed theme, or this theme when the value is already set.</returns>
    public Theme With(string key, string value)
    {
        var normalized = ThemeCatalog.Normalize(ThemeCatalog.Get(key), value);
        if (_values[key] == normalized)
        {
            return this;
        }

        return new Theme(Name, new Dictionary<string, string>(_values, StringComparer.Ordinal) { [key] = normalized });
    }

    /// <summary>Returns a copy under another name.</summary>
    /// <param name="name">The new name.</param>
    /// <returns>The renamed theme.</returns>
    public Theme WithName(string name) =>
        new(string.IsNullOrWhiteSpace(name) ? DefaultName : name.Trim(), _values);

    /// <summary>Gets whether every value matches another theme's, ignoring the names.</summary>
    /// <param name="other">The other theme.</param>
    /// <returns><see langword="true"/> when the values match.</returns>
    public bool HasSameValues(Theme other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return ReferenceEquals(_values, other._values)
            || _values.All(pair => other._values.TryGetValue(pair.Key, out var value) && value == pair.Value);
    }
}
