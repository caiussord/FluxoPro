using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Models;

namespace FluxoPro.Api.Services;

public enum QuoteSubmissionStatus
{
    Created,
    Existing,
    InvalidQuote,
    InvalidKey,
    Conflict
}

public sealed record QuoteSubmissionResult
{
    public QuoteSubmissionStatus Status { get; init; }
    public Quote? Quote { get; init; }
    public Dictionary<string, string[]>? Errors { get; init; }
}

public sealed class QuoteSubmissionService(QuoteRepository quotes, ServiceCatalogRepository catalog)
{
    public async Task<QuoteSubmissionResult> Submit(CreateQuote input, string idempotencyKey)
    {
        var prices = await catalog.ActivePrices();
        var errors = QuoteValidation.Validate(input, prices);
        if (errors.Count > 0) return new() { Status = QuoteSubmissionStatus.InvalidQuote, Errors = errors };
        if (!Regex.IsMatch(idempotencyKey, "^[a-zA-Z0-9_-]{8,128}$"))
            return new() { Status = QuoteSubmissionStatus.InvalidKey };

        var quote = Normalize(input);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(quote))));
        var (stored, conflict, existing) = await quotes.Create(new()
        {
            Quote = quote,
            IdempotencyKey = idempotencyKey,
            PayloadHash = hash,
            UnitPrice = prices[quote.Servico]
        });
        if (conflict) return new() { Status = QuoteSubmissionStatus.Conflict };
        return new() { Status = existing ? QuoteSubmissionStatus.Existing : QuoteSubmissionStatus.Created, Quote = stored };
    }

    private static CreateQuote Normalize(CreateQuote quote) => quote with
    {
        Nome = quote.Nome.Trim(),
        Email = quote.Email.Trim().ToLowerInvariant(),
        Telefone = quote.Telefone?.Trim(),
        Servico = quote.Servico.Trim(),
        Descricao = quote.Descricao.Trim()
    };
}
