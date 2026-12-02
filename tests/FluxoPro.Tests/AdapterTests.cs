using System.Net;
using System.Text;
using System.Text.Json;
using FluxoPro.Api.Infrastructure.Automation;
using FluxoPro.Api.Services.ArtificialIntelligence;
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
    public async Task OpenAiAdapterUsesStructuredOutputWithoutServerStorage()
    {
        string? body = null;
        string? authorization = null;
        var client = new HttpClient(new FakeHandler(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            authorization = request.Headers.Authorization?.ToString();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"output":[{"content":[{"type":"output_text","text":"{\"result\":\"Sugestão de teste\"}"}]}]}
                    """, Encoding.UTF8, "application/json")
            };
        }));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AI:ApiKey"] = "test-key",
            ["AI:Model"] = "test-model",
            ["AI:MaxOutputTokens"] = "123"
        }).Build();
        var adapter = new OpenAiProvider(new FakeFactory(client), config);
        var result = await adapter.AnalyzeAsync(new("Instruções", "Descrição"), CancellationToken.None);
        Assert.Equal("Sugestão de teste", result.Result);
        Assert.Equal("Bearer test-key", authorization);
        using var payload = JsonDocument.Parse(body!);
        Assert.False(payload.RootElement.GetProperty("store").GetBoolean());
        Assert.Equal("json_schema", payload.RootElement.GetProperty("text").GetProperty("format").GetProperty("type").GetString());
        Assert.Equal(123, payload.RootElement.GetProperty("max_output_tokens").GetInt32());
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
