using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Xclener.Core.Services;

namespace Xclener.App.ViewModels;

public sealed class ProgramsViewModel : INotifyPropertyChanged
{
    private readonly InstalledAppsService _service = new();
    private List<InstalledAppEntry> _allApps = [];
    private string _searchText = string.Empty;
    private InstalledAppEntry? _selectedApp;
    private bool _isBusy;
    private string _statusText = "Selecciona un programa para desinstalarlo y detectar restos.";

    public ProgramsViewModel()
    {
        RefreshCommand = new RelayCommand(_ => LoadApps(), _ => !IsBusy);
        UninstallCommand = new RelayCommand(_ => _ = UninstallSelectedAsync(), _ => !IsBusy && SelectedApp is not null);
        ScanLeftoversCommand = new RelayCommand(_ => _ = ScanLeftoversAsync(), _ => !IsBusy && SelectedApp is not null);
        CleanLeftoversCommand = new RelayCommand(_ => CleanDetectedLeftovers(), _ => !IsBusy && Leftovers.Count > 0);

        LoadApps();
    }

    public ObservableCollection<InstalledAppEntry> FilteredApps { get; } = [];
    public ObservableCollection<LeftoverDirectory> Leftovers { get; } = [];

    public ICommand RefreshCommand { get; }
    public ICommand UninstallCommand { get; }
    public ICommand ScanLeftoversCommand { get; }
    public ICommand CleanLeftoversCommand { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText != value)
            {
                _searchText = value;
                OnPropertyChanged();
                ApplyFilter();
            }
        }
    }

    public InstalledAppEntry? SelectedApp
    {
        get => _selectedApp;
        set
        {
            if (_selectedApp != value)
            {
                _selectedApp = value;
                Leftovers.Clear();
                OnPropertyChanged();
                RelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (_isBusy != value)
            {
                _isBusy = value;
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

    private void LoadApps()
    {
        _allApps = _service.GetInstalledApps().ToList();
        ApplyFilter();
        StatusText = $"{_allApps.Count} programas instalados detectados.";
    }

    private void ApplyFilter()
    {
        FilteredApps.Clear();
        string query = SearchText.Trim();

        IEnumerable<InstalledAppEntry> matches = string.IsNullOrWhiteSpace(query)
            ? _allApps
            : _allApps.Where(a =>
                a.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                a.Publisher.Contains(query, StringComparison.OrdinalIgnoreCase));

        foreach (InstalledAppEntry app in matches)
        {
            FilteredApps.Add(app);
        }
    }

    private async Task UninstallSelectedAsync()
    {
        if (SelectedApp is null)
        {
            return;
        }

        InstalledAppEntry app = SelectedApp;
        MessageBoxResult confirm = MessageBox.Show(
            $"Se ejecutará el desinstalador oficial de:\n\n{app.Name} ({app.Publisher})\n\nAl finalizar, Xclener buscará carpetas residuales.",
            "Desinstalador Inteligente",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        IsBusy = true;
        Leftovers.Clear();
        StatusText = $"Ejecutando desinstalador de {app.Name}...";

        try
        {
            await _service.LaunchUninstallerAsync(app);
            StatusText = $"Buscando restos residuales de {app.Name}...";

            IReadOnlyList<LeftoverDirectory> found = await _service.FindLeftoversAsync(app);
            foreach (LeftoverDirectory dir in found)
            {
                Leftovers.Add(dir);
            }

            LoadApps();

            StatusText = Leftovers.Count == 0
                ? $"{app.Name} desinstalado. No se detectaron carpetas residuales."
                : $"Se detectaron {Leftovers.Count} carpetas residuales ({ByteFormatter.Format(Leftovers.Sum(l => l.SizeBytes))}). Revísalas y pulsa 'Limpiar restos'.";
        }
        catch (Exception ex)
        {
            StatusText = $"Error al desinstalar: {ex.Message}";
            MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ScanLeftoversAsync()
    {
        if (SelectedApp is null)
        {
            return;
        }

        IsBusy = true;
        Leftovers.Clear();
        StatusText = $"Buscando carpetas asociadas a {SelectedApp.Name}...";

        try
        {
            IReadOnlyList<LeftoverDirectory> found = await _service.FindLeftoversAsync(SelectedApp);
            foreach (LeftoverDirectory dir in found)
            {
                Leftovers.Add(dir);
            }

            StatusText = Leftovers.Count == 0
                ? $"No se encontraron carpetas residuales para {SelectedApp.Name}."
                : $"{Leftovers.Count} carpetas encontradas ({ByteFormatter.Format(Leftovers.Sum(l => l.SizeBytes))}).";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void CleanDetectedLeftovers()
    {
        if (Leftovers.Count == 0)
        {
            return;
        }

        long totalBytes = Leftovers.Sum(l => l.SizeBytes);
        MessageBoxResult confirm = MessageBox.Show(
            $"Se eliminarán {Leftovers.Count} carpetas residuales ({ByteFormatter.Format(totalBytes)}).\n\n¿Deseas continuar?",
            "Limpiar restos",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        LeftoverCleanReport report = _service.DeleteLeftovers(Leftovers.ToList());
        Leftovers.Clear();
        StatusText = $"Restos eliminados: {report.DeletedDirectories} carpetas ({ByteFormatter.Format(report.FreedBytes)} liberados). Omitidos: {report.FailedItems}.";
        RelayCommand.RaiseCanExecuteChanged();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
