using System.Text;
using PersonalAssistant.Api.Models;

namespace PersonalAssistant.Api.Services;

/// <summary>Pure knowledge map rules: mastery, locks, recommendations and cycle detection.</summary>
public class KnowledgeMapService
{
    public const int MasteryThreshold = 80;
    public const string Prerequisite = "Prerequisite";
    public const string Related = "Related";

    private const int MaxRecommendations = 5;

    public KnowledgeGraphResponse BuildGraph(List<KnowledgeNode> nodes, List<KnowledgeLink> links, List<KnowledgeItem> items)
    {
        var children = nodes.Where(n => n.ParentId.HasValue).ToLookup(n => n.ParentId!.Value, n => n.Id);
        var itemsByNode = items.ToLookup(i => i.NodeId);
        var prerequisites = links.Where(l => l.Type == Prerequisite).ToList();

        var scores = new Dictionary<int, (int Mastery, int Count, int Done)>();
        foreach (var node in nodes)
        {
            // A group counts its own items plus every descendant's, so bigger nodes weigh more.
            var subtree = Descendants(node.Id, children).Append(node.Id);
            var scoped = subtree.SelectMany(id => itemsByNode[id]).ToList();
            var total = scoped.Sum(i => i.Points);
            var earned = scoped.Where(i => i.IsDone).Sum(i => i.Points);
            var mastery = 0;
            if (total > 0)
            {
                mastery = (int)Math.Round(100.0 * earned / total);
            }

            scores[node.Id] = (mastery, scoped.Count, scoped.Count(i => i.IsDone));
        }

        var locked = prerequisites
            .Where(l => scores.TryGetValue(l.FromNodeId, out var from) && from.Mastery < MasteryThreshold)
            .Select(l => l.ToNodeId)
            .ToHashSet();

        var responses = nodes.Select(n =>
        {
            var score = scores[n.Id];

            return new KnowledgeNodeResponse(
                n.Id, n.Name, n.Description, n.Color, n.Icon, n.Notes,
                n.ParentId, n.X, n.Y,
                score.Mastery, GetStatus(score.Mastery), locked.Contains(n.Id), score.Count, score.Done);
        }).ToList();

        var linkResponses = links.Select(l => new KnowledgeLinkResponse(l.Id, l.FromNodeId, l.ToNodeId, l.Type)).ToList();

        return new KnowledgeGraphResponse(responses, linkResponses, Recommend(nodes, prerequisites, responses, children));
    }

    public static string GetStatus(int mastery)
    {
        if (mastery >= MasteryThreshold)
        {
            return "Mastered";
        }

        if (mastery > 0)
        {
            return "InProgress";
        }

        return "NotStarted";
    }

    /// <summary>True when adding the prerequisite "from before to" would close a loop.</summary>
    public bool CreatesPrerequisiteCycle(IEnumerable<KnowledgeLink> links, int fromNodeId, int toNodeId)
    {
        var next = links.Where(l => l.Type == Prerequisite).ToLookup(l => l.FromNodeId, l => l.ToNodeId);

        return fromNodeId == toNodeId || Descendants(toNodeId, next).Contains(fromNodeId);
    }

    public bool IsAncestor(IEnumerable<KnowledgeNode> nodes, int ancestorId, int nodeId)
    {
        var parents = nodes.ToDictionary(n => n.Id, n => n.ParentId);

        return Ancestors(nodeId, parents).Contains(ancestorId);
    }

    public static string[] ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        fields.Add(current.ToString());

        return fields.ToArray();
    }

    private static List<KnowledgeRecommendation> Recommend(
        List<KnowledgeNode> nodes,
        List<KnowledgeLink> prerequisites,
        List<KnowledgeNodeResponse> responses,
        ILookup<int, int> children)
    {
        var byId = responses.ToDictionary(n => n.Id);
        var parents = nodes.ToDictionary(n => n.Id, n => n.ParentId);
        var next = prerequisites.ToLookup(l => l.FromNodeId, l => l.ToNodeId);

        // Only leaves are actionable, and not while the node or a group around it is locked.
        return responses
            .Where(n => !children[n.Id].Any() && n.Status != "Mastered" && !n.Locked)
            .Where(n => !Ancestors(n.Id, parents).Any(id => byId[id].Locked))
            .Select(n =>
            {
                var unlocks = Ancestors(n.Id, parents)
                    .Append(n.Id)
                    .SelectMany(id => Descendants(id, next))
                    .Distinct()
                    .Count(id => byId.TryGetValue(id, out var other) && other.Status != "Mastered");

                return new { Node = n, Unlocks = unlocks };
            })
            .OrderByDescending(x => x.Unlocks)
            .ThenByDescending(x => x.Node.Mastery)
            .ThenBy(x => x.Node.Name)
            .Take(MaxRecommendations)
            .Select(x => new KnowledgeRecommendation(x.Node.Id, x.Unlocks))
            .ToList();
    }

    private static HashSet<int> Descendants(int start, ILookup<int, int> next)
    {
        var seen = new HashSet<int>();
        var pending = new Stack<int>();
        pending.Push(start);
        while (pending.Count > 0)
        {
            foreach (var id in next[pending.Pop()])
            {
                if (seen.Add(id))
                {
                    pending.Push(id);
                }
            }
        }

        return seen;
    }

    private static List<int> Ancestors(int nodeId, Dictionary<int, int?> parents)
    {
        var result = new List<int>();
        var current = nodeId;
        while (parents.TryGetValue(current, out var parent) && parent.HasValue && !result.Contains(parent.Value))
        {
            result.Add(parent.Value);
            current = parent.Value;
        }

        return result;
    }
}
