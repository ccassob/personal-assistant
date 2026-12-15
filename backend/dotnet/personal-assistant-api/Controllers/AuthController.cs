using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PersonalAssistant.Api.Data;
using PersonalAssistant.Api.Models;
using PersonalAssistant.Api.Options;
using PersonalAssistant.Api.Services;

namespace PersonalAssistant.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    UserManager<IdentityUser> userManager,
    IConfiguration config,
    IGoogleTokenValidator googleTokenValidator,
    IOptions<GoogleAuthOptions> googleOptions,
    IOptions<AuthOptions> authOptions,
    SecurityEventService securityEvents,
    PersonalAssistantDbContext db) : ControllerBase
{
    private const string GoogleProvider = "Google";

    public record RegisterDto(string Email, string Password, string DisplayName);
    public record LoginDto(string Email, string Password);
    public record GoogleLoginDto(string Credential);
    public record ChangePasswordDto(string? CurrentPassword, string NewPassword);

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        if (!authOptions.Value.PasswordRegistrationEnabled)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Registration is closed." });

        var user = new IdentityUser { UserName = dto.Email, Email = dto.Email, EmailConfirmed = true };
        var result = await userManager.CreateAsync(user, dto.Password);

        if (!result.Succeeded)
            return BadRequest(result.Errors.Select(e => e.Description));

        await userManager.AddClaimAsync(user, new Claim(ClaimTypes.Name, dto.DisplayName));

        return Ok(new { token = GenerateJwt(user, dto.DisplayName) });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        var user = await userManager.FindByEmailAsync(dto.Email);

        // A locked account gets the same answer as a wrong password, so the response never reveals which emails exist.
        if (user is null || await userManager.IsLockedOutAsync(user))
            return Unauthorized("Invalid email or password.");

        if (!await userManager.CheckPasswordAsync(user, dto.Password))
        {
            await RegisterFailedAttempt(user, SecurityEventType.SignInFailed);

            return Unauthorized("Invalid email or password.");
        }

        await userManager.ResetAccessFailedCountAsync(user);
        await securityEvents.RecordAsync(user.Id, SecurityEventType.SignInPassword);

        var displayName = await GetDisplayName(user, dto.Email);

        return Ok(new { token = GenerateJwt(user, displayName) });
    }

    // The client id is public by design; serving it at runtime avoids rebuilding the frontend per environment.
    [HttpGet("google/config")]
    public IActionResult GoogleConfig()
    {
        return Ok(new
        {
            clientId = googleOptions.Value.ClientId,
            registrationEnabled = authOptions.Value.PasswordRegistrationEnabled,
        });
    }

    [HttpPost("google")]
    public async Task<IActionResult> GoogleLogin(GoogleLoginDto dto)
    {
        if (string.IsNullOrWhiteSpace(googleOptions.Value.ClientId))
            return NotFound(new { message = "Google sign-in is not configured." });

        var identity = await googleTokenValidator.ValidateAsync(dto.Credential);

        if (identity is null || !identity.EmailVerified)
            return Unauthorized(new { message = "Google sign-in could not be verified." });

        var user = await userManager.FindByLoginAsync(GoogleProvider, identity.Subject);

        if (user is null)
        {
            // Google is only authoritative for Gmail and Workspace addresses, so only those may be matched by email.
            if (!IsGoogleAuthoritative(identity))
                return Unauthorized(new { message = "Only Gmail or Google Workspace accounts are supported." });

            user = await userManager.FindByEmailAsync(identity.Email);

            if (user is null)
            {
                if (!IsAllowedToRegister(identity.Email))
                    return Unauthorized(new { message = "This Google account is not allowed to sign in." });

                user = new IdentityUser { UserName = identity.Email, Email = identity.Email, EmailConfirmed = true };
                var created = await userManager.CreateAsync(user);

                if (!created.Succeeded)
                    return BadRequest(new { message = "Could not create the account." });

                await userManager.AddClaimAsync(user, new Claim(ClaimTypes.Name, identity.Name ?? identity.Email));
            }

            var linked = await userManager.AddLoginAsync(user, new UserLoginInfo(GoogleProvider, identity.Subject, GoogleProvider));

            if (!linked.Succeeded)
                return BadRequest(new { message = "Could not link the Google account." });
        }

        var displayName = await GetDisplayName(user, identity.Email);

        await securityEvents.RecordAsync(user.Id, SecurityEventType.SignInGoogle);

        return Ok(new { token = GenerateJwt(user, displayName) });
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me() => Ok(new
    {
        id = User.FindFirstValue(ClaimTypes.NameIdentifier),
        email = User.FindFirstValue(ClaimTypes.Email),
        name = User.FindFirstValue(ClaimTypes.Name),
    });

    [Authorize]
    [HttpGet("password")]
    public async Task<IActionResult> PasswordStatus()
    {
        var user = await userManager.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        if (user is null)
            return NotFound();

        return Ok(new { hasPassword = await userManager.HasPasswordAsync(user) });
    }

    // Accounts created through Google have no password yet, so they set one without a current password.
    [Authorize]
    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordDto dto)
    {
        var user = await userManager.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        if (user is null)
            return NotFound();

        IdentityResult result;

        if (await userManager.HasPasswordAsync(user))
        {
            if (await userManager.IsLockedOutAsync(user))
                return BadRequest(new { message = "Too many failed attempts. Try again in 15 minutes." });

            if (!await userManager.CheckPasswordAsync(user, dto.CurrentPassword ?? ""))
            {
                await RegisterFailedAttempt(user, SecurityEventType.PasswordChangeFailed);

                return BadRequest(new { message = "Incorrect password." });
            }

            await userManager.ResetAccessFailedCountAsync(user);
            result = await userManager.ChangePasswordAsync(user, dto.CurrentPassword!, dto.NewPassword);
        }
        else
        {
            result = await userManager.AddPasswordAsync(user, dto.NewPassword);
        }

        // 400 rather than 401: a wrong current password does not mean the session is invalid.
        if (!result.Succeeded)
            return BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });

        await securityEvents.RecordAsync(user.Id, SecurityEventType.PasswordChanged);

        return NoContent();
    }

    private const int SecurityEventDefaultPageSize = 20;
    private const int SecurityEventMaxPageSize = 100;

    [Authorize]
    [HttpGet("security-events")]
    public async Task<IActionResult> SecurityEvents([FromQuery] int page = 1, [FromQuery] int pageSize = SecurityEventDefaultPageSize)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        pageSize = Math.Clamp(pageSize, 1, SecurityEventMaxPageSize);
        var query = db.SecurityEvents.AsNoTracking().Where(e => e.UserId == userId);
        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        var events = await query
            .OrderByDescending(e => e.OccurredAt)
            .ThenByDescending(e => e.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new { e.Id, e.UserName, e.Email, e.Type, e.OccurredAt, e.IpAddress, e.UserAgent })
            .ToListAsync();

        return Ok(new { items = events, total, page, pageSize, totalPages });
    }

    private async Task RegisterFailedAttempt(IdentityUser user, string type)
    {
        await userManager.AccessFailedAsync(user);
        await securityEvents.RecordAsync(user.Id, type);

        if (await userManager.IsLockedOutAsync(user))
            await securityEvents.RecordAsync(user.Id, SecurityEventType.AccountLocked);
    }

    private static bool IsGoogleAuthoritative(GoogleIdentity identity)
    {
        var isGmail = identity.Email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase);

        return isGmail || !string.IsNullOrEmpty(identity.HostedDomain);
    }

    private bool IsAllowedToRegister(string email)
    {
        var allowed = googleOptions.Value.AllowedEmails
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return allowed.Contains(email, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<string> GetDisplayName(IdentityUser user, string fallback)
    {
        var claims = await userManager.GetClaimsAsync(user);

        return claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value ?? fallback;
    }

    private string GenerateJwt(IdentityUser user, string displayName)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var expires = DateTime.UtcNow.AddMinutes(double.Parse(config["Jwt:ExpiresInMinutes"]!));

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Email, user.Email!),
            new Claim(ClaimTypes.Name, displayName),
        };

        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"],
            audience: config["Jwt:Audience"],
            claims: claims,
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
