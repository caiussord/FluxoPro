using FluxoPro.Api.Endpoints;
using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Infrastructure.Automation;
using FluxoPro.Api.Services;
using FluxoPro.Api.Services.Authentication;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 16 * 1024);
builder.Services.AddSingleton<SqliteDatabase>();
builder.Services.AddSingleton<DatabaseInitializer>();
builder.Services.AddSingleton<QuoteRepository>();
builder.Services.AddSingleton<QuoteProcessingRepository>();
builder.Services.AddSingleton<IQuoteDispatchQueue>(provider => provider.GetRequiredService<QuoteProcessingRepository>());
builder.Services.AddSingleton<ServiceCatalogRepository>();
builder.Services.AddSingleton<EmailTemplateRepository>();
builder.Services.AddSingleton<QuoteSubmissionService>();
builder.Services.AddSingleton<QuotePdfService>();
builder.Services.AddSingleton<WorkflowPdfService>();
builder.Services.AddSingleton<QuoteMessageService>();
builder.Services.AddSingleton<PdfService>();
builder.Services.AddSingleton<ExternalIdentityAuthorizer>();
builder.Services.AddSingleton<QuoteDispatchService>();
builder.Services.AddHostedService<WebhookDispatcher>();
builder.Services.AddSingleton<IAutomationService, N8nAutomationAdapter>();
builder.Services.AddHttpClient("webhook", client => client.Timeout = TimeSpan.FromSeconds(15));
builder.AddAdminAuthentication();
builder.Services.AddApiRateLimits();

var app = builder.Build();
await app.Services.GetRequiredService<DatabaseInitializer>().Initialize();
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
