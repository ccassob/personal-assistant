namespace PersonalAssistant.Api.Options;

public class AuthOptions
{
    // Closed by default so a public deployment does not accept sign-ups from anyone.
    public bool PasswordRegistrationEnabled { get; set; }
}
