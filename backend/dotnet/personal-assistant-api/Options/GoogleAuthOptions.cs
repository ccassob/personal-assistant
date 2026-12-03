namespace PersonalAssistant.Api.Options;

public class GoogleAuthOptions
{
    public string ClientId { get; set; } = "";

    // Comma-separated emails allowed to create a new account through Google.
    // Existing accounts can always sign in; this only gates account creation.
    public string AllowedEmails { get; set; } = "";
}
