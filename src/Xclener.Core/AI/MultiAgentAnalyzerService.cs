using System.Text;
using System.Text.Json;
using Xclener.Core.Services;

namespace Xclener.Core.AI;

/// <summary>
/// Orchestrates three specialized AI agents to produce a deep system analysis and final verdict.
/// </summary>
public sealed class MultiAgentAnalyzerService
{
    private readonly ILlmClient _llmClient;

    public MultiAgentAnalyzerService(ILlmClient? llmClient = null)
    {
        _llmClient = llmClient ?? new CloudLlmClient();
    }

    public async Task<MultiAgentAnalysisResult> AnalyzeAsync(
        AiConfig config,
        SystemSnapshot snapshot,
        IProgress<AgentProgressInfo>? progress = null,
        CancellationToken cancellationToken = default)
    {
        string storageContext = BuildStorageContext(snapshot);
        string startupContext = BuildStartupContext(snapshot);

        progress?.Report(new AgentProgressInfo(
            "Agentes 1 y 2",
            "Ejecutando Auditor de Almacenamiento y Analista de Inicio en paralelo...",
            1,
            3));

        Task<string> storageTask = _llmClient.CompleteAsync(
            config,
            "Eres el Agente 1 (Auditor de Almacenamiento) de Xclener en Windows. " +
            "Analiza exclusivamente los metadatos proporcionados (temporales, papelera, archivos grandes, duplicados). " +
            "Responde en español, de forma concisa y técnica: identifica los principales focos de desperdicio de espacio, " +
            "qué se puede limpiar de forma segura y qué archivos grandes requieren revisión manual antes de borrar.",
            storageContext,
            cancellationToken);

        Task<string> startupTask = _llmClient.CompleteAsync(
            config,
            "Eres el Agente 2 (Analista de Inicio y Riesgo) de Xclener en Windows. " +
            "Analiza las entradas de inicio de Windows (HKCU/HKLM) y permisos actuales. " +
            "Responde en español, de forma concisa: indica qué programas de inicio suelen ser seguros de deshabilitar " +
            "para acelerar el arranque, cuáles NO deben tocarse (seguridad, drivers, sistema) y cualquier entrada sospechosa o redundante.",
            startupContext,
            cancellationToken);

        await Task.WhenAll(storageTask, startupTask);

        string storageReport = await storageTask;
        string startupReport = await startupTask;

        progress?.Report(new AgentProgressInfo(
            "Agente 3 (Juez)",
            "Sintetizando informes y emitiendo veredicto final...",
            2,
            3));

        string judgeUserPrompt =
            $"Estado general:\n- Administrador: {(snapshot.IsAdmin ? "Sí" : "No")}\n" +
            $"- Papelera: {snapshot.RecycleBinItems} elementos ({ByteFormatter.Format(snapshot.RecycleBinBytes)})\n\n" +
            $"=== INFORME AGENTE 1 (ALMACENAMIENTO) ===\n{storageReport}\n\n" +
            $"=== INFORME AGENTE 2 (INICIO Y RIESGO) ===\n{startupReport}";

        string judgeRaw = await _llmClient.CompleteAsync(
            config,
            "Eres el Agente 3 (Juez Final) de Xclener. Consolida los informes de los Agentes 1 y 2 y emite un veredicto final en español. " +
            "Responde ÚNICAMENTE con un JSON válido (sin texto adicional fuera del JSON) con esta estructura exacta:\n" +
            "{\n" +
            "  \"healthScore\": 0-100,\n" +
            "  \"verdictTitle\": \"Título breve del estado del PC\",\n" +
            "  \"executiveSummary\": \"Resumen claro de 2-3 oraciones\",\n" +
            "  \"priorityActions\": [\"Acción 1\", \"Acción 2\", \"Acción 3\"],\n" +
            "  \"safetyWarnings\": [\"Advertencia 1\"]\n" +
            "}",
            judgeUserPrompt,
            cancellationToken);

        FinalVerdict verdict = ParseVerdict(judgeRaw);

        progress?.Report(new AgentProgressInfo(
            "Completado",
            "Veredicto final emitido.",
            3,
            3));

        return new MultiAgentAnalysisResult(storageReport, startupReport, verdict);
    }

