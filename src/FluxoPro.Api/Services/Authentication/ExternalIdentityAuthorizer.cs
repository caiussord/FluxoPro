using System.Security.Claims;

namespace FluxoPro.Api.Services.Authentication;

public sealed class ExternalIdentityAuthorizer(IConfiguration configuration)
{
    public bool Authorize(ClaimsPrincipal? principal, string issuer)
    {
        var subject = principal?.FindFirst("sub")?.Value ?? principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(subject)) return false;

        var identities = configuration.GetSection("Authentication:Administrators").GetChildren();
        var authorizedIdentity = identities.FirstOrDefault(identity =>
            string.Equals(identity["Issuer"], issuer, StringComparison.Ordinal) &&
            string.Equals(identity["Subject"], subject, StringComparison.Ordinal));
        var userId = authorizedIdentity?["UserId"];
        if (string.IsNullOrWhiteSpace(userId) || principal?.Identity is not ClaimsIdentity identity) return false;

        identity.AddClaim(new Claim(ClaimTypes.Role, "Admin"));
        identity.AddClaim(new Claim("fluxopro_user_id", userId));
        return true;
    }
}
