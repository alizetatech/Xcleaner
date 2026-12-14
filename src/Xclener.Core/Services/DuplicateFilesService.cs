using System.Security.Cryptography;
using Xclener.Core.Models;

namespace Xclener.Core.Services;

public sealed record DuplicateGroup(
    long FileSizeBytes,
    string Sha256Hash,
    IReadOnlyList<LargeFileEntry> Files)
{
    public long WastedBytes => FileSizeBytes * Math.Max(0, Files.Count - 1);
}

/// <summary>
/// Finds exact duplicate files by grouping by size first, then computing SHA-256 only on size collisions.
/// </summary>
public sealed class DuplicateFilesService
{
    public Task<IReadOnlyList<DuplicateGroup>> FindDuplicatesAsync(
        string rootDirectory,
        long minSizeBytes = 1024,
        IProgress<ProgressInfo>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<DuplicateGroup>>(() =>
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

            var bySize = new Dictionary<long, List<FileInfo>>();
            int scanned = 0;

            var dirInfo = new DirectoryInfo(rootDirectory);
            foreach (FileInfo file in dirInfo.EnumerateFiles("*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                scanned++;

                if (scanned % 500 == 0)
                {
                    progress?.Report(new ProgressInfo(
                        rootDirectory,
                        scanned,
                        0,
                        $"Indexando archivos ({scanned})..."));
                }

                try
                {
                    long len = file.Length;
                    if (len < minSizeBytes)
                    {
                        continue;
                    }

                    if (!bySize.TryGetValue(len, out List<FileInfo>? list))
                    {
                        list = [];
                        bySize[len] = list;
                    }
                    list.Add(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Skip inaccessible or transient files.
                }
            }

            var candidates = bySize.Values.Where(g => g.Count > 1).ToList();
            var groups = new List<DuplicateGroup>();

            for (int i = 0; i < candidates.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                List<FileInfo> sameSizeFiles = candidates[i];

                progress?.Report(new ProgressInfo(
                    rootDirectory,
                    i + 1,
                    candidates.Count,
                    $"Comparando firmas SHA-256 ({i + 1}/{candidates.Count})..."));

                var byHash = new Dictionary<string, List<LargeFileEntry>>(StringComparer.Ordinal);
                foreach (FileInfo file in sameSizeFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string? hash = TryComputeSha256(file.FullName);
                    if (hash is null)
                    {
                        continue;
                    }

                    if (!byHash.TryGetValue(hash, out List<LargeFileEntry>? entries))
                    {
                        entries = [];
                        byHash[hash] = entries;
                    }

                    entries.Add(new LargeFileEntry(
                        file.Name,
                        file.FullName,
                        file.DirectoryName ?? string.Empty,
                        file.Length,
                        file.LastWriteTimeUtc));
                }

                foreach (KeyValuePair<string, List<LargeFileEntry>> kvp in byHash)
                {
                    if (kvp.Value.Count > 1)
                    {
                        groups.Add(new DuplicateGroup(
                            kvp.Value[0].SizeBytes,
                            kvp.Key,
                            kvp.Value.OrderBy(f => f.FullPath, StringComparer.OrdinalIgnoreCase).ToList()));
                    }
                }
            }

            progress?.Report(new ProgressInfo(
                rootDirectory,
                candidates.Count,
                candidates.Count,
                $"Análisis completado: {groups.Count} grupos de duplicados."));

            return groups
                .OrderByDescending(g => g.WastedBytes)
                .ToList();
        }, cancellationToken);
    }

    private static string? TryComputeSha256(string filePath)
    {
        try
        {
            using FileStream stream = File.OpenRead(filePath);
            byte[] hash = SHA256.HashData(stream);
            return Convert.ToHexString(hash);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
