namespace Xclener.Core.Models;

/// <summary>
/// Represents a single file discovered during a dry-run scan.
/// </summary>
public sealed record ScannedFile(string FullPath, long SizeBytes);

/// <summary>
/// Aggregated scan result for a single <see cref="CleanerRule"/>.
/// </summary>
public sealed record RuleScanResult(
    CleanerRule Rule,
    IReadOnlyList<ScannedFile> Files,
    long TotalBytes,
    string? Warning = null)
{
    public int FileCount => Files.Count;
}

/// <summary>
/// Details of a file that could not be deleted (e.g., locked by another process or access denied).
/// </summary>
public sealed record SkippedFileInfo(string FullPath, string Reason);

/// <summary>
/// Result of cleaning a single <see cref="CleanerRule"/>.
/// </summary>
public sealed record CleanResult(
    string RuleId,
    string RuleName,
    int DeletedFilesCount,
    long FreedBytes,
    IReadOnlyList<SkippedFileInfo> SkippedFiles);

/// <summary>
/// Progress payload emitted during scan or clean operations.
/// </summary>
public sealed record ProgressInfo(
    string CurrentRuleName,
    int ProcessedCount,
    int TotalCount,
    string Message);
