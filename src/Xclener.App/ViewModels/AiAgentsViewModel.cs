using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Xclener.Core.AI;

namespace Xclener.App.ViewModels;

public sealed class AiAgentsViewModel : INotifyPropertyChanged
{
    private readonly AiSettingsService _settingsService = new();
    private readonly MultiAgentAnalyzerService _analyzer = new();
    private readonly Func<CancellationToken, Task<SystemSnapshot>> _snapshotProvider;
    private CancellationTokenSource? _cts;

    private AiProviderKind _selectedProvider;
    private string _modelName;
    private string _apiKey = string.Empty;
    private bool _isAnalyzing;
    private string _statusText = "Ingresa tu API Key de Gemini o OpenAI y ejecuta el análisis profundo.";
    private int _healthScore;
    private string _verdictTitle = "Sin veredicto todavía";
    private string _executiveSummary = "Los 3 agentes (Almacenamiento, Inicio/Riesgo y Juez) analizarán los metadatos de tu PC y emitirán un veredicto final.";
    private string _storageAgentReport = string.Empty;
    private string _startupAgentReport = string.Empty;
    private bool _hasResult;

    public AiAgentsViewModel(Func<CancellationToken, Task<SystemSnapshot>> snapshotProvider)
    {
        _snapshotProvider = snapshotProvider ?? throw new ArgumentNullException(nameof(snapshotProvider));

        SavedAiSettings saved = _settingsService.Load();
        _selectedProvider = saved.Provider;
        _modelName = string.IsNullOrWhiteSpace(saved.ModelName)
            ? AiConfig.GetDefaultModel(saved.Provider)
            : saved.ModelName;

        RunAnalysisCommand = new RelayCommand(_ => _ = RunAnalysisAsync(), _ => !IsAnalyzing && !string.IsNullOrWhiteSpace(ApiKey));
        CancelCommand = new RelayCommand(_ => _cts?.Cancel(), _ => IsAnalyzing);
    }

    public IReadOnlyList<AiProviderKind> Providers { get; } = [AiProviderKind.Gemini, AiProviderKind.OpenAI];
    public ObservableCollection<string> PriorityActions { get; } = [];
    public ObservableCollection<string> SafetyWarnings { get; } = [];

    public ICommand RunAnalysisCommand { get; }
    public ICommand CancelCommand { get; }

    public AiProviderKind SelectedProvider
    {
        get => _selectedProvider;
        set
        {
            if (_selectedProvider != value)
            {
                _selectedProvider = value;
                ModelName = AiConfig.GetDefaultModel(value);
                _settingsService.Save(new SavedAiSettings(_selectedProvider, ModelName));
                OnPropertyChanged();
            }
        }
    }

    public string ModelName
    {
        get => _modelName;
        set
        {
            if (_modelName != value)
            {
                _modelName = value;
                _settingsService.Save(new SavedAiSettings(_selectedProvider, _modelName));
                OnPropertyChanged();
            }
        }
    }

    public string ApiKey
    {
        get => _apiKey;
        set
        {
            if (_apiKey != value)
            {
                _apiKey = value;
                OnPropertyChanged();
                RelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsAnalyzing
    {
        get => _isAnalyzing;
        private set
        {
            if (_isAnalyzing != value)
            {
                _isAnalyzing = value;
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

    public int HealthScore
    {
        get => _healthScore;
        private set
        {
            if (_healthScore != value)
            {
                _healthScore = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HealthScoreLabel));
            }
        }
    }

    public string HealthScoreLabel => HasResult ? $"{HealthScore}/100" : "--/100";

    public string VerdictTitle
    {
        get => _verdictTitle;
        private set
        {
            if (_verdictTitle != value)
            {
                _verdictTitle = value;
                OnPropertyChanged();
            }
        }
    }

    public string ExecutiveSummary
    {
        get => _executiveSummary;
        private set
        {
            if (_executiveSummary != value)
            {
                _executiveSummary = value;
                OnPropertyChanged();
            }
        }
    }

    public string StorageAgentReport
    {
        get => _storageAgentReport;
        private set
        {
            if (_storageAgentReport != value)
            {
                _storageAgentReport = value;
                OnPropertyChanged();
            }
        }
    }

    public string StartupAgentReport
    {
        get => _startupAgentReport;
        private set
        {
            if (_startupAgentReport != value)
            {
                _startupAgentReport = value;
                OnPropertyChanged();
            }
        }
    }

    public bool HasResult
    {
        get => _hasResult;
        private set
        {
            if (_hasResult != value)
            {
                _hasResult = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HealthScoreLabel));
            }
        }
    }

    private async Task RunAnalysisAsync()
    {
        IsAnalyzing = true;
        HasResult = false;
        PriorityActions.Clear();
        SafetyWarnings.Clear();
        StorageAgentReport = string.Empty;
        StartupAgentReport = string.Empty;
        StatusText = "Recolectando metadatos del sistema...";

        _cts = new CancellationTokenSource();

        try
        {
            SystemSnapshot snapshot = await _snapshotProvider(_cts.Token);

            var progress = new Progress<AgentProgressInfo>(info =>
                StatusText = $"[{info.Step}/{info.TotalSteps}] {info.AgentName}: {info.StatusMessage}");

            var config = new AiConfig(SelectedProvider, ApiKey, ModelName);
            MultiAgentAnalysisResult result = await _analyzer.AnalyzeAsync(config, snapshot, progress, _cts.Token);

            StorageAgentReport = result.StorageAgentReport;
            StartupAgentReport = result.StartupAgentReport;
            HealthScore = result.Verdict.HealthScore;
            VerdictTitle = result.Verdict.VerdictTitle;
            ExecutiveSummary = result.Verdict.ExecutiveSummary;

            foreach (string action in result.Verdict.PriorityActions)
            {
                PriorityActions.Add(action);
            }

            foreach (string warning in result.Verdict.SafetyWarnings)
            {
                SafetyWarnings.Add(warning);
            }

            HasResult = true;
            StatusText = "Análisis profundo completado. Veredicto final listo.";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Análisis con IA cancelado.";
        }
        catch (Exception ex)
        {
            StatusText = $"Error: {ex.Message}";
            MessageBox.Show(ex.Message, "Error en Agentes IA", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            IsAnalyzing = false;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
