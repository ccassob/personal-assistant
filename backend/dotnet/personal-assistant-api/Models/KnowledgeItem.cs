namespace PersonalAssistant.Api.Models;

public class KnowledgeItem
{
    public int Id { get; set; }
    public int NodeId { get; set; }
    public string Title { get; set; } = "";
    public string Kind { get; set; } = "Read"; // Read | Practice | Question
    public string? Url { get; set; }
    public int Points { get; set; } = 1;
    public int Order { get; set; }
    public bool IsDone { get; set; }
    public DateOnly? CompletedAt { get; set; }
    public string Notes { get; set; } = "";
}
