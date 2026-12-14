using Xclener.Core.Models;

namespace Xclener.Core.Services;

/// <summary>
/// Performs non-destructive dry-run scans of configured <see cref="CleanerRule"/> targets.
/// </summary>
public sealed class ScannerService
{
    public Task<IReadOnlyList<RuleScanResult>> ScanAsync(
        IEnumerable<CleanerRule> rules,
        IProgress<ProgressInfo>? progress = null,
        CancellationToken cancellationToken = default,
        IReadOnlyList<string>? exclusions = null)
    {
        return Task.Run<IReadOnlyList<RuleScanResult>>(() =>
        {
            var ruleList = rules.ToList();
            var results = new List<RuleScanResult>(ruleList.Count);
            DateTime utcNow = DateTime.UtcNow;
            IReadOnlyList<string> activeExclusions = exclusions ?? [];

            for (int i = 0; i < ruleList.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CleanerRule rule = ruleList[i];

                progress?.Report(new ProgressInfo(
                    rule.Name,
                    i,
                    ruleList.Count,
                    $"Analizando: {rule.Name}..."));

                RuleScanResult result = ScanRule(rule, utcNow, activeExclusions, cancellationToken);
                results.Add(result);
            }

            progress?.Report(new ProgressInfo(
                string.Empty,
                ruleList.Count,
                ruleList.Count,
                "Análisis completado."));

            return results;
        }, cancellationToken);
    }

    private static RuleScanResult ScanRule(
        CleanerRule rule,
        DateTime utcNow,
        IReadOnlyList<string> exclusions,
        CancellationToken cancellationToken)
    {
        var files = new List<ScannedFile>();
        long totalBytes = 0;
        string? warning = null;

        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = rule.IncludeSubdirectories,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
        };

        foreach (string directory in rule.Directories)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                continue;
            }

            try
            {
                var dirInfo = new DirectoryInfo(directory);
                foreach (FileInfo fileInfo in dirInfo.EnumerateFiles(rule.SearchPattern, options))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (ExclusionsService.IsExcluded(fileInfo.FullName, exclusions))
                    {
                        continue;
                    }

                    if (rule.MinimumAge.HasValue &&
                        utcNow - fileInfo.LastWriteTimeUtc < rule.MinimumAge.Value)
                    {
                        continue;
                    }

                    long length = fileInfo.Length;
                    files.Add(new ScannedFile(fileInfo.FullName, length));
                    totalBytes += length;
                }
            }
            catch (UnauthorizedAccessException)
            {
                warning = "Acceso denegado en algunas rutas (prueba ejecutar como administrador).";
            }
            catch (IOException ex)
            {
                warning = $"Error de lectura parcial: {ex.Message}";
            }
        }

        return new RuleScanResult(rule, files, totalBytes, warning);
    }
}
