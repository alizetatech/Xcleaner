using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Xclener.Core.AI;

/// <summary>
/// Lightweight REST client supporting Google Gemini and OpenAI Chat Completions APIs.
/// </summary>
public sealed class CloudLlmClient : ILlmClient
{
    private static readonly HttpClient SharedHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(90)
    };

    public async Task<string> CompleteAsync(
        AiConfig config,
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(config.ApiKey))
        {
            throw new InvalidOperationException("Debes ingresar una API Key válida.");
        }

        string model = string.IsNullOrWhiteSpace(config.ModelName)
            ? AiConfig.GetDefaultModel(config.Provider)
            : config.ModelName.Trim();

        return config.Provider switch
        {
            AiProviderKind.Gemini => await CallGeminiAsync(config.ApiKey.Trim(), model, systemPrompt, userPrompt, cancellationToken),
            AiProviderKind.OpenAI => await CallOpenAiAsync(config.ApiKey.Trim(), model, systemPrompt, userPrompt, cancellationToken),
            _ => throw new NotSupportedException($"Proveedor no soportado: {config.Provider}")
        };
    }

    private static async Task<string> CallGeminiAsync(
        string apiKey,
        string model,
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken)
    {
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(apiKey)}";

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = systemPrompt } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = userPrompt } }
                }
            },
            generationConfig = new
            {
                temperature = 0.2
            }
        };

        using HttpResponseMessage response = await SharedHttpClient.PostAsJsonAsync(url, payload, cancellationToken);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Error de Gemini API ({(int)response.StatusCode}): {ExtractErrorMessage(body)}");
        }

        using JsonDocument doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("candidates", out JsonElement candidates) &&
            candidates.GetArrayLength() > 0 &&
            candidates[0].TryGetProperty("content", out JsonElement content) &&
            content.TryGetProperty("parts", out JsonElement parts) &&
            parts.GetArrayLength() > 0 &&
            parts[0].TryGetProperty("text", out JsonElement textEl))
        {
            return textEl.GetString() ?? string.Empty;
        }

        throw new InvalidOperationException("La respuesta de Gemini no contenía texto.");
    }

    private static async Task<string> CallOpenAiAsync(
        string apiKey,
        string model,
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var payload = new
        {
            model,
            temperature = 0.2,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        };

        request.Content = JsonContent.Create(payload);

        using HttpResponseMessage response = await SharedHttpClient.SendAsync(request, cancellationToken);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Error de OpenAI API ({(int)response.StatusCode}): {ExtractErrorMessage(body)}");
        }

        using JsonDocument doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("choices", out JsonElement choices) &&
            choices.GetArrayLength() > 0 &&
            choices[0].TryGetProperty("message", out JsonElement message) &&
            message.TryGetProperty("content", out JsonElement contentEl))
        {
            return contentEl.GetString() ?? string.Empty;
        }

        throw new InvalidOperationException("La respuesta de OpenAI no contenía texto.");
    }

    private static string ExtractErrorMessage(string rawJson)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.TryGetProperty("error", out JsonElement err) &&
                err.TryGetProperty("message", out JsonElement msg))
            {
                return msg.GetString() ?? rawJson;
            }
        }
        catch (JsonException)
        {
            // Return raw body snippet if not valid JSON.
        }

        return rawJson.Length > 300 ? rawJson[..300] + "..." : rawJson;
    }
}
