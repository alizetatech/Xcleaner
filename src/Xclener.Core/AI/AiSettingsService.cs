using System.Text.Json;

namespace Xclener.Core.AI;

public sealed record SavedAiSettings(AiProviderKind Provider, string ModelName);

/// <summary>
/// Persists non-sensitive AI provider preferences (provider and model name) in AppData.
/// </summary>
public sealed class AiSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path;

    public AiSettingsService(string? path = null)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            _path = path;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _path = Path.Combine(appData, "Xclener", "ai-settings.json");
        }
    }

    public SavedAiSettings Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                SavedAiSettings? loaded = JsonSerializer.Deserialize<SavedAiSettings>(File.ReadAllText(_path), JsonOptions);
                if (loaded is not null)
                {
                    return loaded;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Fall back to defaults.
        }

        return new SavedAiSettings(AiProviderKind.Gemini, AiConfig.GetDefaultModel(AiProviderKind.Gemini));
    }

    public void Save(SavedAiSettings settings)
    {
        string? dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(_path, JsonSerializer.Serialize(settings, JsonOptions));
    }
}
