using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PersonalAssistant.Api.Data;
using PersonalAssistant.Api.Models;

namespace PersonalAssistant.Api.Services;

public class SecurityEventService(
    PersonalAssistantDbContext db,
    PushNotificationService push,
    IHttpContextAccessor accessor,
    ILogger<SecurityEventService> logger)
{
    private const int UserAgentLength = 300;
    private const int IpLength = 45;
    private const int NameLength = 256;
    private const string AlertUrl = "/security-activity";

    public async Task RecordAsync(string userId, string type)
    {
        var userAgent = Truncate(accessor.HttpContext?.Request.Headers.UserAgent.ToString(), UserAgentLength);
        var newDevice = await IsNewDevice(userId, type, userAgent);
        var email = await db.Users.Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync();
        var displayName = await db.UserClaims
            .Where(c => c.UserId == userId && c.ClaimType == ClaimTypes.Name)
            .Select(c => c.ClaimValue)
            .FirstOrDefaultAsync();

        db.SecurityEvents.Add(new SecurityEvent
        {
            UserId = userId,
            UserName = Truncate(displayName ?? email, NameLength),
            Email = Truncate(email, NameLength),
            Type = type,
            OccurredAt = DateTime.UtcNow,
            IpAddress = Truncate(ClientIp(), IpLength),
            UserAgent = userAgent,
        });
        await db.SaveChangesAsync();

        if (type == SecurityEventType.AccountLocked)
            await Alert(userId, "Account locked", "Too many failed password attempts. Locked for 15 minutes.");
        else if (type == SecurityEventType.PasswordChanged)
            await Alert(userId, "Password changed", "Your password was just changed.");
        else if (newDevice)
            await Alert(userId, "New sign-in", "Your account was used from a new browser or device.");
    }

    // The very first recorded sign-in is not reported: there is nothing to compare it with yet.
    private async Task<bool> IsNewDevice(string userId, string type, string? userAgent)
    {
        if (type != SecurityEventType.SignInPassword && type != SecurityEventType.SignInGoogle)
            return false;

        var signIns = db.SecurityEvents.Where(e => e.UserId == userId
            && (e.Type == SecurityEventType.SignInPassword || e.Type == SecurityEventType.SignInGoogle));

        if (!await signIns.AnyAsync())
            return false;

        return !await signIns.AnyAsync(e => e.UserAgent == userAgent);
    }

    private async Task Alert(string userId, string title, string body)
    {
        try
        {
            await push.SendToUserAsync(userId, title, body, AlertUrl);
        }
        catch (Exception ex)
        {
            // An alert that cannot be delivered must never break signing in.
            logger.LogWarning(ex, "Could not send security alert");
        }
    }

    private string? ClientIp()
    {
        var context = accessor.HttpContext;

        if (context is null)
            return null;

        var forwarded = context.Request.Headers["X-Forwarded-For"].ToString().Split(',')[0].Trim();

        if (forwarded.Length > 0)
            return forwarded;

        return context.Connection.RemoteIpAddress?.ToString();
    }

    private static string? Truncate(string? value, int length)
    {
        if (string.IsNullOrEmpty(value))
            return null;

        if (value.Length <= length)
            return value;

        return value[..length];
    }
}
