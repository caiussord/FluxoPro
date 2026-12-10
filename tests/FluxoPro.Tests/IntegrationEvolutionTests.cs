using System.Security.Claims;
using FluxoPro.Api.Models;
using FluxoPro.Api.Services.Authentication;
using FluxoPro.Api.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FluxoPro.Tests;

public sealed class IntegrationEvolutionTests
{
    [Fact]
    public void StatePreservesPdfAndRetryRules()
    {
        Assert.True(QuoteStates.ForStatus(QuoteStatus.Received).CanTransition(QuoteStatus.Processing, false));
        Assert.False(QuoteStates.ForStatus(QuoteStatus.Processing).CanTransition(QuoteStatus.Completed, false));
        Assert.True(QuoteStates.ForStatus(QuoteStatus.Processing).CanTransition(QuoteStatus.Completed, true));
        Assert.False(QuoteStates.ForStatus(QuoteStatus.Completed).CanTransition(QuoteStatus.Failed, true));
        Assert.True(QuoteStates.ForStatus(QuoteStatus.Failed).CanRetry(false));
        Assert.False(QuoteStates.ForStatus(QuoteStatus.Failed).CanRetry(true));
        Assert.False(QuoteStates.ForStatus("Desconhecido").CanTransition(QuoteStatus.Processing, false));
        Assert.False(QuoteStates.ForStatus("Desconhecido").CanRetry(false));
    }

    [Fact]
    public async Task GoogleUsesPkceAndAuthorizationEvents()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Google:ClientId"] = "google-client",
            ["Authentication:Google:ClientSecret"] = "google-secret"
        });
        builder.AddAdminAuthentication();
        using var app = builder.Build();
        var options = app.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>();
        var configured = options.Get("Google");
        Assert.True(configured.UsePkce);
        Assert.Equal("/signin-google", configured.CallbackPath);
        Assert.Equal(typeof(AuthorizedOpenIdConnectEvents), configured.EventsType);
        Assert.True(configured.TokenValidationParameters.ValidateIssuer);
        Assert.True(configured.TokenValidationParameters.ValidateAudience);
        var schemes = await app.Services.GetRequiredService<IAuthenticationSchemeProvider>().GetAllSchemesAsync();
        Assert.Single(schemes, scheme => scheme.Name != "Admin");
        Assert.Contains(schemes, scheme => scheme.Name == "Google");
    }

    [Fact]
    public void BuilderRequiresQuoteAndTemplateAndRendersBothFormats()
    {
        Assert.Throws<InvalidOperationException>(() => new EmailMessageBuilder().Build());
        var now = DateTimeOffset.UtcNow;
        var quote = new Quote
        {
            Id = Guid.NewGuid(), Nome = "Ana", Email = "ana@example.com", Servico = "Landing page",
            Descricao = "Descrição fictícia", Quantidade = 1, ValorEstimado = 500m,
            Status = QuoteStatus.Received, CriadoEm = now, AtualizadoEm = now
        };
        var message = new EmailMessageBuilder().ForQuote(quote)
            .UsingTemplate(new EmailTemplate { Chave = "cliente", Assunto = "Pedido {{id}}", Corpo = "Olá, {{nome}}" })
            .Build();
        Assert.Contains(quote.Id.ToString(), message.Assunto);
        Assert.Contains("Olá, Ana", message.Texto);
        Assert.Contains("Ana", message.Html);
    }

    [Fact]
    public void DocumentBuilderPreservesHistoricalValue()
    {
        Assert.Throws<InvalidOperationException>(() => new QuoteDocumentBuilder().Build());
        var now = DateTimeOffset.UtcNow;
        var quote = new Quote
        {
            Id = Guid.NewGuid(), Nome = "Ana", Email = "ana@example.com", Servico = "Landing page",
            Descricao = "Descrição fictícia", Quantidade = 2, ValorEstimado = 1000m,
            Status = QuoteStatus.Received, CriadoEm = now, AtualizadoEm = now
        };
        var document = new QuoteDocumentBuilder().ForQuote(quote).Build();
        Assert.Equal(quote.Id, document.Protocol);
        Assert.Equal(500m, document.UnitPrice);
        Assert.Equal(1000m, document.Total);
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
}
