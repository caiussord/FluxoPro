using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Infrastructure.Automation;

namespace FluxoPro.Api.Infrastructure;

public sealed class WebhookDispatcher(QuoteRepository repository, IAutomationService automation, ILogger<WebhookDispatcher> log) : BackgroundService
{
    private readonly string _owner = Guid.NewGuid().ToString("N");

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await repository.ExpireStale();
                if (automation.Enabled)
                    foreach (var id in await repository.LeaseDue(_owner, 20))
                    {
                        try
                        {
                            var accepted = await automation.DispatchAsync(id, stop);
                            await repository.DispatchResult(new(id, _owner, accepted, accepted ? null : "Webhook recusado"));
                        }
                        catch (Exception ex) when (!stop.IsCancellationRequested)
                        {
                            log.LogWarning("Webhook falhou para {Id}: {Type}", id, ex.GetType().Name);
                            await repository.DispatchResult(new(id, _owner, false, ex.GetType().Name));
                        }
                    }
            }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                log.LogError("Dispatcher interrompido nesta rodada: {Type}", ex.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromSeconds(10), stop);
        }
    }
}
