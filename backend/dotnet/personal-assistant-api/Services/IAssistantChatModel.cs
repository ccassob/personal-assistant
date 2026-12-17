using PersonalAssistant.Api.Models;

namespace PersonalAssistant.Api.Services;

// Seam between the chatbot logic and the hosted model, so controller tests never reach Azure.
public interface IAssistantChatModel
{
    Task<string> CompleteAsync(string systemPrompt, IReadOnlyList<ChatTurn> messages, CancellationToken ct = default);
}
