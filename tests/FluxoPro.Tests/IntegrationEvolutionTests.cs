using System.Security.Claims;
using FluxoPro.Api.Models;
using FluxoPro.Api.Services.Authentication;
using FluxoPro.Api.Services;
using Microsoft.Extensions.Configuration;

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
    public void DocumentBuilderPreservesHistoricalValue()
    {
        Assert.Throws<InvalidOperationException>(() => new QuoteDocumentBuilder().Build());
        var now = DateTimeOffset.UtcNow;
        var quote = new Quote(Guid.NewGuid(), "Ana", "ana@example.com", null, "Landing page",
            "Descrição fictícia", 2, 1000m, QuoteStatus.Received, now, now, false, null);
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
