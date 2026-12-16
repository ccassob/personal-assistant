using FluentAssertions;
using PersonalAssistant.Api.Models;
using PersonalAssistant.Api.Services;

namespace PersonalAssistant.Tests.Services;

public class KnowledgeMapServiceTests
{
    private readonly KnowledgeMapService _service = new();

    private static KnowledgeNode Node(int id, int? parentId = null)
    {
        return new KnowledgeNode { Id = id, Name = $"N{id}", ParentId = parentId };
    }

    private static KnowledgeItem Item(int nodeId, int points, bool done)
    {
        return new KnowledgeItem { NodeId = nodeId, Points = points, IsDone = done };
    }

    private static KnowledgeLink Prerequisite(int from, int to)
    {
        return new KnowledgeLink { FromNodeId = from, ToNodeId = to, Type = KnowledgeMapService.Prerequisite };
    }

    [Fact]
    public void GroupMastery_IsWeightedByPointsAcrossDescendants()
    {
        var nodes = new List<KnowledgeNode> { Node(1), Node(2, 1), Node(3, 2) };
        var items = new List<KnowledgeItem> { Item(1, 1, false), Item(2, 3, true), Item(3, 6, false) };

        var graph = _service.BuildGraph(nodes, [], items);

        var group = graph.Nodes.Single(n => n.Id == 1);
        group.Mastery.Should().Be(30);
        group.ItemCount.Should().Be(3);
        group.DoneCount.Should().Be(1);
    }

    [Theory]
    [InlineData(0, "NotStarted")]
    [InlineData(1, "InProgress")]
    [InlineData(79, "InProgress")]
    [InlineData(80, "Mastered")]
    public void GetStatus_UsesThreshold(int mastery, string expected)
    {
        KnowledgeMapService.GetStatus(mastery).Should().Be(expected);
    }

    [Fact]
    public void Node_IsLockedUntilPrerequisiteIsMastered()
    {
        var nodes = new List<KnowledgeNode> { Node(1), Node(2) };
        var links = new List<KnowledgeLink> { Prerequisite(1, 2) };

        var before = _service.BuildGraph(nodes, links, [Item(1, 1, false)]);
        var after = _service.BuildGraph(nodes, links, [Item(1, 1, true)]);

        before.Nodes.Single(n => n.Id == 2).Locked.Should().BeTrue();
        after.Nodes.Single(n => n.Id == 2).Locked.Should().BeFalse();
    }

    [Fact]
    public void Next_OrdersByUnlockedNodesAndSkipsLockedAndGroups()
    {
        var nodes = new List<KnowledgeNode> { Node(1), Node(2), Node(3), Node(4), Node(5), Node(6, 5) };
        var links = new List<KnowledgeLink> { Prerequisite(2, 3), Prerequisite(3, 4) };

        var graph = _service.BuildGraph(nodes, links, []);

        graph.Next.Select(n => n.NodeId).Should().Equal(2, 1, 6);
        graph.Next[0].Unlocks.Should().Be(2);
    }

    [Fact]
    public void Next_SkipsContentOfLockedGroup()
    {
        var nodes = new List<KnowledgeNode> { Node(1), Node(2), Node(3, 2) };

        var graph = _service.BuildGraph(nodes, [Prerequisite(1, 2)], []);

        graph.Next.Select(n => n.NodeId).Should().Equal(1);
    }

    [Fact]
    public void Cycles_AreDetectedDirectAndIndirect()
    {
        var links = new List<KnowledgeLink> { Prerequisite(1, 2), Prerequisite(2, 3) };

        _service.CreatesPrerequisiteCycle(links, 2, 1).Should().BeTrue();
        _service.CreatesPrerequisiteCycle(links, 3, 1).Should().BeTrue();
        _service.CreatesPrerequisiteCycle(links, 1, 3).Should().BeFalse();
    }

    [Fact]
    public void IsAncestor_WalksTheGroupChain()
    {
        var nodes = new List<KnowledgeNode> { Node(1), Node(2, 1), Node(3, 2) };

        _service.IsAncestor(nodes, 1, 3).Should().BeTrue();
        _service.IsAncestor(nodes, 3, 1).Should().BeFalse();
    }
}
