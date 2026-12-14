using Xclener.Core.Models;
using Xclener.Core.Services;

namespace Xclener.Core.Tests;

public sealed class ExclusionsServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public ExclusionsServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "Xclener_Excl_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void SaveAndLoad_PersistsNormalizedUniqueExclusions()
    {
        string jsonPath = Path.Combine(_tempRoot, "exclusions.json");
        var service = new ExclusionsService(jsonPath);

        service.Save(["  C:\\KeepMe  ", "c:\\keepme", "*.log", ""]);
        IReadOnlyList<string> loaded = service.Load();

        Assert.Equal(2, loaded.Count);
        Assert.Contains("C:\\KeepMe", loaded);
        Assert.Contains("*.log", loaded);
    }

    [Fact]
    public async Task ScanAsync_SkipsExcludedFoldersAndPatterns()
    {
        string protectedDir = Path.Combine(_tempRoot, "protected");
        Directory.CreateDirectory(protectedDir);

        string keptInProtected = Path.Combine(protectedDir, "data.tmp");
        string keptByPattern = Path.Combine(_tempRoot, "important.log");
        string scannedFile = Path.Combine(_tempRoot, "junk.tmp");

        await File.WriteAllBytesAsync(keptInProtected, new byte[256]);
        await File.WriteAllBytesAsync(keptByPattern, new byte[512]);
        await File.WriteAllBytesAsync(scannedFile, new byte[128]);

        var rule = new CleanerRule(
            Id: "test-excl",
            Name: "Test Exclusions",
            Description: "Test",
            Category: CleanerCategory.System,
            Directories: [_tempRoot]);

        var scanner = new ScannerService();
        IReadOnlyList<RuleScanResult> results = await scanner.ScanAsync(
            [rule],
            exclusions: [protectedDir, "*.log"]);

        RuleScanResult result = Assert.Single(results);
        Assert.Equal(1, result.FileCount);
        Assert.Equal(scannedFile, result.Files[0].FullPath);
    }
}
