namespace PersonalAssistant.Api.Models;

public class KnowledgeLink
{
    public int Id { get; set; }
    public int FromNodeId { get; set; }
    public int ToNodeId { get; set; }
    public string Type { get; set; } = "Prerequisite"; // Prerequisite | Related
    public string UserId { get; set; } = "";
}
