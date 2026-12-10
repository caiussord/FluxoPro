using System.Net;
using System.Text.Json;
using FluxoPro.Api.Infrastructure.Automation;
using FluxoPro.Api.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace FluxoPro.Tests;

public sealed class AdapterTests
{
    [Fact]
    public async Task N8nAdapterSendsAuthenticatedEvent()
    {
        HttpRequestMessage? observed = null;
        string? body = null;
        var client = new HttpClient(new FakeHandler(async request =>
        {
            observed = request;
            body = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["FLUXOPRO_N8N_WEBHOOK_URL"] = "https://example.test/webhook",
            ["FLUXOPRO_N8N_WEBHOOK_KEY"] = "example-secret"
        }).Build();
        var adapter = new N8nAutomationAdapter(new FakeFactory(client), config);
        var id = Guid.NewGuid();
        Assert.True(adapter.Enabled);
        Assert.True(await adapter.DispatchAsync(id, CancellationToken.None));
        Assert.Equal("https://example.test/webhook", observed?.RequestUri?.ToString());
        Assert.Equal("example-secret", observed?.Headers.GetValues("X-Webhook-Key").Single());
        using var payload = JsonDocument.Parse(body!);
        Assert.Equal(id.ToString(), payload.RootElement.GetProperty("id").GetString());
        Assert.Equal(id.ToString(), payload.RootElement.GetProperty("eventId").GetString());
    }

    [Fact]
    public async Task N8nAdapterReturnsFailureForRejectedWebhook()
    {
        var client = new HttpClient(new FakeHandler(_ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["FLUXOPRO_N8N_WEBHOOK_URL"] = "https://example.test/webhook",
            ["FLUXOPRO_N8N_WEBHOOK_KEY"] = "example-secret"
        }).Build();
        var adapter = new N8nAutomationAdapter(new FakeFactory(client), configuration);
        Assert.False(await adapter.DispatchAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task DispatchServiceAcceptsAlternativeAutomationImplementation()
    {
        var id = Guid.NewGuid();
        var queue = new RecordingQueue(id);
        var automation = new RecordingAutomation();

        await new QuoteDispatchService(queue, automation).DispatchBatch(CancellationToken.None);

        Assert.Equal(1, queue.ExpirationCount);
        Assert.Equal(id, automation.DispatchedId);
        Assert.Equal(id, queue.Outcome?.Id);
        Assert.True(queue.Outcome?.Success);
    }

    private sealed class RecordingQueue(Guid id) : IQuoteDispatchQueue
    {
        public int ExpirationCount { get; private set; }
        public DispatchOutcome? Outcome { get; private set; }

        public Task ExpireStale()
        {
            ExpirationCount++;
            return Task.CompletedTask;
        }

        public Task<List<Guid>> LeaseDue(string owner, int limit) => Task.FromResult(new List<Guid> { id });

        public Task DispatchResult(DispatchOutcome outcome)
        {
            Outcome = outcome;
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingAutomation : IAutomationService
    {
        public bool Enabled => true;
        public Guid? DispatchedId { get; private set; }

        public Task<bool> DispatchAsync(Guid quoteId, CancellationToken cancellationToken)
        {
            DispatchedId = quoteId;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => respond(request);
    }
}
