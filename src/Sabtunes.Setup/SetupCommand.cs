using System.Windows.Input;

namespace Sabtunes.Setup;

/// <summary>
/// A command that is always available. The setup brings no libraries along, so it has its own.
/// </summary>
internal sealed class SetupCommand : ICommand
{
    private readonly Action _run;

    public SetupCommand(Action run)
    {
        _run = run;
    }

    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => _run();
}
