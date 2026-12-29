using Microsoft.Extensions.Logging;

namespace Sabtunes.Core.Application.Appearance;

/// <summary>
/// Owns the theme in use: live edits with undo and redo, presets, saved themes and import/export.
/// Not thread-safe; use it from the UI thread.
/// </summary>
public sealed partial class ThemeService
{
    private readonly IThemeStore _store;
    private readonly ThemeHistory _history;
    private readonly ILogger<ThemeService> _logger;
    private bool _hasUnsavedChanges;

    /// <summary>Initializes a new instance of the <see cref="ThemeService"/> class.</summary>
    /// <param name="store">Where themes are kept.</param>
    /// <param name="timeProvider">The clock that decides which edits merge into one undo step.</param>
    /// <param name="logger">The logger.</param>
    public ThemeService(IThemeStore store, TimeProvider timeProvider, ILogger<ThemeService> logger)
    {
        _store = store;
        _history = new ThemeHistory(timeProvider);
        _logger = logger;
    }

    /// <summary>Raised after <see cref="Current"/> changes.</summary>
    public event EventHandler? ThemeChanged;

    /// <summary>Raised after <see cref="CanUndo"/> or <see cref="CanRedo"/> may have changed.</summary>
    public event EventHandler? HistoryChanged;

    /// <summary>Raised after a theme was saved or deleted.</summary>
    public event EventHandler? SavedThemesChanged;

    /// <summary>Gets the theme in use.</summary>
    public Theme Current { get; private set; } = Theme.Default;

    /// <summary>Gets whether there is an edit to undo.</summary>
    public bool CanUndo => _history.CanUndo;

    /// <summary>Gets whether there is an edit to redo.</summary>
    public bool CanRedo => _history.CanRedo;

    /// <summary>Loads the theme that was in use when the app last closed, or the default.</summary>
    public void Initialize()
    {
        Current = _store.LoadActive() ?? Theme.Default;
        _history.Clear();
        _hasUnsavedChanges = false;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Changes one value, as one undo step (merged with quick edits to the same parameter).</summary>
    /// <param name="key">The parameter key.</param>
    /// <param name="value">The new value; it is normalized.</param>
    public void Set(string key, string value) => Replace(Current.With(key, value), mergeKey: key);

    /// <summary>Changes values that belong together, as one undo step (merged with quick edits to the same ones).</summary>
    /// <param name="values">The parameter keys and their new values.</param>
    public void SetTogether(params (string Key, string Value)[] values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var theme = values.Aggregate(Current, (changed, pair) => changed.With(pair.Key, pair.Value));
        Replace(theme, mergeKey: string.Join(' ', values.Select(pair => pair.Key)));
    }

    /// <summary>Puts one value back to its default.</summary>
    /// <param name="key">The parameter key.</param>
    public void Reset(string key) => Replace(Current.With(key, ThemeCatalog.Get(key).DefaultValue), mergeKey: null);

    /// <summary>Uses a whole theme (a preset, a saved theme, an imported file) as one undo step.</summary>
    /// <param name="theme">The theme.</param>
    public void Use(Theme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        Replace(theme, mergeKey: null);
    }

    /// <summary>Undoes the last edit.</summary>
    public void Undo()
    {
        if (_history.Undo(Current) is { } previous)
        {
            Show(previous);
        }
    }

    /// <summary>Redoes the last undone edit.</summary>
    public void Redo()
    {
        if (_history.Redo(Current) is { } next)
        {
            Show(next);
        }
    }

    /// <summary>Stores the theme in use if it changed since it was last stored.</summary>
    public void SaveActive()
    {
        if (!_hasUnsavedChanges)
        {
            return;
        }

        try
        {
            _store.SaveActive(Current);
            _hasUnsavedChanges = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogActiveThemeNotSaved(ex.Message);
        }
    }

    /// <summary>Loads every saved theme, sorted by name, without using any of them.</summary>
    /// <returns>The saved themes; unreadable files are skipped.</returns>
    public IReadOnlyList<Theme> GetSavedThemes() =>
        _store.LoadAllSaved();

    /// <summary>Loads a saved theme without using it.</summary>
    /// <param name="name">The saved theme's name.</param>
    /// <returns>The theme, or <see langword="null"/> when it does not exist or cannot be read.</returns>
    public Theme? PeekSaved(string name) => _store.LoadSaved(name);

    /// <summary>Saves the theme in use under a name, and keeps using it under that name.</summary>
    /// <param name="name">The name.</param>
    public void SaveAs(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (string.Equals(Current.Name, name, StringComparison.Ordinal))
        {
            _store.Save(Current);
            SavedThemesChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        // The rename is an undo step, so undo never leaves the old values under the new name (or the reverse),
        // and Ctrl+S after an undo saves where the name says.
        var named = Current.WithName(name);
        _store.Save(named);
        Replace(named, mergeKey: null);
        SavedThemesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Uses a saved theme.</summary>
    /// <param name="name">The saved theme's name.</param>
    /// <returns><see langword="false"/> when it no longer exists or cannot be read.</returns>
    public bool OpenSaved(string name)
    {
        if (_store.LoadSaved(name) is not { } theme)
        {
            return false;
        }

        Use(theme);
        return true;
    }

    /// <summary>Deletes a saved theme. The theme in use stays as it is.</summary>
    /// <param name="name">The saved theme's name.</param>
    public void DeleteSaved(string name)
    {
        _store.Delete(name);
        SavedThemesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Uses a theme file from anywhere.</summary>
    /// <param name="path">The file path.</param>
    /// <returns><see langword="false"/> when the file is not a readable theme.</returns>
    public bool Import(string path)
    {
        if (_store.ReadFile(path) is not { } theme)
        {
            return false;
        }

        Use(theme);
        return true;
    }

    /// <summary>Writes the theme in use to a file.</summary>
    /// <param name="path">The file path.</param>
    public void Export(string path) => _store.WriteFile(Current, path);

    private void Replace(Theme theme, string? mergeKey)
    {
        if (ReferenceEquals(theme, Current))
        {
            return;
        }

        _history.Record(Current, mergeKey);
        Show(theme);
    }

    private void Show(Theme theme)
    {
        Current = theme;
        _hasUnsavedChanges = true;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not store the theme in use: {Reason}")]
    private partial void LogActiveThemeNotSaved(string reason);
}
