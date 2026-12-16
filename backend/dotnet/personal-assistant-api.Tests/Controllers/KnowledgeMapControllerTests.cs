using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using PersonalAssistant.Api.Models;

namespace PersonalAssistant.Tests.Controllers;

public class KnowledgeMapControllerTests : IClassFixture<PersonalAssistantApiFactory>
{
    private readonly HttpClient _client;
    private readonly PersonalAssistantApiFactory _factory;

    public KnowledgeMapControllerTests(PersonalAssistantApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        factory.ResetDatabase();
    }

    private int SeedNode(string name, int? parentId = null, string userId = TestAuthHandler.UserId)
    {
        return _factory.Seed(new KnowledgeNode { Name = name, ParentId = parentId, UserId = userId });
    }

    private Task<HttpResponseMessage> Link(int from, int to, string type = "Prerequisite")
    {
        return _client.PostAsJsonAsync("/api/knowledge/links", new KnowledgeLinkRequest(from, to, type));
    }

    [Fact]
    public async Task Graph_ReturnsOnlyOwnNodes()
    {
        SeedNode("Mine");
        SeedNode("Theirs", userId: "other-user");

        var graph = await _client.GetFromJsonAsync<KnowledgeGraphResponse>("/api/knowledge/graph");

        graph!.Nodes.Should().ContainSingle().Which.Name.Should().Be("Mine");
    }

    [Fact]
    public async Task OtherUsersData_IsNotReachable()
    {
        var mine = SeedNode("Mine");
        var theirs = SeedNode("Theirs", userId: "other-user");
        var item = _factory.Seed(new KnowledgeItem { NodeId = theirs, Title = "Secret" });

        var update = await _client.PutAsJsonAsync($"/api/knowledge/nodes/{theirs}", new KnowledgeNodeRequest { Name = "X" });
        var link = await Link(mine, theirs);
        var items = await _client.GetAsync($"/api/knowledge/nodes/{theirs}/items");
        var delete = await _client.DeleteAsync($"/api/knowledge/items/{item}");
        var parent = await _client.PostAsJsonAsync("/api/knowledge/nodes", new KnowledgeNodeRequest { Name = "X", ParentId = theirs });

        update.StatusCode.Should().Be(HttpStatusCode.NotFound);
        link.StatusCode.Should().Be(HttpStatusCode.NotFound);
        items.StatusCode.Should().Be(HttpStatusCode.NotFound);
        delete.StatusCode.Should().Be(HttpStatusCode.NotFound);
        parent.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Links_RejectDuplicatesCyclesAndSelfReference()
    {
        var a = SeedNode("A");
        var b = SeedNode("B");
        var c = SeedNode("C");
        (await Link(a, b)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Link(b, c)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Link(a, c, "Related")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Link(a, b)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Link(c, a, "Related")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Link(c, a)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Link(a, a)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Hierarchy_RejectsLoopsAndGroupPrerequisites()
    {
        var group = SeedNode("Group");
        var child = SeedNode("Child", group);
        var other = SeedNode("Other");
        (await Link(other, group)).StatusCode.Should().Be(HttpStatusCode.OK);

        var loop = await _client.PutAsJsonAsync($"/api/knowledge/nodes/{group}", new KnowledgeNodeRequest { Name = "Group", ParentId = child });
        var groupLink = await Link(group, child);
        var move = await _client.PutAsJsonAsync($"/api/knowledge/nodes/{other}", new KnowledgeNodeRequest { Name = "Other", ParentId = group });

        loop.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        groupLink.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        move.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DeleteNode_RemovesLinksAndItemsAndMovesChildrenUp()
    {
        var root = SeedNode("Root");
        var middle = SeedNode("Middle", root);
        var child = SeedNode("Child", middle);
        var other = SeedNode("Other");
        _factory.Seed(new KnowledgeItem { NodeId = middle, Title = "Item" });
        await Link(middle, other);

        var response = await _client.DeleteAsync($"/api/knowledge/nodes/{middle}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        _factory.CountAll<KnowledgeLink>().Should().Be(0);
        _factory.CountAll<KnowledgeItem>().Should().Be(0);
        _factory.GetAll<KnowledgeNode>().Single(n => n.Id == child).ParentId.Should().Be(root);
    }

    [Fact]
    public async Task ToggleItem_SetsAndClearsCompletedAt()
    {
        var node = SeedNode("A");
        var item = _factory.Seed(new KnowledgeItem { NodeId = node, Title = "Item" });

        await _client.PutAsJsonAsync($"/api/knowledge/items/{item}", new KnowledgeItemRequest { Title = "Item", IsDone = true });
        _factory.GetAll<KnowledgeItem>().Single().CompletedAt.Should().NotBeNull();

        await _client.PutAsJsonAsync($"/api/knowledge/items/{item}", new KnowledgeItemRequest { Title = "Item", IsDone = false });
        _factory.GetAll<KnowledgeItem>().Single().CompletedAt.Should().BeNull();
    }

    [Fact]
    public async Task CreateItem_RejectsNonHttpUrl()
    {
        var node = SeedNode("A");

        var response = await _client.PostAsJsonAsync($"/api/knowledge/nodes/{node}/items",
            new KnowledgeItemRequest { Title = "Item", Url = "javascript:alert(1)" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ImportCsv_ImportsSkipsDuplicatesAndReportsErrors()
    {
        var node = SeedNode("A");
        var csv = "Title,Kind,Points,Url\n\"Read, carefully\",read,3,https://example.com\nQuiz,Question,2\n\"Read, carefully\",Read,1\nBad,Nope,1\nBad2,Read,x";

        var response = await _client.PostAsJsonAsync($"/api/knowledge/nodes/{node}/import-csv", new KnowledgeImportRequest(csv));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var items = _factory.GetAll<KnowledgeItem>().OrderBy(i => i.Order).ToList();
        items.Select(i => i.Title).Should().Equal("Read, carefully", "Quiz");
        (await response.Content.ReadAsStringAsync()).Should().Contain("\"skipped\":1").And.Contain("Fila 5").And.Contain("Fila 6");
    }

    [Fact]
    public async Task UpdatePosition_IsStored()
    {
        var node = SeedNode("A");

        var response = await _client.PutAsJsonAsync($"/api/knowledge/nodes/{node}/position", new KnowledgePositionRequest(10.5, -3));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var saved = _factory.GetAll<KnowledgeNode>().Single();
        saved.X.Should().Be(10.5);
        saved.Y.Should().Be(-3);
    }
}
