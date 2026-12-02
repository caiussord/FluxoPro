namespace FluxoPro.Api.Services.ArtificialIntelligence;

public sealed class SimulatedAiProvider : IAiProvider
{
    public Task<AiProviderResult> AnalyzeAsync(AiProviderRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = request.Instructions switch
        {
            var instructions when instructions.Contains("classificação", StringComparison.OrdinalIgnoreCase) =>
                "Sugestão: análise manual. Confirme os requisitos e a complexidade com o cliente.",
            var instructions when instructions.Contains("riscos de escopo", StringComparison.OrdinalIgnoreCase) =>
                "Sugestão: confirme entregáveis, prazo e critérios de aceite antes de elaborar uma proposta.",
            var instructions when instructions.Contains("resposta ao cliente", StringComparison.OrdinalIgnoreCase) =>
                "Olá! Recebemos sua solicitação. Vamos confirmar os detalhes do escopo antes de apresentar uma proposta. Esta é uma sugestão para revisão da equipe.",
            _ => "Resumo demonstrativo: solicitação recebida para análise. Confirme objetivos, requisitos e informações ausentes com o cliente."
        };
        return Task.FromResult(new AiProviderResult(result, "Simulated", "local"));
    }
}
