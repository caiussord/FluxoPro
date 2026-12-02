using FluxoPro.Api.Models;

namespace FluxoPro.Api.Services.ArtificialIntelligence;

public sealed record AiSuggestion(Guid Id, Guid QuoteId, string Kind, string Result, string Provider,
    string Model, DateTimeOffset CreatedAt, string Status, string RequestedBy);

public sealed record AiProviderRequest(string Instructions, string Input);
public sealed record AiProviderResult(string Result, string Provider, string Model);

public interface IAiProvider
{
    Task<AiProviderResult> AnalyzeAsync(AiProviderRequest request, CancellationToken cancellationToken);
}

public interface IQuoteAnalysisStrategy
{
    string Kind { get; }
    AiProviderRequest CreateRequest(Quote quote);
    bool IsValid(string result);
}
