using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using Xclener.Core.Services;

namespace Xclener.App.ViewModels;

public sealed class DriveItemViewModel
{
    public DriveItemViewModel(DriveUsageInfo info)
    {
        Title = info.DisplayTitle;
        UsedPercent = info.UsedPercent;
        PercentLabel = $"{info.UsedPercent:0.#}%";
        DetailLabel = $"{info.UsedFormatted} usados de {info.TotalFormatted}  •  {info.FreeFormatted} libres";
    }

    public string Title { get; }
    public double UsedPercent { get; }
    public string PercentLabel { get; }
    public string DetailLabel { get; }
}

public sealed class SystemMonitorViewModel : INotifyPropertyChanged
{
    private readonly SystemMetricsService _service = new();
    private readonly DispatcherTimer _timer;

    private double _cpuPercent;
    private double _ramPercent;
    private string _cpuLabel = "0%";
    private string _ramLabel = "0%";
    private string _ramDetail = "Calculando memoria...";
    private string _headerTelemetry = "CPU 0%  •  RAM 0%";
    private int _tickCount;

    public SystemMonitorViewModel()
    {
        RefreshNow();

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1.5)
        };
        _timer.Tick += (_, _) => RefreshNow();
        _timer.Start();
    }

    public ObservableCollection<DriveItemViewModel> Drives { get; } = [];

    public double CpuPercent
    {
        get => _cpuPercent;
        private set
        {
            if (Math.Abs(_cpuPercent - value) > 0.05)
            {
                _cpuPercent = value;
                OnPropertyChanged();
            }
        }
    }

    public double RamPercent
    {
        get => _ramPercent;
        private set
        {
            if (Math.Abs(_ramPercent - value) > 0.05)
            {
                _ramPercent = value;
                OnPropertyChanged();
            }
        }
    }

    public string CpuLabel
    {
        get => _cpuLabel;
        private set
        {
            if (_cpuLabel != value)
            {
                _cpuLabel = value;
                OnPropertyChanged();
            }
        }
    }

    public string RamLabel
    {
        get => _ramLabel;
        private set
        {
            if (_ramLabel != value)
            {
                _ramLabel = value;
                OnPropertyChanged();
            }
        }
    }

    public string RamDetail
    {
        get => _ramDetail;
        private set
        {
            if (_ramDetail != value)
            {
                _ramDetail = value;
                OnPropertyChanged();
            }
        }
    }

    public string HeaderTelemetry
    {
        get => _headerTelemetry;
        private set
        {
            if (_headerTelemetry != value)
            {
                _headerTelemetry = value;
                OnPropertyChanged();
            }
        }
    }

    public void RefreshNow()
    {
        SystemMetricsSnapshot snapshot = _service.Capture();

        CpuPercent = snapshot.CpuPercent;
        CpuLabel = $"{snapshot.CpuPercent:0.#}%";

        RamPercent = snapshot.Memory.UsedPercent;
        RamLabel = $"{snapshot.Memory.UsedPercent:0.#}%";
        RamDetail = $"{snapshot.Memory.UsedFormatted} usados de {snapshot.Memory.TotalFormatted}  •  {snapshot.Memory.AvailableFormatted} disponibles";

        HeaderTelemetry = $"CPU {CpuLabel}  •  RAM {RamLabel}";

        // Refresh disk list on first run and every ~6 seconds (4 ticks) to avoid unnecessary churn.
        if (_tickCount % 4 == 0)
        {
            Drives.Clear();
            foreach (DriveUsageInfo drive in snapshot.Drives)
            {
                Drives.Add(new DriveItemViewModel(drive));
            }
        }
        _tickCount++;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
