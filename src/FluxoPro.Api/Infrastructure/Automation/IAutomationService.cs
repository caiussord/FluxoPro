namespace FluxoPro.Api.Infrastructure.Automation;

public interface IAutomationService
{
    bool Enabled { get; }
    Task<bool> DispatchAsync(Guid quoteId, CancellationToken cancellationToken);
}
