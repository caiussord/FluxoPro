using FluxoPro.Api.Infrastructure.Automation;

namespace FluxoPro.Api.Infrastructure;

public sealed class QuoteDispatchService(IQuoteDispatchQueue queue, IAutomationService automation)
{
    private const int DispatchBatchSize = 20;
    private readonly string _owner = Guid.NewGuid().ToString("N");

    public async Task DispatchBatch(CancellationToken cancellationToken)
    {
        await queue.ExpireStale();
        if (!automation.Enabled) return;

        foreach (var id in await queue.LeaseDue(_owner, DispatchBatchSize))
            await DispatchOne(id, cancellationToken);
    }

    private async Task DispatchOne(Guid id, CancellationToken cancellationToken)
    {
        var (accepted, error) = await SendToAutomation(id, cancellationToken);
        await queue.DispatchResult(new() { Id = id, Owner = _owner, Success = accepted, Error = error });
    }

    private async Task<(bool Accepted, string? Error)> SendToAutomation(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var accepted = await automation.DispatchAsync(id, cancellationToken);
            return (accepted, accepted ? null : "Webhook recusado");
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            return (false, exception.GetType().Name);
        }
    }
}
