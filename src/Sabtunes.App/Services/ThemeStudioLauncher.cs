using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Sabtunes.App.ViewModels.Studio;
using Sabtunes.App.Views.Studio;

namespace Sabtunes.App.Services;

/// <summary>
/// Opens the Theme Studio, or brings it forward if it is already open.
/// </summary>
public sealed class ThemeStudioLauncher
{
    private const double EdgeMargin = 24;
    private const double TopOffset = 90;

    private readonly IServiceProvider _services;
    private ThemeStudioWindow? _window;

    public ThemeStudioLauncher(IServiceProvider services)
    {
        _services = services;
    }

    /// <summary>Shows the studio over the right-hand side of <paramref name="owner"/>.</summary>
    /// <param name="owner">The main window.</param>
    public void Show(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        if (_window is { } open)
        {
            if (open.WindowState == WindowState.Minimized)
            {
                open.WindowState = WindowState.Normal;
            }

            open.Activate();
            return;
        }

        var viewModel = _services.GetRequiredService<ThemeStudioViewModel>();
        var window = new ThemeStudioWindow(viewModel) { Owner = owner };
        PlaceOver(window, owner);
        window.Closed += (_, _) =>
        {
            viewModel.Dispose();
            _window = null;
        };

        _window = window;
        window.Show();
    }

    private static void PlaceOver(Window window, Window owner)
    {
        var bounds = owner.WindowState == WindowState.Normal
            ? new Rect(owner.Left, owner.Top, owner.ActualWidth, owner.ActualHeight)
            : SystemParameters.WorkArea;
        window.Left = Math.Max(bounds.Left, bounds.Right - window.Width - EdgeMargin);
        window.Top = bounds.Top + TopOffset;
        window.Height = Math.Min(window.Height, Math.Max(window.MinHeight, bounds.Height - TopOffset - EdgeMargin));
    }
}
