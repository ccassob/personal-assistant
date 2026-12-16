using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PersonalAssistant.Api.Data;
using PersonalAssistant.Api.Models;
using PersonalAssistant.Api.Services;

namespace PersonalAssistant.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/knowledge")]
public class KnowledgeMapController(PersonalAssistantDbContext db, KnowledgeMapService map) : ControllerBase
{
    private static readonly string[] LinkTypes = [KnowledgeMapService.Prerequisite, KnowledgeMapService.Related];
    private static readonly string[] Kinds = ["Read", "Practice", "Question"];

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("graph")]
    public async Task<IActionResult> GetGraph()
    {
        var nodes = await db.KnowledgeNodes.AsNoTracking().Where(n => n.UserId == CurrentUserId).OrderBy(n => n.Name).ToListAsync();
        var links = await db.KnowledgeLinks.AsNoTracking().Where(l => l.UserId == CurrentUserId).ToListAsync();
        var nodeIds = nodes.Select(n => n.Id).ToList();
        var items = await db.KnowledgeItems.AsNoTracking().Where(i => nodeIds.Contains(i.NodeId)).ToListAsync();

        return Ok(map.BuildGraph(nodes, links, items));
    }

    // ── Nodes ────────────────────────────────────────────────────────────────

    [HttpPost("nodes")]
    public async Task<IActionResult> CreateNode(KnowledgeNodeRequest request)
    {
        var node = new KnowledgeNode { UserId = CurrentUserId };
        var error = await ValidateNode(node, request);
        if (error is not null)
        {
            return BadRequest(error);
        }

        Apply(node, request);
        db.KnowledgeNodes.Add(node);
        await db.SaveChangesAsync();

        return Ok(node);
    }

    [HttpPut("nodes/{id}")]
    public async Task<IActionResult> UpdateNode(int id, KnowledgeNodeRequest request)
    {
        var node = await FindNode(id);
        if (node is null)
        {
            return NotFound();
        }

        var error = await ValidateNode(node, request);
        if (error is not null)
        {
            return BadRequest(error);
        }

        Apply(node, request);
        await db.SaveChangesAsync();

        return Ok(node);
    }

    [HttpPut("nodes/{id}/position")]
    public async Task<IActionResult> UpdatePosition(int id, KnowledgePositionRequest request)
    {
        var node = await FindNode(id);
        if (node is null)
        {
            return NotFound();
        }

        node.X = request.X;
        node.Y = request.Y;
        await db.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("nodes/{id}")]
    public async Task<IActionResult> DeleteNode(int id)
    {
        var node = await FindNode(id);
        if (node is null)
        {
            return NotFound();
        }

        // No database cascades on the self reference or the links, so clean up here.
        var children = await db.KnowledgeNodes.Where(n => n.ParentId == id && n.UserId == CurrentUserId).ToListAsync();
        foreach (var child in children)
        {
            child.ParentId = node.ParentId;
        }

        var links = await db.KnowledgeLinks.Where(l => l.FromNodeId == id || l.ToNodeId == id).ToListAsync();
        var items = await db.KnowledgeItems.Where(i => i.NodeId == id).ToListAsync();
        db.KnowledgeLinks.RemoveRange(links);
        db.KnowledgeItems.RemoveRange(items);
        db.KnowledgeNodes.Remove(node);
        await db.SaveChangesAsync();

        return NoContent();
    }

    // ── Links ────────────────────────────────────────────────────────────────

    [HttpPost("links")]
    public async Task<IActionResult> CreateLink(KnowledgeLinkRequest request)
    {
        if (!LinkTypes.Contains(request.Type))
        {
            return BadRequest("Tipo de relación inválido.");
        }

        if (request.FromNodeId == request.ToNodeId)
        {
            return BadRequest("Un nodo no puede relacionarse consigo mismo.");
        }

        var nodes = await db.KnowledgeNodes.AsNoTracking().Where(n => n.UserId == CurrentUserId).ToListAsync();
        if (!nodes.Any(n => n.Id == request.FromNodeId) || !nodes.Any(n => n.Id == request.ToNodeId))
        {
            return NotFound();
        }

        var links = await db.KnowledgeLinks.AsNoTracking().Where(l => l.UserId == CurrentUserId).ToListAsync();
        var duplicate = links.Any(l => l.Type == request.Type
            && ((l.FromNodeId == request.FromNodeId && l.ToNodeId == request.ToNodeId)
                || (request.Type == KnowledgeMapService.Related && l.FromNodeId == request.ToNodeId && l.ToNodeId == request.FromNodeId)));
        if (duplicate)
        {
            return BadRequest("La relación ya existe.");
        }

        if (request.Type == KnowledgeMapService.Prerequisite)
        {
            if (map.IsAncestor(nodes, request.FromNodeId, request.ToNodeId) || map.IsAncestor(nodes, request.ToNodeId, request.FromNodeId))
            {
                return BadRequest("Un grupo y su contenido no pueden ser prerrequisito entre sí.");
            }

            if (map.CreatesPrerequisiteCycle(links, request.FromNodeId, request.ToNodeId))
            {
                return BadRequest("Ese prerrequisito crearía un ciclo.");
            }
        }

        var link = new KnowledgeLink
        {
            FromNodeId = request.FromNodeId,
            ToNodeId = request.ToNodeId,
            Type = request.Type,
            UserId = CurrentUserId,
        };
        db.KnowledgeLinks.Add(link);
        await db.SaveChangesAsync();

        return Ok(new KnowledgeLinkResponse(link.Id, link.FromNodeId, link.ToNodeId, link.Type));
    }

    [HttpDelete("links/{id}")]
    public async Task<IActionResult> DeleteLink(int id)
    {
        var link = await db.KnowledgeLinks.FirstOrDefaultAsync(l => l.Id == id && l.UserId == CurrentUserId);
        if (link is null)
        {
            return NotFound();
        }

        db.KnowledgeLinks.Remove(link);
        await db.SaveChangesAsync();

        return NoContent();
    }

    // ── Items ────────────────────────────────────────────────────────────────

    [HttpGet("nodes/{id}/items")]
    public async Task<IActionResult> GetItems(int id)
    {
        if (await FindNode(id) is null)
        {
            return NotFound();
        }

        var items = await db.KnowledgeItems.AsNoTracking().Where(i => i.NodeId == id).OrderBy(i => i.Order).ToListAsync();

        return Ok(items);
    }

    [HttpPost("nodes/{id}/items")]
    public async Task<IActionResult> CreateItem(int id, KnowledgeItemRequest request)
    {
        if (await FindNode(id) is null)
        {
            return NotFound();
        }

        var error = ValidateItem(request);
        if (error is not null)
        {
            return BadRequest(error);
        }

        var item = new KnowledgeItem { NodeId = id, Order = await NextOrder(id) };
        Apply(item, request);
        db.KnowledgeItems.Add(item);
        await db.SaveChangesAsync();

        return Ok(item);
    }

    [HttpPut("items/{id}")]
    public async Task<IActionResult> UpdateItem(int id, KnowledgeItemRequest request)
    {
        var item = await FindItem(id);
        if (item is null)
        {
            return NotFound();
        }

        var error = ValidateItem(request);
        if (error is not null)
        {
            return BadRequest(error);
        }

        Apply(item, request);
        await db.SaveChangesAsync();

        return Ok(item);
    }

    [HttpDelete("items/{id}")]
    public async Task<IActionResult> DeleteItem(int id)
    {
        var item = await FindItem(id);
        if (item is null)
        {
            return NotFound();
        }

        db.KnowledgeItems.Remove(item);
        await db.SaveChangesAsync();

        return NoContent();
    }

    [HttpPost("nodes/{id}/import-csv")]
    public async Task<IActionResult> ImportCsv(int id, KnowledgeImportRequest request)
    {
        if (await FindNode(id) is null)
        {
            return NotFound();
        }

        var titles = await db.KnowledgeItems.Where(i => i.NodeId == id).Select(i => i.Title).ToListAsync();
        var seen = new HashSet<string>(titles, StringComparer.OrdinalIgnoreCase);
        var order = await NextOrder(id);
        var errors = new List<string>();
        var imported = 0;
        var skipped = 0;

        var lines = (request.Csv ?? "").Replace("\r\n", "\n").Split('\n').Where(l => l.Trim().Length > 0).ToList();
        for (var i = 0; i < lines.Count; i++)
        {
            var fields = KnowledgeMapService.ParseCsvLine(lines[i]).Select(f => f.Trim()).ToArray();
            if (i == 0 && fields[0].Equals("Title", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (fields.Length < 3 || fields.Length > 4)
            {
                errors.Add($"Fila {i + 1}: se esperaban las columnas Title,Kind,Points,Url.");
                continue;
            }

            if (!int.TryParse(fields[2], out var points))
            {
                errors.Add($"Fila {i + 1}: Points inválido '{fields[2]}'.");
                continue;
            }

            var row = new KnowledgeItemRequest
            {
                Title = fields[0],
                Kind = Kinds.FirstOrDefault(k => k.Equals(fields[1], StringComparison.OrdinalIgnoreCase)) ?? fields[1],
                Points = points,
                Url = fields.ElementAtOrDefault(3),
            };
            var error = ValidateItem(row);
            if (error is not null)
            {
                errors.Add($"Fila {i + 1}: {error}");
                continue;
            }

            if (!seen.Add(row.Title))
            {
                skipped++;
                continue;
            }

            var item = new KnowledgeItem { NodeId = id, Order = order++ };
            Apply(item, row);
            db.KnowledgeItems.Add(item);
            imported++;
        }

        await db.SaveChangesAsync();

        return Ok(new { imported, skipped, errors });
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private Task<KnowledgeNode?> FindNode(int id)
    {
        return db.KnowledgeNodes.FirstOrDefaultAsync(n => n.Id == id && n.UserId == CurrentUserId);
    }

    private Task<KnowledgeItem?> FindItem(int id)
    {
        return db.KnowledgeItems.FirstOrDefaultAsync(i =>
            i.Id == id && db.KnowledgeNodes.Any(n => n.Id == i.NodeId && n.UserId == CurrentUserId));
    }

    private async Task<int> NextOrder(int nodeId)
    {
        var max = await db.KnowledgeItems.Where(i => i.NodeId == nodeId).MaxAsync(i => (int?)i.Order);

        return (max ?? -1) + 1;
    }

    private async Task<string?> ValidateNode(KnowledgeNode node, KnowledgeNodeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 150)
        {
            return "El nombre es obligatorio (máximo 150 caracteres).";
        }

        if (request.Color?.Length > 20 || request.Icon?.Length > 60)
        {
            return "Color o icono demasiado largo.";
        }

        if (!request.ParentId.HasValue)
        {
            return null;
        }

        var nodes = await db.KnowledgeNodes.AsNoTracking().Where(n => n.UserId == CurrentUserId).ToListAsync();
        var parentId = request.ParentId.Value;
        if (!nodes.Any(n => n.Id == parentId))
        {
            return "El grupo no existe.";
        }

        if (node.Id == 0)
        {
            return null;
        }

        if (parentId == node.Id || map.IsAncestor(nodes, node.Id, parentId))
        {
            return "Un nodo no puede estar dentro de sí mismo.";
        }

        // Moving the node must not leave a group and its content linked as prerequisites.
        var moved = nodes.First(n => n.Id == node.Id);
        moved.ParentId = parentId;
        var links = await db.KnowledgeLinks.AsNoTracking()
            .Where(l => l.UserId == CurrentUserId && l.Type == KnowledgeMapService.Prerequisite)
            .ToListAsync();
        if (links.Any(l => map.IsAncestor(nodes, l.FromNodeId, l.ToNodeId) || map.IsAncestor(nodes, l.ToNodeId, l.FromNodeId)))
        {
            return "Ese grupo contiene un prerrequisito del nodo (o al revés). Quita antes la relación.";
        }

        return null;
    }

    private static string? ValidateItem(KnowledgeItemRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 300)
        {
            return "El título es obligatorio (máximo 300 caracteres).";
        }

        if (!Kinds.Contains(request.Kind))
        {
            return "Kind inválido (Read, Practice o Question).";
        }

        if (request.Points < 1 || request.Points > 1000)
        {
            return "Los puntos deben estar entre 1 y 1000.";
        }

        if (string.IsNullOrWhiteSpace(request.Url))
        {
            return null;
        }

        if (!Uri.TryCreate(request.Url.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || request.Url.Length > 500)
        {
            return "La URL debe ser http o https.";
        }

        return null;
    }

    private static void Apply(KnowledgeNode node, KnowledgeNodeRequest request)
    {
        node.Name = request.Name.Trim();
        node.Description = request.Description ?? "";
        node.Color = request.Color ?? "#6c757d";
        node.Icon = request.Icon ?? "";
        node.Notes = request.Notes ?? "";
        node.ParentId = request.ParentId;
    }

    private static void Apply(KnowledgeItem item, KnowledgeItemRequest request)
    {
        item.Title = request.Title.Trim();
        item.Kind = request.Kind;
        item.Points = request.Points;
        item.Notes = request.Notes ?? "";
        item.Url = null;
        if (!string.IsNullOrWhiteSpace(request.Url))
        {
            item.Url = request.Url.Trim();
        }

        item.IsDone = request.IsDone;
        if (!item.IsDone)
        {
            item.CompletedAt = null;
        }
        else
        {
            item.CompletedAt ??= DateOnly.FromDateTime(DateTime.UtcNow);
        }
    }
}
