using FluxoPro.Api.Models;

namespace FluxoPro.Api.Services;

public sealed record QuoteDocument
{
    public required Guid Protocol { get; init; }
    public required DateTimeOffset RequestedAt { get; init; }
    public required string CustomerName { get; init; }
    public required string CustomerEmail { get; init; }
    public required string Service { get; init; }
    public required int Quantity { get; init; }
    public required decimal UnitPrice { get; init; }
    public required decimal Total { get; init; }
    public required string Description { get; init; }
}

public sealed class QuoteDocumentBuilder
{
    private Quote? _quote;

    public QuoteDocumentBuilder ForQuote(Quote quote)
    {
        _quote = quote;
        return this;
    }

    public QuoteDocument Build()
    {
        var quote = _quote ?? throw new InvalidOperationException("Solicitação obrigatória para gerar o documento.");
        return new QuoteDocument
        {
            Protocol = quote.Id,
            RequestedAt = quote.CriadoEm,
            CustomerName = quote.Nome,
            CustomerEmail = quote.Email,
            Service = quote.Servico,
            Quantity = quote.Quantidade,
            UnitPrice = quote.Quantidade > 0 ? quote.ValorEstimado / quote.Quantidade : 0m,
            Total = quote.ValorEstimado,
            Description = quote.Descricao
        };
    }
}
