using Microsoft.Extensions.Options;
using PersonalAssistant.Api.Models;
using PersonalAssistant.Api.Options;

namespace PersonalAssistant.Api.Services;

// Finance chatbot: injects a summary of the user's data into the system prompt and asks the hosted model.
public class AssistantService(
    AssistantContextBuilder contextBuilder,
    IAssistantChatModel model,
    IOptions<AssistantOptions> options)
{
    private const string SystemPromptHeader =
        "Eres el asistente de finanzas personales de esta aplicación. Responde siempre en español, de forma breve y clara.\n" +
        "Usa ÚNICAMENTE los datos del resumen de abajo; no inventes cifras ni supongas datos que no aparecen. " +
        "Si te preguntan algo que el resumen no cubre (otros meses, transacciones concretas), dilo con honestidad y sugiere dónde verlo en la app. " +
        "Indica el periodo al que se refiere cada cifra. Los montos no llevan símbolo de moneda en los datos; no asumas una moneda. " +
        "No des asesoría financiera profesional: ofrece análisis y opciones, y deja la decisión al usuario.\n\n" +
        "RESUMEN DE DATOS DEL USUARIO:\n";

    private readonly AssistantOptions _opts = options.Value;

    public async Task<string> ChatAsync(
        string userId, IReadOnlyList<ChatTurn> messages, DateOnly today, CancellationToken ct = default)
    {
        var context = await contextBuilder.BuildAsync(userId, today, ct);
        var recent = messages.Skip(Math.Max(0, messages.Count - _opts.MaxMessages)).ToList();

        // A reply must follow a user turn, so drop leading assistant turns left over from trimming.
        while (recent.Count > 0 && recent[0].Role != "user")
        {
            recent.RemoveAt(0);
        }

        return await model.CompleteAsync(SystemPromptHeader + context, recent, ct);
    }
}
