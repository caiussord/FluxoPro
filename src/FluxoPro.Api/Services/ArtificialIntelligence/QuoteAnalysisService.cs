using System.Security.Cryptography;
using System.Text;
using FluxoPro.Api.Infrastructure;

namespace FluxoPro.Api.Services.ArtificialIntelligence;

public sealed class QuoteAnalysisService(QuoteRepository quotes, AiAnalysisRepository analyses,
    IEnumerable<IQuoteAnalysisStrategy> strategies, IAiProvider provider, IConfiguration configuration,
    ILogger<QuoteAnalysisService> logger)
{
    public async Task<(AiSuggestion? suggestion, string? error)> AnalyzeAsync(
        AnalysisCommand command, CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("AI:Enabled", false)) return (null, "Serviço de IA desabilitado.");
        var strategy = strategies.FirstOrDefault(item => item.Kind == command.Kind);
        if (strategy is null) return (null, "Tipo de análise inválido.");
        var quote = await quotes.Get(command.QuoteId);
        if (quote is null) return (null, "Solicitação não encontrada.");
        var request = strategy.CreateRequest(quote);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.Input)));
        var existing = (await analyses.History(quote.Id)).FirstOrDefault(item => item.Kind == command.Kind && item.Status == "completed");
        if (existing is not null) return (existing, null);
        var pending = new AiSuggestion(Guid.NewGuid(), quote.Id, command.Kind, "", "", "",
            DateTimeOffset.UtcNow, "processing", command.RequestedBy);
        var limit = Math.Clamp(configuration.GetValue("AI:DailyLimit", 20), 1, 1000);
        var reservation = await analyses.Reserve(new AiReservation(pending, hash, limit));
        if (reservation == AiReservationResult.Duplicate) return (null, "Análise já solicitada para esta descrição.");
        if (reservation == AiReservationResult.LimitReached) return (null, "Limite diário de análises atingido.");
        try
        {
            var result = await provider.AnalyzeAsync(request, cancellationToken);
            if (!strategy.IsValid(result.Result)) throw new InvalidOperationException("Resultado inválido.");
            var completed = pending with { Result = result.Result, Provider = result.Provider,
                Model = result.Model, Status = "completed" };
            await analyses.Complete(completed);
            return (completed, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await analyses.Fail(pending.Id);
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Análise de IA falhou: {Type}", exception.GetType().Name);
            await analyses.Fail(pending.Id);
            return (null, "Análise indisponível no momento.");
        }
    }
}

public sealed record AnalysisCommand(Guid QuoteId, string Kind, string RequestedBy);
