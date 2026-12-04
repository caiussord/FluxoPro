using System.Security.Claims;

namespace FluxoPro.Api.Services.Authentication;

public sealed class ExternalIdentityAuthorizer(
    IConfiguration configuration,
    ILogger<ExternalIdentityAuthorizer>? logger = null)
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
        if (string.IsNullOrWhiteSpace(userId) || principal?.Identity is not ClaimsIdentity identity)
        {
            LogDeniedIdentity(issuer, subject);
            return false;
        }

        identity.AddClaim(new Claim(ClaimTypes.Role, "Admin"));
        identity.AddClaim(new Claim("fluxopro_user_id", userId));
        return true;
    }

    private void LogDeniedIdentity(string issuer, string subject)
    {
        if (!configuration.GetValue<bool>("Authentication:Diagnostics:LogDeniedIdentity")) return;
        if (!string.Equals(configuration["ASPNETCORE_ENVIRONMENT"], "Development", StringComparison.OrdinalIgnoreCase)) return;
        logger?.LogWarning("Identidade federada negada: Issuer={Issuer}; Subject={Subject}", issuer, subject);
    }
}
