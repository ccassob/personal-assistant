using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using PersonalAssistant.Api.Models;
using PersonalAssistant.Api.Options;
using PersonalAssistant.Api.Services;

namespace PersonalAssistant.Api.Controllers;

[ApiController]
[Authorize]
[EnableRateLimiting("assistant")]
[Route("api/assistant")]
public class AssistantController(
    AssistantService assistant,
    IOptions<AssistantOptions> options,
    ILogger<AssistantController> logger) : ControllerBase
{
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] AssistantChatRequest request, CancellationToken ct)
    {
        var opts = options.Value;
        var messages = request.Messages;

        if (messages.Count == 0)
        {
            return BadRequest(new { message = "Envía al menos un mensaje." });
        }

        foreach (var message in messages)
        {
            if (message.Role != "user" && message.Role != "assistant")
            {
                return BadRequest(new { message = "El rol de cada mensaje debe ser 'user' o 'assistant'." });
            }

            if (string.IsNullOrWhiteSpace(message.Content))
            {
                return BadRequest(new { message = "Los mensajes no pueden estar vacíos." });
            }

            if (message.Content.Length > opts.MaxMessageChars)
            {
                return BadRequest(new { message = $"Cada mensaje admite como máximo {opts.MaxMessageChars} caracteres." });
            }
        }

        if (messages[^1].Role != "user")
        {
            return BadRequest(new { message = "El último mensaje debe ser del usuario." });
        }

        var today = request.Today ?? DateOnly.FromDateTime(DateTime.Now);

        try
        {
            var reply = await assistant.ChatAsync(CurrentUserId, messages, today, ct);
            if (string.IsNullOrWhiteSpace(reply))
            {
                return StatusCode(StatusCodes.Status502BadGateway, new { message = "El asistente no devolvió respuesta. Intenta de nuevo." });
            }

            return Ok(new AssistantChatResponse { Reply = reply });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Assistant model call failed");

            return StatusCode(StatusCodes.Status502BadGateway, new { message = "El asistente no está disponible en este momento." });
        }
    }
}