    internal static FinalVerdict ParseVerdict(string rawResponse)
    {
        string cleaned = StripMarkdownCodeFence(rawResponse);

        try
        {
            using JsonDocument doc = JsonDocument.Parse(cleaned);
            JsonElement root = doc.RootElement;

            int score = root.TryGetProperty("healthScore", out JsonElement sEl) && sEl.TryGetInt32(out int parsedScore)
                ? Math.Clamp(parsedScore, 0, 100)
                : 70;

            string title = root.TryGetProperty("verdictTitle", out JsonElement tEl) && tEl.ValueKind == JsonValueKind.String
                ? tEl.GetString() ?? "Veredicto del sistema"
                : "Veredicto del sistema";

            string summary = root.TryGetProperty("executiveSummary", out JsonElement sumEl) && sumEl.ValueKind == JsonValueKind.String
                ? sumEl.GetString() ?? cleaned
                : cleaned;

            List<string> actions = ReadStringArray(root, "priorityActions");
            List<string> warnings = ReadStringArray(root, "safetyWarnings");

            return new FinalVerdict(score, title, summary, actions, warnings);
        }
        catch (JsonException)
        {
            return new FinalVerdict(
                HealthScore: 70,
                VerdictTitle: "Veredicto del sistema",
                ExecutiveSummary: rawResponse.Trim(),
                PriorityActions: [],
                SafetyWarnings: []);
        }
    }

    private static string StripMarkdownCodeFence(string text)
    {
        string trimmed = text.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            int firstNewline = trimmed.IndexOf('\n');
            if (firstNewline >= 0)
            {
                trimmed = trimmed[(firstNewline + 1)..];
            }
            if (trimmed.EndsWith("```", StringComparison.Ordinal))
            {
                trimmed = trimmed[..^3];
            }
        }
        return trimmed.Trim();
    }

    private static List<string> ReadStringArray(JsonElement root, string propertyName)
    {
        var list = new List<string>();
        if (root.TryGetProperty(propertyName, out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in arr.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    string? val = item.GetString();
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        list.Add(val.Trim());
                    }
                }
            }
        }
        return list;
    }

    private static string BuildStorageContext(SystemSnapshot snapshot)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Papelera de reciclaje: {snapshot.RecycleBinItems} elementos ({ByteFormatter.Format(snapshot.RecycleBinBytes)})");
        sb.AppendLine("\nCategorías de temporales/caché:");
        AppendLinesOrEmpty(sb, snapshot.TempScanSummaries, "No escaneado todavía.");
        sb.AppendLine("\nArchivos grandes detectados (top):");
        AppendLinesOrEmpty(sb, snapshot.LargeFileSummaries, "Sin datos de archivos grandes.");
        sb.AppendLine("\nGrupos de duplicados:");
        AppendLinesOrEmpty(sb, snapshot.DuplicateSummaries, "Sin datos de duplicados.");
        return sb.ToString();
    }

    private static string BuildStartupContext(SystemSnapshot snapshot)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Ejecutando como Administrador: {(snapshot.IsAdmin ? "Sí" : "No")}");
        sb.AppendLine("\nProgramas al inicio de Windows:");
        AppendLinesOrEmpty(sb, snapshot.StartupSummaries, "No se detectaron entradas.");
        return sb.ToString();
    }

    private static void AppendLinesOrEmpty(StringBuilder sb, IReadOnlyList<string> lines, string emptyFallback)
    {
        if (lines.Count == 0)
        {
            sb.AppendLine($"- {emptyFallback}");
            return;
        }

        foreach (string line in lines)
        {
            sb.AppendLine($"- {line}");
        }
    }
}
