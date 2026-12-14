using System.Runtime.Versioning;
using Xclener.Core.Services;

namespace Xclener.Core.Tests;

[SupportedOSPlatform("windows")]
public sealed class SystemMetricsServiceTests
{
    [Fact]
    public void Capture_ReturnsValidMemoryCpuAndDrives()
    {
        var service = new SystemMetricsService();
        _ = service.Capture(); // Warm-up CPU baseline
        SystemMetricsSnapshot snapshot = service.Capture();

        Assert.InRange(snapshot.CpuPercent, 0, 100);
        Assert.True(snapshot.Memory.TotalBytes > 0);
        Assert.InRange(snapshot.Memory.UsedPercent, 0, 100);
        Assert.NotEmpty(snapshot.Drives);
    }
}
