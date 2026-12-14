namespace Xclener.Core.Models;

/// <summary>
/// Defines a safe target location and matching criteria for scanning and cleaning.
/// </summary>
public sealed record CleanerRule(
    string Id,
    string Name,
    string Description,
    CleanerCategory Category,
    IReadOnlyList<string> Directories,
    string SearchPattern = "*",
    bool IncludeSubdirectories = true,
    TimeSpan? MinimumAge = null,
    bool RequiresAdmin = false,
    bool EnabledByDefault = true);
