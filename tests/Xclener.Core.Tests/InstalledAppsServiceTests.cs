using System.Runtime.Versioning;
using Xclener.Core.Services;

namespace Xclener.Core.Tests;

[SupportedOSPlatform("windows")]
public sealed class InstalledAppsServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public InstalledAppsServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "Xclener_Apps_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\MyApp\\unins000.exe\" /SILENT", "C:\\Program Files\\MyApp\\unins000.exe", "/SILENT")]
    [InlineData("MsiExec.exe /I{1234-5678}", "MsiExec.exe", "/X{1234-5678}")]
    [InlineData("C:\\Tools\\App\\uninstall.exe", "C:\\Tools\\App\\uninstall.exe", "")]
    public void ParseUninstallCommand_HandlesQuotedAndMsiCommands(string raw, string expectedExe, string expectedArgs)
    {
        (string exe, string args) = InstalledAppsService.ParseUninstallCommand(raw);
        Assert.Equal(expectedExe, exe);
        Assert.Equal(expectedArgs, args);
    }

    [Fact]
    public async Task FindLeftoversAsync_AndDeleteLeftovers_DetectsAndCleansOrphanFolders()
    {
        string appDataSim = Path.Combine(_tempRoot, "AppData");
        string leftoverDir = Path.Combine(appDataSim, "SampleApp");
        Directory.CreateDirectory(leftoverDir);
        await File.WriteAllBytesAsync(Path.Combine(leftoverDir, "cache.bin"), new byte[1024]);

        var app = new InstalledAppEntry(
            Name: "SampleApp",
            Publisher: "SampleVendor",
            Version: "1.0",
            EstimatedSizeBytes: 1024,
            InstallLocation: string.Empty,
            UninstallString: "\"C:\\SampleApp\\uninstall.exe\"",
            Scope: StartupScope.CurrentUser);

        var service = new InstalledAppsService();
        IReadOnlyList<LeftoverDirectory> leftovers = await service.FindLeftoversAsync(app, [appDataSim]);

        LeftoverDirectory found = Assert.Single(leftovers);
        Assert.Equal(leftoverDir, found.FullPath);
        Assert.Equal(1024, found.SizeBytes);

        LeftoverCleanReport report = service.DeleteLeftovers(leftovers);
        Assert.Equal(1, report.DeletedDirectories);
        Assert.Equal(1024, report.FreedBytes);
        Assert.False(Directory.Exists(leftoverDir));
    }
}
