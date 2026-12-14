using Xclener.Core.Services;

namespace Xclener.Core.Tests;

public sealed class DuplicateFilesServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public DuplicateFilesServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "Xclener_Dup_" + Guid.NewGuid().ToString("N"));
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
    public async Task FindDuplicatesAsync_GroupsSameContent_AndIgnoresSameSizeDifferentContent()
    {
        byte[] contentA = Enumerable.Range(0, 2048).Select(i => (byte)(i % 251)).ToArray();
        byte[] contentB = Enumerable.Range(0, 2048).Select(i => (byte)((i + 1) % 251)).ToArray();

        string dup1 = Path.Combine(_tempRoot, "a1.bin");
        string dup2 = Path.Combine(_tempRoot, "a2.bin");
        string uniqueSameSize = Path.Combine(_tempRoot, "b.bin");

        await File.WriteAllBytesAsync(dup1, contentA);
        await File.WriteAllBytesAsync(dup2, contentA);
        await File.WriteAllBytesAsync(uniqueSameSize, contentB);

        var service = new DuplicateFilesService();
        IReadOnlyList<DuplicateGroup> groups = await service.FindDuplicatesAsync(_tempRoot, minSizeBytes: 1024);

        DuplicateGroup group = Assert.Single(groups);
        Assert.Equal(2048, group.FileSizeBytes);
        Assert.Equal(2048, group.WastedBytes);
        Assert.Equal(2, group.Files.Count);
        Assert.Contains(group.Files, f => f.FullPath == dup1);
        Assert.Contains(group.Files, f => f.FullPath == dup2);
    }
}
