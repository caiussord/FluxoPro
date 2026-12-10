using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Models;

namespace FluxoPro.Api.Services;

public sealed class QuotePdfService(QuoteRepository quotes, PdfService pdf)
{
    public Task<Quote?> FindQuote(Guid id) => quotes.Get(id);

    public byte[] GeneratePdf(Quote quote) => pdf.GeneratePdf(quote);

    public async Task<byte[]?> GeneratePdf(Guid id)
    {
        var quote = await FindQuote(id);
        return quote is null ? null : GeneratePdf(quote);
    }
}
