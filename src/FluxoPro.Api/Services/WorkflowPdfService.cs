using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Models;

namespace FluxoPro.Api.Services;

public enum WorkflowPdfStatus
{
    Ready,
    NotFound,
    NotProcessing,
    StateChanged
}

public sealed record WorkflowPdfResult(WorkflowPdfStatus Status, byte[]? Pdf = null);

public sealed class WorkflowPdfService(QuotePdfService documents, QuoteProcessingRepository processing)
{
    public async Task<WorkflowPdfResult> Generate(Guid id)
    {
        var quote = await documents.FindQuote(id);
        if (quote is null) return new(WorkflowPdfStatus.NotFound);
        if (quote.Status != QuoteStatus.Processing) return new(WorkflowPdfStatus.NotProcessing);

        var bytes = documents.GeneratePdf(quote);
        if (!await processing.MarkPdf(id)) return new(WorkflowPdfStatus.StateChanged);
        return new(WorkflowPdfStatus.Ready, bytes);
    }
}
