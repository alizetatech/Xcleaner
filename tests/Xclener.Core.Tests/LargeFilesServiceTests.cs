using Xclener.Core.Services;

namespace Xclener.Core.Tests;

public sealed class LargeFilesServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public LargeFilesServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "Xclener_LargeFiles_" + Guid.NewGuid().ToString("N"));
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
    public async Task FindLargeFilesAsync_FiltersAndSortsDescending()
    {
        string smallFile = Path.Combine(_tempRoot, "small.bin");
        string mediumFile = Path.Combine(_tempRoot, "medium.bin");
        string largeFile = Path.Combine(_tempRoot, "large.bin");

        await File.WriteAllBytesAsync(smallFile, new byte[100]);
        await File.WriteAllBytesAsync(mediumFile, new byte[1024]);
        await File.WriteAllBytesAsync(largeFile, new byte[4096]);

        var service = new LargeFilesService();
        IReadOnlyList<LargeFileEntry> results = await service.FindLargeFilesAsync(_tempRoot, minSizeBytes: 512);

        Assert.Equal(2, results.Count);
        Assert.Equal(largeFile, results[0].FullPath);
        Assert.Equal(mediumFile, results[1].FullPath);
    }
}
