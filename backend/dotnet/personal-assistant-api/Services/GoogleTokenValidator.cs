using Google.Apis.Auth;
using Microsoft.Extensions.Options;
using PersonalAssistant.Api.Options;

namespace PersonalAssistant.Api.Services;

public record GoogleIdentity(string Subject, string Email, bool EmailVerified, string? HostedDomain, string? Name);

public interface IGoogleTokenValidator
{
    Task<GoogleIdentity?> ValidateAsync(string credential);
}

public class GoogleTokenValidator(IOptions<GoogleAuthOptions> options) : IGoogleTokenValidator
{
    public async Task<GoogleIdentity?> ValidateAsync(string credential)
    {
        try
        {
            // Checks signature, issuer, expiry and that the token was issued for our client id.
            var settings = new GoogleJsonWebSignature.ValidationSettings { Audience = [options.Value.ClientId] };
            var payload = await GoogleJsonWebSignature.ValidateAsync(credential, settings);

            return new GoogleIdentity(payload.Subject, payload.Email, payload.EmailVerified, payload.HostedDomain, payload.Name);
        }
        catch (InvalidJwtException)
        {
            return null;
        }
    }
}
