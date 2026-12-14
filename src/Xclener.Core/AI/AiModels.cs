namespace Xclener.Core.AI;

public enum AiProviderKind
{
    Gemini,
    OpenAI
}

public sealed record AiConfig(
    AiProviderKind Provider,
    string ApiKey,
    string ModelName)
{
    public static string GetDefaultModel(AiProviderKind provider) => provider switch
    {
        AiProviderKind.Gemini => "gemini-2.5-flash",
        AiProviderKind.OpenAI => "gpt-4o-mini",
        _ => "gemini-2.5-flash"
    };
}

/// <summary>
/// Metadata-only snapshot of the system passed to AI agents (no file contents are ever read or sent).
/// </summary>
public sealed record SystemSnapshot(
    bool IsAdmin,
    long RecycleBinBytes,
    long RecycleBinItems,
    IReadOnlyList<string> TempScanSummaries,
    IReadOnlyList<string> StartupSummaries,
    IReadOnlyList<string> LargeFileSummaries,
    IReadOnlyList<string> DuplicateSummaries);

public sealed record AgentProgressInfo(
    string AgentName,
    string StatusMessage,
    int Step,
    int TotalSteps);

public sealed record FinalVerdict(
    int HealthScore,
    string VerdictTitle,
    string ExecutiveSummary,
    IReadOnlyList<string> PriorityActions,
    IReadOnlyList<string> SafetyWarnings);

public sealed record MultiAgentAnalysisResult(
    string StorageAgentReport,
    string StartupAgentReport,
    FinalVerdict Verdict);
