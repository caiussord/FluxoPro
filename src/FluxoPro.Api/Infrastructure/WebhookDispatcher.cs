namespace FluxoPro.Api.Infrastructure;

public sealed class WebhookDispatcher(
    QuoteDispatchService dispatch,
    ILogger<WebhookDispatcher> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await DispatchCycle(cancellationToken);
            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private async Task DispatchCycle(CancellationToken cancellationToken)
    {
        try
        {
            await dispatch.DispatchBatch(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError("Dispatcher interrompido nesta rodada: {Type}", exception.GetType().Name);
        }
    }
}
