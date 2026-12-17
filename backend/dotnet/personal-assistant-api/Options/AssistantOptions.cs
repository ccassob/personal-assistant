namespace PersonalAssistant.Api.Options;

public class AssistantOptions
{
    // OpenAI-compatible endpoint of the Foundry resource, e.g. https://<resource>.openai.azure.com/openai/v1/
    public string Endpoint { get; set; } = "";

    // Name of the model deployment (gpt-5-mini).
    public string Deployment { get; set; } = "";

    // Optional. Empty means Entra ID auth (managed identity in Azure, developer login locally).
    public string ApiKey { get; set; } = "";

    public int MaxMessages { get; set; } = 20;
    public int MaxMessageChars { get; set; } = 2000;

    // gpt-5-mini is a reasoning model: this budget also covers its hidden reasoning tokens.
    public int MaxOutputTokens { get; set; } = 4000;

    public int RequestsPerMinute { get; set; } = 10;
}
