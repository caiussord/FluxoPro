using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace FluxoPro.Api.Services.ArtificialIntelligence;

public sealed class OpenAiProvider(IHttpClientFactory clients, IConfiguration configuration) : IAiProvider
{
    public async Task<AiProviderResult> AnalyzeAsync(AiProviderRequest request, CancellationToken cancellationToken)
    {
        var key = configuration["AI:ApiKey"];
        var model = configuration["AI:Model"];
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(model))
            throw new InvalidOperationException("Provedor de IA não configurado.");

        using var message = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        message.Content = JsonContent.Create(new
        {
            model,
            instructions = request.Instructions,
            input = request.Input,
            store = false,
            max_output_tokens = configuration.GetValue("AI:MaxOutputTokens", 800),
            text = new { format = new { type = "json_schema", name = "quote_analysis", strict = true,
                schema = new { type = "object", properties = new { result = new { type = "string" } },
                    required = new[] { "result" }, additionalProperties = false } } }
        });
        using var response = await clients.CreateClient("ai").SendAsync(message, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        foreach (var output in document.RootElement.GetProperty("output").EnumerateArray())
        {
            if (!output.TryGetProperty("content", out var content)) continue;
            foreach (var part in content.EnumerateArray())
            {
                if (!part.TryGetProperty("type", out var type) || type.GetString() != "output_text") continue;
                var parsed = JsonDocument.Parse(part.GetProperty("text").GetString()!);
                using (parsed) return new AiProviderResult(parsed.RootElement.GetProperty("result").GetString()!, "OpenAI", model);
            }
        }
        throw new InvalidOperationException("Resposta de IA sem conteúdo válido.");
    }
}
