using Xclener.Core.Models;

namespace Xclener.Core.Services;

public sealed record LargeFileEntry(
    string FileName,
    string FullPath,
    string DirectoryPath,
    long SizeBytes,
    DateTime LastModifiedUtc);

/// <summary>
/// Scans a directory tree for files exceeding a minimum byte threshold.
/// </summary>
public sealed class LargeFilesService
{
    public Task<IReadOnlyList<LargeFileEntry>> FindLargeFilesAsync(
        string rootDirectory,
        long minSizeBytes,
        int maxResults = 200,
        IProgress<ProgressInfo>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<LargeFileEntry>>(() =>
        {
            if (string.IsNullOrWhiteSpace(rootDirectory) || !Directory.Exists(rootDirectory))
            {
                return [];
            }

            var options = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
            };

            var matches = new List<LargeFileEntry>();
            int scannedCount = 0;

            var dirInfo = new DirectoryInfo(rootDirectory);
            foreach (FileInfo file in dirInfo.EnumerateFiles("*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                scannedCount++;

                if (scannedCount % 500 == 0)
                {
                    progress?.Report(new ProgressInfo(
                        rootDirectory,
                        scannedCount,
                        0,
                        $"Escaneados {scannedCount} archivos... ({matches.Count} grandes encontrados)"));
                }

                try
                {
                    if (file.Length >= minSizeBytes)
                    {
                        matches.Add(new LargeFileEntry(
                            file.Name,
                            file.FullName,
                            file.DirectoryName ?? string.Empty,
                            file.Length,
                            file.LastWriteTimeUtc));
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Skip files that disappear or deny metadata access mid-scan.
                }
            }

            progress?.Report(new ProgressInfo(
                rootDirectory,
                scannedCount,
                scannedCount,
                $"Escaneo completado: {matches.Count} archivos encontrados."));

            return matches
                .OrderByDescending(f => f.SizeBytes)
                .Take(maxResults)
                .ToList();
        }, cancellationToken);
    }

    public bool TryDeleteFile(string fullPath, out string? error)
    {
        try
        {
            if (!File.Exists(fullPath))
            {
                error = "El archivo ya no existe.";
                return false;
            }

            FileAttributes attrs = File.GetAttributes(fullPath);
            if ((attrs & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(fullPath, attrs & ~FileAttributes.ReadOnly);
            }

            File.Delete(fullPath);
            error = null;
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            error = "Acceso denegado.";
            return false;
        }
        catch (IOException)
        {
            error = "El archivo está en uso.";
            return false;
        }
    }
}
