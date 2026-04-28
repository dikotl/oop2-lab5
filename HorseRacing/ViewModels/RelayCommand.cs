using System.Windows.Input;

namespace HorseRacing.ViewModels;

// A reusable command class that routes actions from the View to the ViewModel.
public record RelayCommand(Action<object?> Action, Predicate<object?>? Predicate = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => Predicate is null || Predicate(parameter);
    public void Execute(object? parameter) => Action(parameter);
    public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
