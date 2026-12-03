namespace PersonalAssistant.Api.Models;

public static class SecurityEventType
{
    public const string SignInPassword = "sign-in-password";
    public const string SignInGoogle = "sign-in-google";
    public const string SignInFailed = "sign-in-failed";
    public const string AccountLocked = "account-locked";
    public const string PasswordChanged = "password-changed";
    public const string PasswordChangeFailed = "password-change-failed";
}

public class SecurityEvent
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public string? UserName { get; set; }      // display name at the time of the event
    public string? Email { get; set; }         // email at the time of the event
    public string Type { get; set; } = "";     // one of SecurityEventType
    public DateTime OccurredAt { get; set; }   // UTC
    public string? IpAddress { get; set; }     // as reported by the proxies, informative only
    public string? UserAgent { get; set; }
}
