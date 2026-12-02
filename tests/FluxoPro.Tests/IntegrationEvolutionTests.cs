using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using FluxoPro.Api.Models;
using FluxoPro.Api.Services.Authentication;
using FluxoPro.Api.Services;
using FluxoPro.Api.Services.ArtificialIntelligence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FluxoPro.Tests;

public sealed class IntegrationEvolutionTests
{
    [Fact]
    public void StatePreservesPdfAndRetryRules()
    {
        Assert.True(QuoteStates.For(QuoteStatus.Received).CanTransition(QuoteStatus.Processing, false));
        Assert.False(QuoteStates.For(QuoteStatus.Processing).CanTransition(QuoteStatus.Completed, false));
        Assert.True(QuoteStates.For(QuoteStatus.Processing).CanTransition(QuoteStatus.Completed, true));
        Assert.False(QuoteStates.For(QuoteStatus.Completed).CanTransition(QuoteStatus.Failed, true));
        Assert.True(QuoteStates.For(QuoteStatus.Failed).CanRetry(false));
        Assert.False(QuoteStates.For(QuoteStatus.Failed).CanRetry(true));
    }

    [Fact]
    public void BuilderRequiresQuoteAndTemplateAndRendersBothFormats()
    {
        Assert.Throws<InvalidOperationException>(() => new EmailMessageBuilder().Build());
        var now = DateTimeOffset.UtcNow;
        var quote = new Quote(Guid.NewGuid(), "Ana", "ana@example.com", null, "Landing page",
            "Descrição fictícia", 1, 500m, QuoteStatus.Received, now, now, false, null);
        var message = new EmailMessageBuilder().ForQuote(quote)
            .UsingTemplate(new EmailTemplate("cliente", "Pedido {{id}}", "Olá, {{nome}}"))
            .Build();
        Assert.Contains(quote.Id.ToString(), message.Assunto);
        Assert.Contains("Olá, Ana", message.Texto);
        Assert.Contains("Ana", message.Html);
    }

    [Fact]
    public async Task StrategiesUseSameProviderWithoutSendingPersonalIdentifiers()
    {
        var now = DateTimeOffset.UtcNow;
        var quote = new Quote(Guid.NewGuid(), "Ana", "ana@example.com", "11999999999", "Landing page",
            "Preciso de uma página fictícia", 1, 500m, QuoteStatus.Received, now, now, false, null);
        var provider = new SimulatedAiProvider();
        IQuoteAnalysisStrategy[] strategies = [new SummaryStrategy(), new ClassificationStrategy(),
            new CommercialStrategy(), new ResponseStrategy()];
        foreach (var strategy in strategies)
        {
            var request = strategy.CreateRequest(quote);
            Assert.DoesNotContain("ana@example.com", request.Input);
            Assert.DoesNotContain("11999999999", request.Input);
            var result = await provider.AnalyzeAsync(request, CancellationToken.None);
            Assert.True(strategy.IsValid(result.Result));
        }
    }

    [Fact]
    public void ExternalIdentityRequiresExactIssuerAndSubject()
    {
        var settings = new Dictionary<string, string?>
        {
            ["Authentication:Administrators:0:Issuer"] = "https://accounts.google.com",
            ["Authentication:Administrators:0:Subject"] = "stable-123",
            ["Authentication:Administrators:0:UserId"] = "admin-demo"
        };
        var authorizer = new ExternalIdentityAuthorizer(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        ClaimsPrincipal User(string subject) => new(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, subject), new Claim(ClaimTypes.Email, "same@example.com")], "test"));
        Assert.False(authorizer.Authorize(User("different"), "https://accounts.google.com"));
        Assert.False(authorizer.Authorize(User("stable-123"), "https://wrong-issuer.test"));
        var allowed = User("stable-123");
        Assert.True(authorizer.Authorize(allowed, "https://accounts.google.com"));
        Assert.True(allowed.IsInRole("Admin"));
        Assert.Equal("admin-demo", allowed.FindFirst("fluxopro_user_id")?.Value);
    }

    [Fact]
    public async Task SimulatedAnalysisHasHistoryWithoutChangingQuote()
    {
        var database = Path.Combine(Path.GetTempPath(), "fluxopro-tests", Guid.NewGuid().ToString("N") + ".db");
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FLUXOPRO_DB_PATH"] = database,
                ["FLUXOPRO_ADMIN_PASSWORD"] = "admin-test-password-123456",
                ["AI:Enabled"] = "true",
                ["AI:Provider"] = "Simulated",
                ["AI:DailyLimit"] = "1"
            })));
        using var client = factory.CreateClient();
        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/solicitacoes");
        create.Headers.Add("Idempotency-Key", "ai-test-001");
        create.Content = JsonContent.Create(new CreateQuote("Ana Teste", "ana@example.com", null,
            "Landing page", "Página fictícia com escopo a esclarecer", 2, true));
        using var created = await client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/admin/quotes/{id}/ai")).StatusCode);
        using var login = await client.PostAsJsonAsync("/api/admin/login", new AdminLogin("admin-test-password-123456"));
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/quotes/{id}/ai/summary");
        request.Headers.Add("X-FluxoPro-Admin", "1");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var suggestion = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("completed", suggestion.GetProperty("status").GetString());
        Assert.Equal("Simulated", suggestion.GetProperty("provider").GetString());
        using var repeat = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/quotes/{id}/ai/summary");
        repeat.Headers.Add("X-FluxoPro-Admin", "1");
        using var repeated = await client.SendAsync(repeat);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        var cached = await repeated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(suggestion.GetProperty("id").GetGuid(), cached.GetProperty("id").GetGuid());
        using var overLimit = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/quotes/{id}/ai/classification");
        overLimit.Headers.Add("X-FluxoPro-Admin", "1");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.SendAsync(overLimit)).StatusCode);
        var history = await client.GetFromJsonAsync<JsonElement>($"/api/admin/quotes/{id}/ai");
        Assert.Single(history.EnumerateArray());
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/admin/quotes/{id}");
        Assert.Equal("Recebida", detail.GetProperty("quote").GetProperty("status").GetString());
        Assert.Equal(1000m, detail.GetProperty("quote").GetProperty("valorEstimado").GetDecimal());
    }
}
