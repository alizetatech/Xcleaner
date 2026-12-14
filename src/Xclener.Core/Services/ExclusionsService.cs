using System.Text.Json;

namespace Xclener.Core.Services;

/// <summary>
/// Manages user-defined folder or file path exclusions persisted as JSON.
/// </summary>
public sealed class ExclusionsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _storagePath;

    public ExclusionsService(string? storagePath = null)
    {
        if (!string.IsNullOrWhiteSpace(storagePath))
        {
            _storagePath = storagePath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _storagePath = Path.Combine(appData, "Xclener", "exclusions.json");
        }
    }

    public IReadOnlyList<string> Load()
    {
        try
        {
            if (!File.Exists(_storagePath))
            {
                return [];
            }

            string json = File.ReadAllText(_storagePath);
            List<string>? items = JsonSerializer.Deserialize<List<string>>(json, JsonOptions);
            return items?
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public void Save(IEnumerable<string> exclusions)
    {
        string? dir = Path.GetDirectoryName(_storagePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        List<string> normalized = exclusions
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        string json = JsonSerializer.Serialize(normalized, JsonOptions);
        File.WriteAllText(_storagePath, json);
    }

    public static bool IsExcluded(string filePath, IReadOnlyList<string> exclusions)
    {
        if (exclusions.Count == 0)
        {
            return false;
        }

        string fullTarget = Path.GetFullPath(filePath);

        foreach (string exclusion in exclusions)
        {
            if (string.IsNullOrWhiteSpace(exclusion))
            {
                continue;
            }

            // Support exact file match, directory prefix match, or simple substring/extension pattern (e.g. ".log").
            if (exclusion.StartsWith('*') && exclusion.Length > 1)
            {
                if (fullTarget.EndsWith(exclusion[1..], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            else if (Path.IsPathRooted(exclusion))
            {
                string fullExcl = Path.GetFullPath(exclusion)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                if (string.Equals(fullTarget, fullExcl, StringComparison.OrdinalIgnoreCase) ||
                    fullTarget.StartsWith(fullExcl + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            else if (fullTarget.Contains(exclusion, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
