using System.ComponentModel;
using System.Runtime.CompilerServices;
using Xclener.Core.Models;
using Xclener.Core.Services;

namespace Xclener.App.ViewModels;

public sealed class RuleItemViewModel : INotifyPropertyChanged
{
    private bool _isSelected;
    private long _totalBytes;
    private int _fileCount;
    private string _statusText = "Sin analizar";
    private RuleScanResult? _lastScanResult;

    public RuleItemViewModel(CleanerRule rule)
    {
        Rule = rule;
        _isSelected = rule.EnabledByDefault;
    }

    public CleanerRule Rule { get; }

    public string Name => Rule.Name;
    public string Description => Rule.Description;
    public string CategoryLabel => Rule.Category switch
    {
        CleanerCategory.System => "Sistema",
        CleanerCategory.Browsers => "Navegadores",
        CleanerCategory.Logs => "Registros",
        _ => "Personalizado"
    };

    public string AdminBadge => Rule.RequiresAdmin ? "Admin" : string.Empty;
    public bool RequiresAdmin => Rule.RequiresAdmin;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public long TotalBytes
    {
        get => _totalBytes;
        private set
        {
            if (_totalBytes != value)
            {
                _totalBytes = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SizeFormatted));
            }
        }
    }

    public int FileCount
    {
        get => _fileCount;
        private set
        {
            if (_fileCount != value)
            {
                _fileCount = value;
                OnPropertyChanged();
            }
        }
    }

    public string SizeFormatted => ByteFormatter.Format(TotalBytes);

    public string StatusText
    {
        get => _statusText;
        set
        {
            if (_statusText != value)
            {
                _statusText = value;
                OnPropertyChanged();
            }
        }
    }

    public RuleScanResult? LastScanResult => _lastScanResult;

    public void ApplyScanResult(RuleScanResult result)
    {
        _lastScanResult = result;
        TotalBytes = result.TotalBytes;
        FileCount = result.FileCount;
        StatusText = result.Warning is not null
            ? result.Warning
            : $"{result.FileCount} archivos ({SizeFormatted})";
    }

    public void ApplyCleanResult(CleanResult cleanResult)
    {
        _lastScanResult = null;
        TotalBytes = Math.Max(0, TotalBytes - cleanResult.FreedBytes);
        FileCount = Math.Max(0, FileCount - cleanResult.DeletedFilesCount);
        StatusText = cleanResult.SkippedFiles.Count > 0
            ? $"Limpiados: {cleanResult.DeletedFilesCount} | Omitidos: {cleanResult.SkippedFiles.Count}"
            : $"Limpiados: {cleanResult.DeletedFilesCount} ({ByteFormatter.Format(cleanResult.FreedBytes)})";
    }

    public void ResetScan()
    {
        _lastScanResult = null;
        TotalBytes = 0;
        FileCount = 0;
        StatusText = "Sin analizar";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
