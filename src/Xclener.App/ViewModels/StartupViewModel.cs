using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Xclener.Core.Services;

namespace Xclener.App.ViewModels;

public sealed class StartupItemViewModel : INotifyPropertyChanged
{
    private bool _isEnabled;

    public StartupItemViewModel(StartupEntry entry)
    {
        Entry = entry;
        _isEnabled = entry.IsEnabled;
    }

    public StartupEntry Entry { get; private set; }
    public string Name => Entry.Name;
    public string Command => Entry.Command;
    public string ScopeLabel => Entry.Scope == StartupScope.CurrentUser ? "Usuario (HKCU)" : "Sistema (HKLM)";
    public bool CanToggle => Entry.CanToggle;

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled != value)
            {
                _isEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusLabel));
            }
        }
    }

    public string StatusLabel => IsEnabled ? "Habilitado" : "Deshabilitado";

    public void UpdateEntry(bool enabled)
    {
        Entry = Entry with { IsEnabled = enabled };
        IsEnabled = enabled;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class StartupViewModel : INotifyPropertyChanged
{
    private readonly StartupService _service = new();
    private string _statusText = "Lista de aplicaciones que arrancan con Windows.";

    public StartupViewModel()
    {
        RefreshCommand = new RelayCommand(_ => LoadEntries());
        ToggleCommand = new RelayCommand(param =>
        {
            if (param is StartupItemViewModel item)
            {
                ToggleItem(item);
            }
        });

        LoadEntries();
    }

    public ObservableCollection<StartupItemViewModel> Entries { get; } = [];
    public ICommand RefreshCommand { get; }
    public ICommand ToggleCommand { get; }

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (_statusText != value)
            {
                _statusText = value;
                OnPropertyChanged();
            }
        }
    }

    private void LoadEntries()
    {
        Entries.Clear();
        foreach (StartupEntry entry in _service.GetStartupEntries())
        {
            Entries.Add(new StartupItemViewModel(entry));
        }

        StatusText = $"{Entries.Count} entradas de inicio detectadas.";
    }

    private void ToggleItem(StartupItemViewModel item)
    {
        bool targetState = !item.IsEnabled;
        if (_service.TrySetEnabled(item.Entry, targetState, out string? error))
        {
            item.UpdateEntry(targetState);
            StatusText = $"{item.Name}: {(targetState ? "Habilitado" : "Deshabilitado")}.";
        }
        else
        {
            MessageBox.Show(error ?? "No se pudo cambiar el estado.", "Inicio de Windows",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
