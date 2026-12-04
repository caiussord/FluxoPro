using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace FluxoPro.Api.Services.Authentication;

public static class AdminAuthenticationRegistration
{
    public static void AddAdminAuthentication(this WebApplicationBuilder builder)
    {
        builder.Services.AddTransient<AuthorizedOpenIdConnectEvents>();
        builder.Services.AddAuthentication("Admin").AddCookie("Admin", options =>
        {
            options.Cookie.Name = "fluxopro_admin";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = builder.Environment.IsProduction()
                ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.Events = new CookieAuthenticationEvents
            {
                OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = 401;
                    return Task.CompletedTask;
                },
                OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = 403;
                    return Task.CompletedTask;
                }
            };
        });

        AddGoogleProvider(builder);

        builder.Services.AddAuthorization(options =>
            options.AddPolicy("AdminAccess", policy => policy.RequireRole("Admin")));
    }

    private static void AddGoogleProvider(WebApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection("Authentication:Google");
        if (string.IsNullOrWhiteSpace(section["ClientId"]) ||
            string.IsNullOrWhiteSpace(section["ClientSecret"])) return;

        builder.Services.AddAuthentication().AddOpenIdConnect("Google", options =>
        {
            options.Authority = "https://accounts.google.com";
            options.ClientId = section["ClientId"]!;
            options.ClientSecret = section["ClientSecret"]!;
            options.CallbackPath = "/signin-google";
            options.ResponseType = "code";
            options.UsePkce = true;
            options.SaveTokens = false;
            options.SignInScheme = "Admin";
            options.TokenValidationParameters.ValidateIssuer = true;
            options.TokenValidationParameters.ValidateAudience = true;
            options.EventsType = typeof(AuthorizedOpenIdConnectEvents);
        });
    }
}
