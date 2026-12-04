using FluxoPro.Api.Infrastructure.Automation;

namespace FluxoPro.Api.Infrastructure;

public sealed class WebhookDispatcher(
    IQuoteDispatchQueue queue,
    IAutomationService automation,
    ILogger<WebhookDispatcher> logger) : BackgroundService
{
    private const int DispatchBatchSize = 20;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);
    private readonly string _owner = Guid.NewGuid().ToString("N");

    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await DispatchBatch(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError("Dispatcher interrompido nesta rodada: {Type}", exception.GetType().Name);
            }
            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private async Task DispatchBatch(CancellationToken cancellationToken)
    {
        await queue.ExpireStale();
        if (!automation.Enabled) return;

        foreach (var id in await queue.LeaseDue(_owner, DispatchBatchSize))
            await DispatchOne(id, cancellationToken);
    }

    private async Task DispatchOne(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var accepted = await automation.DispatchAsync(id, cancellationToken);
            await queue.DispatchResult(new(id, _owner, accepted,
                accepted ? null : "Webhook recusado"));
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Webhook falhou para {Id}: {Type}", id, exception.GetType().Name);
            await queue.DispatchResult(new(id, _owner, false, exception.GetType().Name));
        }
    }
}
