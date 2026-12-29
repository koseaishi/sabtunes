using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sabtunes.App.Services;
using Sabtunes.App.ViewModels.Settings;
using Sabtunes.Core.Application.Languages;
using Sabtunes.Core.Application.Scrobbling;

namespace Sabtunes.App.ViewModels.Scrobbling;

/// <summary>
/// Connects a Last.fm profile in two steps: Sabtunes asks for access, then the user allows it in the browser.
/// </summary>
public sealed partial class LastFmViewModel : ObservableObject, IDisposable
{
    // Where Last.fm hands out API keys.
    private static readonly Uri KeyPage = new("https://www.last.fm/api/account/create");

    private readonly ScrobbleService _scrobbling;
    private readonly ILastFmClient _client;
    private readonly IShell _shell;

    // The service reports on a background thread.
    private readonly SynchronizationContext? _uiContext = SynchronizationContext.Current;

    private readonly CancellationTokenSource _closing = new();

    // The access asked for, while the user decides in the browser.
    private (LastFmApp App, string Token)? _request;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    private string _apiKey = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    private string _secret = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConnected))]
    private string? _userName;

    [ObservableProperty]
    private bool _isScrobbling;

    [ObservableProperty]
    private SettingChoice<bool> _mode;

    [ObservableProperty]
    private bool _isAwaitingApproval;

    [ObservableProperty]
    private bool _needsReconnect;

    [ObservableProperty]
    private string _statusText = "";

    public LastFmViewModel(ScrobbleService scrobbling, ILastFmClient client, IShell shell)
    {
        _scrobbling = scrobbling;
        _client = client;
        _shell = shell;
        Modes =
        [
            new SettingChoice<bool>(
                false, Phrase.Of("Batch mode"), Phrase.Of("Songs are sent together, about once an hour. Your profile does not show what is playing.")),
            new SettingChoice<bool>(
                true, Phrase.Of("Now playing mode"), Phrase.Of("Your profile shows what is playing, and each song is sent as soon as it counts.")),
        ];
        _mode = Modes[0];
        _scrobbling.StatusChanged += OnStatusChanged;
        ShowStatus();
    }

    /// <summary>Gets a value indicating whether the user has to bring an API key.</summary>
    public bool NeedsKey => _client.BuiltInApp is null;

    /// <summary>Gets the ways to send plays; the value tells whether it is live.</summary>
    public IReadOnlyList<SettingChoice<bool>> Modes { get; }

    public bool IsConnected => UserName is not null;

    public void Dispose()
    {
        _scrobbling.StatusChanged -= OnStatusChanged;
        _closing.Cancel();
        _closing.Dispose();
    }

    private void OnStatusChanged(object? sender, EventArgs e)
    {
        if (_uiContext is null)
        {
            ShowStatus();
        }
        else
        {
            _uiContext.Post(_ => ShowStatus(), null);
        }
    }

    private void ShowStatus()
    {
        var status = _scrobbling.Status;
        UserName = status.Account?.UserName;
        IsScrobbling = status.Account?.IsEnabled ?? false;
        Mode = ModeFor(status.Account?.IsLive ?? false);
        NeedsReconnect = status.Problem?.Problem == LastFmProblem.Disconnected;

        // The connection steps have their own messages.
        if (IsConnected && !IsAwaitingApproval)
        {
            var waiting = status.WaitingCount == 0
                ? ""
                : Phrase.Count("{0:N0} play is waiting to be sent.", "{0:N0} plays are waiting to be sent.", status.WaitingCount);
            StatusText = string.Join(" ", new[] { status.Problem?.Message ?? "", waiting }.Where(text => text.Length > 0));
        }
    }

    [RelayCommand]
    private void GetKey() => ShowPage(KeyPage);

    private bool CanConnect() => !NeedsKey || HasKey();

    private bool HasKey() => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Secret);

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private Task ConnectAsync() => AskForAccessAsync(_client.BuiltInApp ?? new LastFmApp(ApiKey.Trim(), Secret.Trim()));

    [RelayCommand]
    private Task ReconnectAsync() => _scrobbling.Status.Account is { } account ? AskForAccessAsync(account.App) : Task.CompletedTask;

    private Task AskForAccessAsync(LastFmApp app) => TryAsync(async () =>
    {
        var token = await _client.GetTokenAsync(app, _closing.Token);
        _request = (app, token);
        IsAwaitingApproval = true;
        StatusText = Phrase.Of("Allow Sabtunes in the browser, then come back and press Finish.");
        ShowPage(_client.GetApprovalPage(app, token));
    });

    [RelayCommand]
    private Task FinishAsync() => TryAsync(async () =>
    {
        if (_request is not { } request)
        {
            return;
        }

        var account = await _client.GetAccountAsync(request.App, request.Token, _closing.Token);
        if (_request != request)
        {
            // Started over in the meantime.
            return;
        }

        await _scrobbling.ConnectAsync(account);
        ApiKey = "";
        Secret = "";
        StartOver();
    });

    /// <summary>Goes back to the first step.</summary>
    [RelayCommand]
    private void StartOver()
    {
        _request = null;
        IsAwaitingApproval = false;
        StatusText = "";
        ShowStatus();
    }

    [RelayCommand]
    private async Task DisconnectAsync()
    {
        await _scrobbling.DisconnectAsync();
        StartOver();
    }

    [RelayCommand]
    private Task ToggleScrobblingAsync() => _scrobbling.SetEnabledAsync(IsScrobbling);

    [RelayCommand]
    private Task PickModeAsync(SettingChoice<bool>? mode)
    {
        if (mode is null || mode == Mode)
        {
            return Task.CompletedTask;
        }

        // At once, because saving waits for a request that is under way, and the user may pick again until then.
        Mode = mode;
        return _scrobbling.SetLiveAsync(mode.Value);
    }

    private SettingChoice<bool> ModeFor(bool isLive) => Modes.First(mode => mode.Value == isLive);

    private void ShowPage(Uri page)
    {
        if (!_shell.OpenWebPage(page))
        {
            StatusText = Phrase.Of("The browser did not open.");
        }
    }

    private async Task TryAsync(Func<Task> step)
    {
        StatusText = "";
        try
        {
            await step();
        }
        catch (LastFmException ex)
        {
            StatusText = ex.Message;
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested)
        {
            StatusText = "";
        }
    }
}
