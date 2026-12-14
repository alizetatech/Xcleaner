using Xclener.Core.AI;

namespace Xclener.Core.Tests;

public sealed class MultiAgentAnalyzerTests
{
    private sealed class FakeLlmClient : ILlmClient
    {
        public Task<string> CompleteAsync(
            AiConfig config,
            string systemPrompt,
            string userPrompt,
            CancellationToken cancellationToken = default)
        {
            if (systemPrompt.Contains("Agente 1", StringComparison.Ordinal))
            {
                return Task.FromResult("Informe Agente 1: 1.5 GB en temporales seguros.");
            }

            if (systemPrompt.Contains("Agente 2", StringComparison.Ordinal))
            {
                return Task.FromResult("Informe Agente 2: 2 apps de inicio opcionales.");
            }

            return Task.FromResult("""
                ```json
                {
                  "healthScore": 84,
                  "verdictTitle": "Sistema en buen estado con margen de mejora",
                  "executiveSummary": "Tienes espacio recuperable en temporales y dos entradas de inicio opcionales.",
                  "priorityActions": ["Limpiar archivos temporales", "Deshabilitar actualizador innecesario"],
                  "safetyWarnings": ["No deshabilites el antivirus del sistema"]
                }
                ```
                """);
        }
    }

    [Fact]
    public async Task AnalyzeAsync_OrchestratesThreeAgents_AndParsesVerdict()
    {
        var analyzer = new MultiAgentAnalyzerService(new FakeLlmClient());
        var config = new AiConfig(AiProviderKind.Gemini, "fake-key", "gemini-2.5-flash");
        var snapshot = new SystemSnapshot(
            IsAdmin: false,
            RecycleBinBytes: 1024 * 1024,
            RecycleBinItems: 5,
            TempScanSummaries: ["Temporales: 10 archivos (1.5 GB)"],
            StartupSummaries: ["ExampleApp [Usuario (HKCU)] - Habilitado: C:\\app.exe"],
            LargeFileSummaries: [],
            DuplicateSummaries: []);

        MultiAgentAnalysisResult result = await analyzer.AnalyzeAsync(config, snapshot);

        Assert.Contains("Informe Agente 1", result.StorageAgentReport);
        Assert.Contains("Informe Agente 2", result.StartupAgentReport);
        Assert.Equal(84, result.Verdict.HealthScore);
        Assert.Equal("Sistema en buen estado con margen de mejora", result.Verdict.VerdictTitle);
        Assert.Equal(2, result.Verdict.PriorityActions.Count);
        Assert.Single(result.Verdict.SafetyWarnings);
    }
}
