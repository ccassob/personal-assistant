using System.ClientModel;
using System.ClientModel.Primitives;
using Azure.Identity;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;
using PersonalAssistant.Api.Models;
using PersonalAssistant.Api.Options;

#pragma warning disable OPENAI001

namespace PersonalAssistant.Api.Services;

// Chat completions against a model deployed in Azure AI Foundry through its OpenAI-compatible v1 endpoint.
// Uses the API key when configured, otherwise Entra ID (managed identity in Azure, developer login locally).
public class AzureOpenAiChatModel(IOptions<AssistantOptions> options) : IAssistantChatModel
{
    private const string TokenScope = "https://ai.azure.com/.default";

    private readonly AssistantOptions _opts = options.Value;
    private readonly Lock _gate = new();
    private ChatClient? _client;

    public async Task<string> CompleteAsync(string systemPrompt, IReadOnlyList<ChatTurn> messages, CancellationToken ct = default)
    {
        var chat = new List<ChatMessage> { new SystemChatMessage(systemPrompt) };
        foreach (var turn in messages)
        {
            if (turn.Role == "assistant")
            {
                chat.Add(new AssistantChatMessage(turn.Content));
            }
            else
            {
                chat.Add(new UserChatMessage(turn.Content));
            }
        }

        var completionOptions = new ChatCompletionOptions { MaxOutputTokenCount = _opts.MaxOutputTokens };
        var result = await GetClient().CompleteChatAsync(chat, completionOptions, ct);
        var content = result.Value.Content;
        if (content.Count == 0)
        {
            return "";
        }

        return content[0].Text ?? "";
    }

    private ChatClient GetClient()
    {
        lock (_gate)
        {
            _client ??= CreateClient();

            return _client;
        }
    }

    private ChatClient CreateClient()
    {
        if (string.IsNullOrWhiteSpace(_opts.Endpoint) || string.IsNullOrWhiteSpace(_opts.Deployment))
        {
            throw new InvalidOperationException("Assistant:Endpoint and Assistant:Deployment are not configured.");
        }

        var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(_opts.Endpoint) };

        if (!string.IsNullOrWhiteSpace(_opts.ApiKey))
        {
            return new ChatClient(_opts.Deployment, new ApiKeyCredential(_opts.ApiKey), clientOptions);
        }

        var tokenPolicy = new BearerTokenPolicy(new DefaultAzureCredential(), TokenScope);

        return new ChatClient(_opts.Deployment, tokenPolicy, clientOptions);
    }
}
