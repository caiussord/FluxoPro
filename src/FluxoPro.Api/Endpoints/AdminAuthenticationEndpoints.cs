using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FluxoPro.Api.Models;
using Microsoft.AspNetCore.Authentication;

namespace FluxoPro.Api.Endpoints;

public static class AdminAuthenticationEndpoints
{
    public static void MapAdminAuthentication(this WebApplication app)
    {
        var configuration = app.Configuration;
        app.MapPost("/api/admin/login", async (AdminLogin input, HttpContext context) =>
        {
            var expected = configuration["FLUXOPRO_ADMIN_PASSWORD"];
            if (string.IsNullOrWhiteSpace(expected) || expected.Length < 16)
                return Results.Problem("Defina FLUXOPRO_ADMIN_PASSWORD com pelo menos 16 caracteres.", statusCode: 503);

            var supplied = input.Password ?? "";
            if (supplied.Length != expected.Length ||
                !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(expected)))
                return Results.Unauthorized();

            var identity = new ClaimsIdentity([
                new Claim(ClaimTypes.Name, "Administrador"),
                new Claim(ClaimTypes.Role, "Admin")], "Admin");
            await context.SignInAsync("Admin", new ClaimsPrincipal(identity));
            return Results.NoContent();
        }).RequireRateLimiting("login");

        app.MapGet("/api/admin/auth/providers", (IConfiguration configuration) => Results.Ok(new
        {
            google = IsGoogleConfigured(configuration)
        }));
        app.MapGet("/api/admin/auth/google", (IConfiguration configuration) =>
        {
            if (!IsGoogleConfigured(configuration)) return Results.NotFound();
            return Results.Challenge(new AuthenticationProperties { RedirectUri = "/admin" }, ["Google"]);
        }).RequireRateLimiting("login");
    }

    private static bool IsGoogleConfigured(IConfiguration configuration) =>
        !string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientId"]) &&
        !string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientSecret"]);
}
