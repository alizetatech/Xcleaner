using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Xclener.Core.Models;
using Xclener.Core.Services;
using Microsoft.Win32;

namespace Xclener.App.ViewModels;

public sealed class DuplicateItemViewModel
{
    public DuplicateItemViewModel(int groupNumber, long sizeBytes, string wastedLabel, LargeFileEntry entry)
    {
        GroupLabel = $"Grupo #{groupNumber} ({wastedLabel} desperdiciados)";
        SizeFormatted = ByteFormatter.Format(sizeBytes);
        Entry = entry;
    }

    public string GroupLabel { get; }
    public string SizeFormatted { get; }
    public LargeFileEntry Entry { get; }
    public string FileName => Entry.FileName;
    public string FullPath => Entry.FullPath;
    public string DirectoryPath => Entry.DirectoryPath;
}

public sealed class DuplicatesViewModel : INotifyPropertyChanged
{
    private readonly DuplicateFilesService _service = new();
    private readonly LargeFilesService _fileActions = new();
    private CancellationTokenSource? _cts;

    private string _targetDirectory;
    private bool _isScanning;
    private string _statusText = "Elige una carpeta para buscar archivos duplicados por contenido (SHA-256).";
    private DuplicateItemViewModel? _selectedItem;

    public DuplicatesViewModel()
    {
        _targetDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");

        if (!Directory.Exists(_targetDirectory))
        {
            _targetDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        BrowseFolderCommand = new RelayCommand(_ => BrowseFolder(), _ => !IsScanning);
        ScanCommand = new RelayCommand(_ => _ = RunScanAsync(), _ => !IsScanning && Directory.Exists(TargetDirectory));
        CancelCommand = new RelayCommand(_ => _cts?.Cancel(), _ => IsScanning);
        OpenFolderCommand = new RelayCommand(_ => OpenInExplorer(), _ => SelectedItem is not null);
        DeleteCommand = new RelayCommand(_ => DeleteSelected(), _ => !IsScanning && SelectedItem is not null);
    }

    public ObservableCollection<DuplicateItemViewModel> Items { get; } = [];

    public ICommand BrowseFolderCommand { get; }
    public ICommand ScanCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand DeleteCommand { get; }

    public string TargetDirectory
    {
        get => _targetDirectory;
        set
        {
            if (_targetDirectory != value)
            {
                _targetDirectory = value;
                OnPropertyChanged();
                RelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsScanning
    {
        get => _isScanning;
        private set
        {
            if (_isScanning != value)
            {
                _isScanning = value;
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

    public DuplicateItemViewModel? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (_selectedItem != value)
            {
                _selectedItem = value;
                OnPropertyChanged();
                RelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    private void BrowseFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Selecciona la carpeta para buscar duplicados",
            InitialDirectory = Directory.Exists(TargetDirectory)
                ? TargetDirectory
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };

        if (dialog.ShowDialog() == true)
        {
            TargetDirectory = dialog.FolderName;
        }
    }

    private async Task RunScanAsync()
    {
        IsScanning = true;
        Items.Clear();
        StatusText = $"Buscando duplicados en {TargetDirectory}...";

        _cts = new CancellationTokenSource();
        var progress = new Progress<ProgressInfo>(info => StatusText = info.Message);

        try
        {
            IReadOnlyList<DuplicateGroup> groups = await _service.FindDuplicatesAsync(
                TargetDirectory,
                minSizeBytes: 1024,
                progress,
                _cts.Token);

            int groupNum = 1;
            long totalWasted = 0;

            foreach (DuplicateGroup group in groups)
            {
                totalWasted += group.WastedBytes;
                string wastedLabel = ByteFormatter.Format(group.WastedBytes);

                foreach (LargeFileEntry entry in group.Files)
                {
                    Items.Add(new DuplicateItemViewModel(groupNum, group.FileSizeBytes, wastedLabel, entry));
                }

                groupNum++;
            }

            StatusText = groups.Count == 0
                ? "No se encontraron archivos duplicados."
                : $"{groups.Count} grupos encontrados ({ByteFormatter.Format(totalWasted)} recuperables).";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Búsqueda de duplicados cancelada.";
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            IsScanning = false;
        }
    }

    private void OpenInExplorer()
    {
        if (SelectedItem is null || !File.Exists(SelectedItem.FullPath))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{SelectedItem.FullPath}\"",
            UseShellExecute = true
        });
    }

    private void DeleteSelected()
    {
        if (SelectedItem is null)
        {
            return;
        }

        DuplicateItemViewModel target = SelectedItem;
        MessageBoxResult confirm = MessageBox.Show(
            $"¿Eliminar esta copia duplicada?\n\n{target.FullPath}\n({target.SizeFormatted})",
            "Confirmar eliminación",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        if (_fileActions.TryDeleteFile(target.FullPath, out string? error))
        {
            Items.Remove(target);
            SelectedItem = null;
            StatusText = $"Copia eliminada: {target.FileName} ({target.SizeFormatted}).";
        }
        else
        {
            MessageBox.Show($"No se pudo eliminar: {error}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
