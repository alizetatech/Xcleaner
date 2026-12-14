using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Xclener.Core.AI;
using Xclener.Core.Models;
using Xclener.Core.Rules;
using Xclener.Core.Services;

namespace Xclener.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly ScannerService _scanner = new();
    private readonly CleanerService _cleaner = new();
    private readonly RecycleBinService _recycleBin = new();
    private CancellationTokenSource? _cts;

    private bool _isBusy;
    private bool _includeRecycleBin = true;
    private long _recycleBinBytes;
    private long _recycleBinItems;
    private string _recycleBinStatus = "Sin analizar";
    private double _progressPercent;
    private string _statusMessage = "Listo para analizar.";
    private string _summaryHeadline = "0 B recuperables";
    private string _summarySubtext = "Selecciona las categorías y presiona Analizar.";

    public MainViewModel()
    {
        foreach (CleanerRule rule in DefaultRulesProvider.GetDefaultRules())
        {
            Rules.Add(new RuleItemViewModel(rule));
        }

        LargeFiles = new LargeFilesViewModel();
        Startup = new StartupViewModel();
        Exclusions = new ExclusionsViewModel();
        Duplicates = new DuplicatesViewModel();
        Programs = new ProgramsViewModel();
        Monitor = new SystemMonitorViewModel();
        AiAgents = new AiAgentsViewModel(BuildSystemSnapshotAsync);

        IsAdmin = AdminHelper.IsRunningAsAdmin();
        RestartAsAdminCommand = new RelayCommand(_ => RestartAsAdmin(), _ => !IsAdmin);

        ScanCommand = new RelayCommand(_ => _ = RunScanAsync(), _ => !IsBusy && (Rules.Any(r => r.IsSelected) || IncludeRecycleBin));
        CleanCommand = new RelayCommand(_ => _ = RunCleanAsync(), _ => !IsBusy && (HasScannedFiles || (IncludeRecycleBin && _recycleBinItems > 0)));
        CancelCommand = new RelayCommand(_ => CancelOperation(), _ => IsBusy);
        SelectAllCommand = new RelayCommand(_ => SetAllSelected(true), _ => !IsBusy);
        SelectNoneCommand = new RelayCommand(_ => SetAllSelected(false), _ => !IsBusy);
    }

    public LargeFilesViewModel LargeFiles { get; }
    public StartupViewModel Startup { get; }
    public ExclusionsViewModel Exclusions { get; }
    public DuplicatesViewModel Duplicates { get; }
    public ProgramsViewModel Programs { get; }
    public SystemMonitorViewModel Monitor { get; }
    public AiAgentsViewModel AiAgents { get; }

    public bool IsAdmin { get; }
    public bool ShowRestartAsAdmin => !IsAdmin;
    public string AdminStatusText => IsAdmin ? "Modo Administrador" : "Usuario estándar";
    public ICommand RestartAsAdminCommand { get; }

    public bool IncludeRecycleBin
    {
        get => _includeRecycleBin;
        set
        {
            if (_includeRecycleBin != value)
            {
                _includeRecycleBin = value;
                OnPropertyChanged();
                RelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string RecycleBinSizeFormatted => ByteFormatter.Format(_recycleBinBytes);

    public string RecycleBinStatus
    {
        get => _recycleBinStatus;
        private set
        {
            if (_recycleBinStatus != value)
            {
                _recycleBinStatus = value;
                OnPropertyChanged();
            }
        }
    }

    public ObservableCollection<RuleItemViewModel> Rules { get; } = [];
    public ObservableCollection<string> ActivityLog { get; } = [];

    public ICommand ScanCommand { get; }
    public ICommand CleanCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand SelectAllCommand { get; }
    public ICommand SelectNoneCommand { get; }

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

    public double ProgressPercent
    {
        get => _progressPercent;
        private set
        {
            if (Math.Abs(_progressPercent - value) > 0.01)
            {
                _progressPercent = value;
                OnPropertyChanged();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (_statusMessage != value)
            {
                _statusMessage = value;
                OnPropertyChanged();
            }
        }
    }

    public string SummaryHeadline
    {
        get => _summaryHeadline;
        private set
        {
            if (_summaryHeadline != value)
            {
                _summaryHeadline = value;
                OnPropertyChanged();
            }
        }
    }

    public string SummarySubtext
    {
        get => _summarySubtext;
        private set
        {
            if (_summarySubtext != value)
            {
                _summarySubtext = value;
                OnPropertyChanged();
            }
        }
    }

    private bool HasScannedFiles => Rules.Any(r => r.IsSelected && r.LastScanResult is { FileCount: > 0 });

    private void SetAllSelected(bool selected)
    {
        foreach (RuleItemViewModel rule in Rules)
        {
            rule.IsSelected = selected;
        }
        IncludeRecycleBin = selected;
        RelayCommand.RaiseCanExecuteChanged();
    }

    private async Task RunScanAsync()
    {
        var selectedItems = Rules.Where(r => r.IsSelected).ToList();
        if (selectedItems.Count == 0 && !IncludeRecycleBin)
        {
            return;
        }

        IsBusy = true;
        ProgressPercent = 0;
        ActivityLog.Clear();
        AddLog("Iniciando análisis en modo seguro (solo lectura)...");

        foreach (RuleItemViewModel item in Rules)
        {
            item.ResetScan();
        }
        _recycleBinBytes = 0;
        _recycleBinItems = 0;
        OnPropertyChanged(nameof(RecycleBinSizeFormatted));
        RecycleBinStatus = "Sin analizar";

        _cts = new CancellationTokenSource();
        var progress = new Progress<ProgressInfo>(info =>
        {
            StatusMessage = info.Message;
            ProgressPercent = info.TotalCount > 0 ? (double)info.ProcessedCount / info.TotalCount * 100.0 : 0;
        });

        try
        {
            long totalBytes = 0;
            int totalFiles = 0;

            if (selectedItems.Count > 0)
            {
                IReadOnlyList<string> exclusions = Exclusions.GetCurrentExclusions();
                IReadOnlyList<RuleScanResult> results = await _scanner.ScanAsync(
                    selectedItems.Select(i => i.Rule),
                    progress,
                    _cts.Token,
                    exclusions);

                var byId = results.ToDictionary(r => r.Rule.Id);

                foreach (RuleItemViewModel item in selectedItems)
                {
                    if (byId.TryGetValue(item.Rule.Id, out RuleScanResult? res))
                    {
                        item.ApplyScanResult(res);
                        totalBytes += res.TotalBytes;
                        totalFiles += res.FileCount;
                        AddLog($"[Análisis] {res.Rule.Name}: {res.FileCount} archivos ({ByteFormatter.Format(res.TotalBytes)})");
                        if (res.Warning is not null)
                        {
                            AddLog($"  ⚠ {res.Warning}");
                        }
                    }
                }
            }

            if (IncludeRecycleBin)
            {
                RecycleBinInfo rb = await Task.Run(() => _recycleBin.Query(), _cts.Token);
                _recycleBinBytes = rb.SizeBytes;
                _recycleBinItems = rb.ItemCount;
                OnPropertyChanged(nameof(RecycleBinSizeFormatted));
                RecycleBinStatus = $"{rb.ItemCount} elementos ({RecycleBinSizeFormatted})";
                totalBytes += rb.SizeBytes;
                totalFiles += (int)Math.Min(int.MaxValue, rb.ItemCount);
                AddLog($"[Análisis] Papelera de reciclaje: {rb.ItemCount} elementos ({RecycleBinSizeFormatted})");
            }

            SummaryHeadline = $"{ByteFormatter.Format(totalBytes)} recuperables";
            SummarySubtext = $"{totalFiles} archivos/elementos listos para limpiar.";
            StatusMessage = "Análisis completado.";
            ProgressPercent = 100;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Análisis cancelado.";
            AddLog("Análisis cancelado por el usuario.");
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            IsBusy = false;
        }
    }

    private async Task RunCleanAsync()
    {
        var targets = Rules
            .Where(r => r.IsSelected && r.LastScanResult is { FileCount: > 0 })
            .ToList();

        bool cleanRecycleBin = IncludeRecycleBin && _recycleBinItems > 0;

        if (targets.Count == 0 && !cleanRecycleBin)
        {
            return;
        }

        long estimatedBytes = targets.Sum(t => t.TotalBytes) + (cleanRecycleBin ? _recycleBinBytes : 0);
        int estimatedFiles = targets.Sum(t => t.FileCount) + (cleanRecycleBin ? (int)Math.Min(int.MaxValue, _recycleBinItems) : 0);

        MessageBoxResult confirm = MessageBox.Show(
            $"Se eliminarán hasta {estimatedFiles} elementos ({ByteFormatter.Format(estimatedBytes)}).\n\n¿Deseas continuar?",
            "Confirmar limpieza",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        IsBusy = true;
        ProgressPercent = 0;
        AddLog("Iniciando limpieza segura...");

        _cts = new CancellationTokenSource();
        var progress = new Progress<ProgressInfo>(info =>
        {
            StatusMessage = info.Message;
            ProgressPercent = info.TotalCount > 0 ? (double)info.ProcessedCount / info.TotalCount * 100.0 : 0;
        });

        try
        {
            long totalFreed = 0;
            int totalDeleted = 0;
            int totalSkipped = 0;

            if (targets.Count > 0)
            {
                IReadOnlyList<CleanResult> results = await _cleaner.CleanAsync(
                    targets.Select(t => t.LastScanResult!),
                    progress,
                    _cts.Token);

                var byId = results.ToDictionary(r => r.RuleId);

                foreach (RuleItemViewModel item in targets)
                {
                    if (byId.TryGetValue(item.Rule.Id, out CleanResult? res))
                    {
                        item.ApplyCleanResult(res);
                        totalFreed += res.FreedBytes;
                        totalDeleted += res.DeletedFilesCount;
                        totalSkipped += res.SkippedFiles.Count;

                        AddLog($"[Limpieza] {res.RuleName}: {res.DeletedFilesCount} eliminados ({ByteFormatter.Format(res.FreedBytes)}), {res.SkippedFiles.Count} omitidos.");
                        foreach (SkippedFileInfo skip in res.SkippedFiles.Take(5))
                        {
                            AddLog($"  • Omitido ({skip.Reason}): {skip.FullPath}");
                        }
                        if (res.SkippedFiles.Count > 5)
                        {
                            AddLog($"  • ... y {res.SkippedFiles.Count - 5} archivos omitidos más.");
                        }
                    }
                }
            }

            if (cleanRecycleBin)
            {
                StatusMessage = "Vaciando Papelera de reciclaje...";
                long rbBytes = _recycleBinBytes;
                long rbCount = _recycleBinItems;
                bool emptied = await _recycleBin.EmptyAsync(_cts.Token);
                if (emptied)
                {
                    totalFreed += rbBytes;
                    totalDeleted += (int)Math.Min(int.MaxValue, rbCount);
                    _recycleBinBytes = 0;
                    _recycleBinItems = 0;
                    OnPropertyChanged(nameof(RecycleBinSizeFormatted));
                    RecycleBinStatus = $"Vaciada ({ByteFormatter.Format(rbBytes)})";
                    AddLog($"[Limpieza] Papelera de reciclaje: {rbCount} elementos eliminados ({ByteFormatter.Format(rbBytes)}).");
                }
                else
                {
                    RecycleBinStatus = "No se pudo vaciar completamente";
                    AddLog("[Limpieza] Papelera de reciclaje: algunos elementos no pudieron vaciarse.");
                }
            }

            SummaryHeadline = $"{ByteFormatter.Format(totalFreed)} liberados";
            SummarySubtext = $"{totalDeleted} elementos eliminados, {totalSkipped} omitidos (en uso o protegidos).";
            StatusMessage = "Limpieza completada.";
            ProgressPercent = 100;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Limpieza cancelada.";
            AddLog("Limpieza cancelada por el usuario.");
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            IsBusy = false;
        }
    }

    private void CancelOperation()
    {
        _cts?.Cancel();
        StatusMessage = "Cancelando...";
    }

    private static void RestartAsAdmin()
    {
        if (AdminHelper.TryRestartAsAdmin())
        {
            Application.Current.Shutdown();
        }
    }

    private async Task<SystemSnapshot> BuildSystemSnapshotAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<string> exclusions = Exclusions.GetCurrentExclusions();
        var selectedRules = Rules.Where(r => r.IsSelected).Select(r => r.Rule).ToList();

        IReadOnlyList<RuleScanResult> tempResults = selectedRules.Count > 0
            ? await _scanner.ScanAsync(selectedRules, cancellationToken: cancellationToken, exclusions: exclusions)
            : [];

        RecycleBinInfo rb = await Task.Run(() => _recycleBin.Query(), cancellationToken);

        var tempSummaries = tempResults
            .Select(r => $"{r.Rule.Name}: {r.FileCount} archivos ({ByteFormatter.Format(r.TotalBytes)})")
            .ToList();

        var startupSummaries = Startup.Entries
            .Select(e => $"{e.Name} [{e.ScopeLabel}] - {e.StatusLabel}: {e.Command}")
            .ToList();

        var largeSummaries = LargeFiles.Files
            .Take(15)
            .Select(f => $"{f.FileName} ({f.SizeFormatted}) en {f.DirectoryPath}")
            .ToList();

        var duplicateSummaries = Duplicates.Items
            .Take(20)
            .Select(d => $"{d.GroupLabel} -> {d.FileName} ({d.SizeFormatted}) en {d.DirectoryPath}")
            .ToList();

        return new SystemSnapshot(
            IsAdmin,
            rb.SizeBytes,
            rb.ItemCount,
            tempSummaries,
            startupSummaries,
            largeSummaries,
            duplicateSummaries);
    }

    private void AddLog(string line)
    {
        string timestamp = DateTime.Now.ToString("HH:mm:ss");
        ActivityLog.Add($"[{timestamp}] {line}");
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
