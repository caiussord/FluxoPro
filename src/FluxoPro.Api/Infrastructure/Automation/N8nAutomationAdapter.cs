using System.Net.Http.Json;

namespace FluxoPro.Api.Infrastructure.Automation;

public sealed class N8nAutomationAdapter(IHttpClientFactory clients, IConfiguration configuration) : IAutomationService
{
    public bool Enabled => Uri.TryCreate(configuration["FLUXOPRO_N8N_WEBHOOK_URL"], UriKind.Absolute, out var url)
        && url.Scheme is "http" or "https" && !string.IsNullOrWhiteSpace(configuration["FLUXOPRO_N8N_WEBHOOK_KEY"]);

    public async Task<bool> DispatchAsync(Guid quoteId, CancellationToken cancellationToken)
    {
        if (!Enabled) return false;
        using var request = new HttpRequestMessage(HttpMethod.Post, configuration["FLUXOPRO_N8N_WEBHOOK_URL"]);
        request.Headers.Add("X-Webhook-Key", configuration["FLUXOPRO_N8N_WEBHOOK_KEY"]);
        request.Content = JsonContent.Create(new { id = quoteId, eventId = quoteId });
        using var response = await clients.CreateClient("webhook").SendAsync(request, cancellationToken);
        return response.IsSuccessStatusCode;
    }
}
