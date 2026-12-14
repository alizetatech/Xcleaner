using Xclener.Core.Models;

namespace Xclener.Core.Services;

/// <summary>
/// Safely deletes files identified during a scan, recording any locked or inaccessible files.
/// </summary>
public sealed class CleanerService
{
    public Task<IReadOnlyList<CleanResult>> CleanAsync(
        IEnumerable<RuleScanResult> scanResults,
        IProgress<ProgressInfo>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<CleanResult>>(() =>
        {
            var targets = scanResults.Where(r => r.FileCount > 0).ToList();
            var results = new List<CleanResult>(targets.Count);

            for (int i = 0; i < targets.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RuleScanResult target = targets[i];

                progress?.Report(new ProgressInfo(
                    target.Rule.Name,
                    i,
                    targets.Count,
                    $"Limpiando: {target.Rule.Name}..."));

                results.Add(CleanRule(target, cancellationToken));
            }

            progress?.Report(new ProgressInfo(
                string.Empty,
                targets.Count,
                targets.Count,
                "Limpieza finalizada."));

            return results;
        }, cancellationToken);
    }

    private static CleanResult CleanRule(RuleScanResult target, CancellationToken cancellationToken)
    {
        int deletedCount = 0;
        long freedBytes = 0;
        var skipped = new List<SkippedFileInfo>();

        foreach (ScannedFile file in target.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                if (!File.Exists(file.FullPath))
                {
                    continue;
                }

                // Clear ReadOnly attribute if set on a temp/cache file before deleting.
                FileAttributes attrs = File.GetAttributes(file.FullPath);
                if ((attrs & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(file.FullPath, attrs & ~FileAttributes.ReadOnly);
                }

                File.Delete(file.FullPath);
                deletedCount++;
                freedBytes += file.SizeBytes;
            }
            catch (UnauthorizedAccessException)
            {
                skipped.Add(new SkippedFileInfo(file.FullPath, "Acceso denegado"));
            }
            catch (IOException)
            {
                skipped.Add(new SkippedFileInfo(file.FullPath, "Archivo en uso"));
            }
        }

        if (target.Rule.IncludeSubdirectories)
        {
            foreach (string rootDir in target.Rule.Directories)
            {
                TryRemoveEmptySubdirectories(rootDir, cancellationToken);
            }
        }

        return new CleanResult(
            target.Rule.Id,
            target.Rule.Name,
            deletedCount,
            freedBytes,
            skipped);
    }

    private static void TryRemoveEmptySubdirectories(string rootDir, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir))
        {
            return;
        }

        try
        {
            foreach (string subDir in Directory.EnumerateDirectories(rootDir))
            {
                cancellationToken.ThrowIfCancellationRequested();
                TryDeleteDirectoryTreeIfEmpty(subDir, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // Ignore inaccessible directories cleanly.
        }
    }

    private static void TryDeleteDirectoryTreeIfEmpty(string dirPath, CancellationToken cancellationToken)
    {
        try
        {
            foreach (string child in Directory.EnumerateDirectories(dirPath))
            {
                cancellationToken.ThrowIfCancellationRequested();
                TryDeleteDirectoryTreeIfEmpty(child, cancellationToken);
            }

            if (!Directory.EnumerateFileSystemEntries(dirPath).Any())
            {
                Directory.Delete(dirPath, recursive: false);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // Directory or child is in use; skip without failing the overall clean.
        }
    }
}
