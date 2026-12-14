using Xclener.Core.Models;
using Xclener.Core.Services;

namespace Xclener.Core.Tests;

public sealed class ScannerAndCleanerTests : IDisposable
{
    private readonly string _tempRoot;

    public ScannerAndCleanerTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "Xclener_Tests_" + Guid.NewGuid().ToString("N"));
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
    public async Task ScanAsync_RespectsMinimumAge_AndDoesNotDeleteFiles()
    {
        string oldFile = Path.Combine(_tempRoot, "old.tmp");
        string newFile = Path.Combine(_tempRoot, "new.tmp");

        await File.WriteAllBytesAsync(oldFile, new byte[1024]);
        await File.WriteAllBytesAsync(newFile, new byte[2048]);
        File.SetLastWriteTimeUtc(oldFile, DateTime.UtcNow.AddHours(-2));
        File.SetLastWriteTimeUtc(newFile, DateTime.UtcNow);

        var rule = new CleanerRule(
            Id: "test-age",
            Name: "Test Age",
            Description: "Test",
            Category: CleanerCategory.System,
            Directories: [_tempRoot],
            MinimumAge: TimeSpan.FromMinutes(30));

        var scanner = new ScannerService();
        IReadOnlyList<RuleScanResult> results = await scanner.ScanAsync([rule]);

        RuleScanResult result = Assert.Single(results);
        Assert.Equal(1, result.FileCount);
        Assert.Equal(1024, result.TotalBytes);
        Assert.Equal(oldFile, result.Files[0].FullPath);
        Assert.True(File.Exists(oldFile));
        Assert.True(File.Exists(newFile));
    }

    [Fact]
    public async Task CleanAsync_DeletesScannedFiles_RemovesEmptySubdirs_AndSkipsLockedFiles()
    {
        string subDir = Path.Combine(_tempRoot, "nested");
        Directory.CreateDirectory(subDir);

        string deletableFile = Path.Combine(subDir, "cache.dat");
        string lockedFile = Path.Combine(_tempRoot, "locked.dat");

        await File.WriteAllBytesAsync(deletableFile, new byte[512]);
        await File.WriteAllBytesAsync(lockedFile, new byte[256]);

        var rule = new CleanerRule(
            Id: "test-clean",
            Name: "Test Clean",
            Description: "Test",
            Category: CleanerCategory.Browsers,
            Directories: [_tempRoot]);

        var scanner = new ScannerService();
        IReadOnlyList<RuleScanResult> scanResults = await scanner.ScanAsync([rule]);

        using var lockStream = new FileStream(lockedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var cleaner = new CleanerService();
        IReadOnlyList<CleanResult> cleanResults = await cleaner.CleanAsync(scanResults);

        CleanResult result = Assert.Single(cleanResults);
        Assert.Equal(1, result.DeletedFilesCount);
        Assert.Equal(512, result.FreedBytes);
        Assert.Single(result.SkippedFiles);
        Assert.Equal(lockedFile, result.SkippedFiles[0].FullPath);

        Assert.False(File.Exists(deletableFile));
        Assert.False(Directory.Exists(subDir));
        Assert.True(Directory.Exists(_tempRoot));
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1048576, "1 MB")]
    public void ByteFormatter_FormatsExpectedUnits(long bytes, string expected)
    {
        Assert.Equal(expected, ByteFormatter.Format(bytes));
    }
}
