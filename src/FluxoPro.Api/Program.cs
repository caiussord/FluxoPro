using System.Threading.RateLimiting;
using FluxoPro.Api.Endpoints;
using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using FluxoPro.Api.Services.Authentication;
using FluxoPro.Api.Services.ArtificialIntelligence;
using FluxoPro.Api.Infrastructure.Automation;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 16 * 1024);
builder.Services.AddSingleton<QuoteRepository>();
builder.Services.AddSingleton<PdfService>();
builder.Services.AddSingleton<ExternalIdentityAuthorizer>();
builder.Services.AddSingleton<AiAnalysisRepository>();
builder.Services.AddSingleton<IQuoteAnalysisStrategy, SummaryStrategy>();
builder.Services.AddSingleton<IQuoteAnalysisStrategy, ClassificationStrategy>();
builder.Services.AddSingleton<IQuoteAnalysisStrategy, CommercialStrategy>();
builder.Services.AddSingleton<IQuoteAnalysisStrategy, ResponseStrategy>();
builder.Services.AddSingleton<SimulatedAiProvider>();
builder.Services.AddSingleton<OpenAiProvider>();
builder.Services.AddSingleton<IAiProvider>(services =>
    string.Equals(builder.Configuration["AI:Provider"], "OpenAI", StringComparison.OrdinalIgnoreCase)
        ? services.GetRequiredService<OpenAiProvider>() : services.GetRequiredService<SimulatedAiProvider>());
builder.Services.AddSingleton<QuoteAnalysisService>();
builder.Services.AddHttpClient("ai", client => client.Timeout = TimeSpan.FromSeconds(
    Math.Clamp(builder.Configuration.GetValue("AI:TimeoutSeconds", 30), 5, 120)));
builder.Services.AddHostedService<WebhookDispatcher>();
builder.Services.AddSingleton<IAutomationService, N8nAutomationAdapter>();
builder.Services.AddHttpClient("webhook", client => client.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddAuthentication("Admin").AddCookie("Admin", options =>
{
    options.Cookie.Name = "fluxopro_admin";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.Events = new CookieAuthenticationEvents
    {
        OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; },
        OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; }
    };
});
foreach (var provider in new[] { "Google", "Microsoft" })
{
    var section = builder.Configuration.GetSection($"Authentication:{provider}");
    if (string.IsNullOrWhiteSpace(section["ClientId"]) || string.IsNullOrWhiteSpace(section["ClientSecret"])) continue;
    if (provider == "Microsoft" && string.IsNullOrWhiteSpace(section["TenantId"])) continue;
    builder.Services.AddAuthentication().AddOpenIdConnect(provider, options =>
    {
        options.Authority = provider == "Google" ? "https://accounts.google.com" : $"https://login.microsoftonline.com/{section["TenantId"]}/v2.0";
        options.ClientId = section["ClientId"]!;
        options.ClientSecret = section["ClientSecret"]!;
        options.CallbackPath = provider == "Google" ? "/signin-google" : "/signin-microsoft";
        options.ResponseType = "code";
        options.UsePkce = true;
        options.SaveTokens = false;
        options.SignInScheme = "Admin";
        options.TokenValidationParameters.ValidateIssuer = true;
        options.TokenValidationParameters.ValidateAudience = true;
        options.Events = new OpenIdConnectEvents
        {
            OnTokenValidated = async context =>
            {
                var authorizer = context.HttpContext.RequestServices.GetRequiredService<ExternalIdentityAuthorizer>();
                if (!authorizer.Authorize(context.Principal, context.SecurityToken.Issuer))
                {
                    context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>()
                        .LogWarning("Acesso federado recusado para {Provider}", provider);
                    context.Fail("Usuário não autorizado.");
                }
                else
                    context.HttpContext.RequestServices.GetRequiredService<ILogger<Program>>()
                        .LogInformation("Acesso federado autorizado para {Provider}", provider);
                await Task.CompletedTask;
            },
            OnRemoteFailure = context =>
            {
                context.Response.Redirect("/admin?auth=denied");
                context.HandleResponse();
                return Task.CompletedTask;
            }
        };
    });
}
builder.Services.AddAuthorization(options => options.AddPolicy("AdminAccess", policy => policy.RequireRole("Admin")));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("public", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(5), QueueLimit = 0 }));
});

var app = builder.Build();
await app.Services.GetRequiredService<QuoteRepository>().Initialize();
await app.Services.GetRequiredService<AiAnalysisRepository>().Initialize();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapGet("/admin", () => Results.Redirect("/admin.html"));
app.MapPublic();
app.MapInternal();
app.MapAdmin();
app.Run();

public partial class Program { }
