using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Xclener.Core.Services;
using Microsoft.Win32;

namespace Xclener.App.ViewModels;

public sealed class ExclusionsViewModel : INotifyPropertyChanged
{
    private readonly ExclusionsService _service = new();
    private string _newExclusionText = string.Empty;
    private string? _selectedExclusion;
    private string _statusText = "Las rutas o patrones aquí listados nunca se escanearán ni eliminarán.";

    public ExclusionsViewModel()
    {
        foreach (string item in _service.Load())
        {
            Items.Add(item);
        }

        AddCommand = new RelayCommand(_ => AddExclusion(), _ => !string.IsNullOrWhiteSpace(NewExclusionText));
        BrowseFolderCommand = new RelayCommand(_ => BrowseFolder());
        RemoveCommand = new RelayCommand(_ => RemoveSelected(), _ => SelectedExclusion is not null);
    }

    public ObservableCollection<string> Items { get; } = [];

    public ICommand AddCommand { get; }
    public ICommand BrowseFolderCommand { get; }
    public ICommand RemoveCommand { get; }

    public string NewExclusionText
    {
        get => _newExclusionText;
        set
        {
            if (_newExclusionText != value)
            {
                _newExclusionText = value;
                OnPropertyChanged();
                RelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string? SelectedExclusion
    {
        get => _selectedExclusion;
        set
        {
            if (_selectedExclusion != value)
            {
                _selectedExclusion = value;
                OnPropertyChanged();
                RelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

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

    public IReadOnlyList<string> GetCurrentExclusions() => Items.ToList();

    private void AddExclusion()
    {
        string value = NewExclusionText.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (!Items.Any(i => string.Equals(i, value, StringComparison.OrdinalIgnoreCase)))
        {
            Items.Add(value);
            _service.Save(Items);
            StatusText = $"Exclusión agregada: {value}";
        }

        NewExclusionText = string.Empty;
    }

    private void BrowseFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Selecciona una carpeta para excluir de la limpieza"
        };

        if (dialog.ShowDialog() == true)
        {
            NewExclusionText = dialog.FolderName;
            AddExclusion();
        }
    }

    private void RemoveSelected()
    {
        if (SelectedExclusion is null)
        {
            return;
        }

        string removed = SelectedExclusion;
        Items.Remove(removed);
        SelectedExclusion = null;
        _service.Save(Items);
        StatusText = $"Exclusión eliminada: {removed}";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
