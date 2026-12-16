namespace PersonalAssistant.Api.Models;

public class KnowledgeNode
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Color { get; set; } = "#6c757d";
    public string Icon { get; set; } = "";
    public string Notes { get; set; } = "";
    public int? ParentId { get; set; }
    public double? X { get; set; }
    public double? Y { get; set; }
    public string UserId { get; set; } = "";
}
