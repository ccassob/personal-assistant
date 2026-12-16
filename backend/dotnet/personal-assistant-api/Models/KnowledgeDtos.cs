namespace PersonalAssistant.Api.Models;

public class KnowledgeNodeRequest
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Color { get; set; } = "#6c757d";
    public string Icon { get; set; } = "";
    public string Notes { get; set; } = "";
    public int? ParentId { get; set; }
}

public record KnowledgePositionRequest(double X, double Y);

public record KnowledgeLinkRequest(int FromNodeId, int ToNodeId, string Type);

public class KnowledgeItemRequest
{
    public string Title { get; set; } = "";
    public string Kind { get; set; } = "Read";
    public string? Url { get; set; }
    public int Points { get; set; } = 1;
    public bool IsDone { get; set; }
    public string Notes { get; set; } = "";
}

public record KnowledgeImportRequest(string Csv);

public record KnowledgeNodeResponse(
    int Id, string Name, string Description, string Color, string Icon, string Notes,
    int? ParentId, double? X, double? Y,
    int Mastery, string Status, bool Locked, int ItemCount, int DoneCount);

public record KnowledgeLinkResponse(int Id, int FromNodeId, int ToNodeId, string Type);

public record KnowledgeRecommendation(int NodeId, int Unlocks);

public record KnowledgeGraphResponse(
    List<KnowledgeNodeResponse> Nodes,
    List<KnowledgeLinkResponse> Links,
    List<KnowledgeRecommendation> Next);
