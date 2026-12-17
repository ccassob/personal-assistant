namespace PersonalAssistant.Api.Models;

public class ChatTurn
{
    // "user" | "assistant"
    public string Role { get; set; } = "";
    public string Content { get; set; } = "";
}

public class AssistantChatRequest
{
    public List<ChatTurn> Messages { get; set; } = [];

    // The browser sends its own date: the server runs in UTC and may already be on another day.
    public DateOnly? Today { get; set; }
}

public class AssistantChatResponse
{
    public string Reply { get; set; } = "";
}
