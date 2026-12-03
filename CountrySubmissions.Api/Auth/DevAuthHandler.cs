using System.Security.Claims;
using System.Text.Encodings.Web;
using CountrySubmissions.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace CountrySubmissions.Api.Auth;

// DEVELOPMENT ONLY: trusts the X-User-Id header.
public class DevAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AppDbContext db)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Dev";
    public const string HeaderName = "X-User-Id";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var header))
            return AuthenticateResult.NoResult();

        if (!int.TryParse(header.ToString(), out var userId))
            return AuthenticateResult.Fail("Invalid user id.");

        // Loaded on every request, so role and country changes apply immediately.
        var user = await db.Users.FindAsync(userId);
        if (user is null)
            return AuthenticateResult.Fail("Unknown user.");

        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Role, user.Role.ToString())
        ];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }
}