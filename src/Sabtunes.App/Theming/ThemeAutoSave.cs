using System.Windows.Threading;
using Sabtunes.Core.Application.Appearance;

namespace Sabtunes.App.Theming;

/// <summary>
/// Stores the theme in use shortly after edits stop, so nothing is lost if the app is closed or crashes.
/// </summary>
public sealed class ThemeAutoSave
{
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(1);

    private readonly ThemeService _themeService;
    private readonly DispatcherTimer _timer;

    public ThemeAutoSave(ThemeService themeService)
    {
        _themeService = themeService;
        _timer = new DispatcherTimer { Interval = QuietPeriod };
        _timer.Tick += OnTick;
    }

    /// <summary>Starts watching for edits. Call on the UI thread.</summary>
    public void Start() => _themeService.ThemeChanged += OnThemeChanged;

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        // Restart: a drag produces many edits; store once it settles.
        _timer.Stop();
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _timer.Stop();
        _themeService.SaveActive();
    }
}
