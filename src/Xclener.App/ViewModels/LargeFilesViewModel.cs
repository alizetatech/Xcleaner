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

public sealed class LargeFileItemViewModel
{
    public LargeFileItemViewModel(LargeFileEntry entry)
    {
        Entry = entry;
    }

    public LargeFileEntry Entry { get; }
    public string FileName => Entry.FileName;
    public string DirectoryPath => Entry.DirectoryPath;
    public string FullPath => Entry.FullPath;
    public string SizeFormatted => ByteFormatter.Format(Entry.SizeBytes);
    public string LastModifiedText => Entry.LastModifiedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
}

public sealed class LargeFilesViewModel : INotifyPropertyChanged
{
    private readonly LargeFilesService _service = new();
    private CancellationTokenSource? _cts;

    private string _targetDirectory;
    private int _selectedMinSizeMb = 100;
    private bool _isScanning;
    private string _statusText = "Elige una carpeta y presiona Buscar archivos grandes.";
    private LargeFileItemViewModel? _selectedFile;

    public LargeFilesViewModel()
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
        OpenFolderCommand = new RelayCommand(_ => OpenInExplorer(), _ => SelectedFile is not null);
        DeleteFileCommand = new RelayCommand(_ => DeleteSelectedFile(), _ => !IsScanning && SelectedFile is not null);
    }

    public ObservableCollection<LargeFileItemViewModel> Files { get; } = [];
    public IReadOnlyList<int> SizeThresholdsMb { get; } = [50, 100, 250, 500, 1024];

    public ICommand BrowseFolderCommand { get; }
    public ICommand ScanCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand DeleteFileCommand { get; }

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

    public int SelectedMinSizeMb
    {
        get => _selectedMinSizeMb;
        set
        {
            if (_selectedMinSizeMb != value)
            {
                _selectedMinSizeMb = value;
                OnPropertyChanged();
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

    public LargeFileItemViewModel? SelectedFile
    {
        get => _selectedFile;
        set
        {
            if (_selectedFile != value)
            {
                _selectedFile = value;
                OnPropertyChanged();
                RelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    private void BrowseFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Selecciona la carpeta a analizar",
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
        Files.Clear();
        StatusText = $"Buscando archivos >= {SelectedMinSizeMb} MB en {TargetDirectory}...";

        _cts = new CancellationTokenSource();
        long minBytes = SelectedMinSizeMb * 1024L * 1024L;
        var progress = new Progress<ProgressInfo>(info => StatusText = info.Message);

        try
        {
            IReadOnlyList<LargeFileEntry> results = await _service.FindLargeFilesAsync(
                TargetDirectory,
                minBytes,
                maxResults: 200,
                progress,
                _cts.Token);

            foreach (LargeFileEntry entry in results)
            {
                Files.Add(new LargeFileItemViewModel(entry));
            }

            long total = results.Sum(r => r.SizeBytes);
            StatusText = $"Encontrados {results.Count} archivos ({ByteFormatter.Format(total)} en total).";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Búsqueda cancelada.";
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
        if (SelectedFile is null || !File.Exists(SelectedFile.FullPath))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{SelectedFile.FullPath}\"",
            UseShellExecute = true
        });
    }

    private void DeleteSelectedFile()
    {
        if (SelectedFile is null)
        {
            return;
        }

        LargeFileItemViewModel target = SelectedFile;
        MessageBoxResult confirm = MessageBox.Show(
            $"¿Eliminar permanentemente?\n\n{target.FullPath}\n({target.SizeFormatted})",
            "Confirmar eliminación",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        if (_service.TryDeleteFile(target.FullPath, out string? error))
        {
            Files.Remove(target);
            SelectedFile = null;
            StatusText = $"Eliminado: {target.FileName} ({target.SizeFormatted}).";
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
