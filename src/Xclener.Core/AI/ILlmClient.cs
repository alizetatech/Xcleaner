namespace Xclener.Core.AI;

public interface ILlmClient
{
    Task<string> CompleteAsync(
        AiConfig config,
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default);
}
