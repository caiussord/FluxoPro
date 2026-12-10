# Clean Code no FluxoPro

Os exemplos abaixo vêm do código atual. Os caminhos indicam onde conferir a implementação completa; os trechos mostram apenas as linhas necessárias para cada critério.

## Nomes significativos

Em [`QuoteProcessingRepository`](../../src/FluxoPro.Api/Infrastructure/QuoteProcessingRepository.cs), o nome da operação descreve seu efeito e o tipo da entrada descreve o resultado de uma tentativa de entrega:

```csharp
public async Task DispatchResult(DispatchOutcome outcome)
```

`DispatchOutcome` reúne ID, dono do lease, sucesso e erro da mesma tentativa. `LeaseDue`, `ExpireStale` e `RetrySafe` também indicam ações verificáveis no fluxo, sem depender de comentários para explicar sua intenção.

## Funções pequenas e responsabilidades

[`WebhookDispatcher`](../../src/FluxoPro.Api/Infrastructure/WebhookDispatcher.cs) controla o ciclo do serviço hospedado. [`QuoteDispatchService`](../../src/FluxoPro.Api/Infrastructure/QuoteDispatchService.cs) reserva pedidos, envia eventos e registra o resultado. A separação mantém o tratamento de falhas do ciclo fora da lógica de cada entrega:

```csharp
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
```

## Quantidade de parâmetros

Os serviços aceitam dados que pertencem à mesma operação, sem agrupar colaboradores de injeção em uma classe apenas para esconder parâmetros. [`WorkflowPdfService`](../../src/FluxoPro.Api/Services/WorkflowPdfService.cs) recebe `QuotePdfService`, que localiza e gera o documento, e `QuoteProcessingRepository`, que marca sua geração no banco:

```csharp
public sealed class WorkflowPdfService(QuotePdfService documents, QuoteProcessingRepository processing)
```

Nos endpoints, `[AsParameters]` vincula valores da mesma requisição. O handler público recebe `SubmitQuoteRequest` e `QuoteSubmissionService`; o modelo contém corpo e chave de idempotência. Os 16 records que tinham construtores posicionais com mais de dois parâmetros usam agora propriedades `init`. Por exemplo, em [`QuoteModels.cs`](../../src/FluxoPro.Api/Models/QuoteModels.cs):

```csharp
public sealed record CreateQuote
{
    public string Nome { get; init; } = null!;
    public string Email { get; init; } = null!;
    public string? Telefone { get; init; }
    public string Servico { get; init; } = null!;
    public string Descricao { get; init; } = null!;
    public int Quantidade { get; init; }
    public bool Consentimento { get; init; }
}
```

O telefone continua opcional no JSON. O teste `CreateQuoteJsonKeepsOptionalPhoneAndPropertyNames` verifica a desserialização sem esse campo e os nomes serializados. A análise sintática Roslyn percorreu declarações de métodos, construtores, funções locais e lambdas em `src/` e `tests/`: não encontrou assinaturas com mais de dois parâmetros nem estruturas de controle com mais de um nível de aninhamento. Essa verificação é sintática e não substitui a leitura do comportamento.

## Duplicação

[`QuoteRepository`](../../src/FluxoPro.Api/Infrastructure/QuoteRepository.cs) usa o mesmo filtro e os mesmos parâmetros na contagem e na página de resultados:

```csharp
var total = await CountMatches(connection, normalized);
var items = await ReadPage(connection, normalized);
return new() { Items = items, Total = total, Page = normalized.Page, PageSize = normalized.PageSize };
```

`CountMatches` e `ReadPage` usam `SearchFilter` e `SearchParameters`. Assim, mudar um critério de busca não exige copiar a condição SQL em dois lugares.

## Condicionais e aninhamento

[`QuoteProcessingRepository.ChangeStatus`](../../src/FluxoPro.Api/Infrastructure/QuoteProcessingRepository.cs) interrompe a operação antes do `UPDATE` quando o pedido não existe ou a transição é proibida:

```csharp
if (current is null) return ChangeResult.NotFound;
if (!QuoteStates.ForStatus(current.Value.Status).CanTransition(change.NextStatus, current.Value.PdfGenerated))
    return ChangeResult.Conflict;
```

O método conserva a leitura, a atualização condicional e o histórico na mesma transação. Os callbacks de composição do PDF têm lambdas aninhadas para descrever a árvore visual exigida pelo QuestPDF; não são uma cadeia de decisões de negócio.

## Comentários e formatação

No [`QuoteProcessingRepository`](../../src/FluxoPro.Api/Infrastructure/QuoteProcessingRepository.cs), o comentário antes da atualização de tentativas explica a relação entre uma regra de estado e a garantia atômica do SQL:

```csharp
// Received -> Failed is allowed by ReceivedState; SQL keeps the attempt limit and lease guard atomic.
```

Constantes como `MaxDispatchAttempts`, `LeaseDuration` e `PollInterval` dão nome aos limites operacionais. A indentação e o espaçamento seguem o estilo C# do projeto. A compilação e os testes registrados em [Testes](05-testes.md) verificam o código executável; a leitura das condições e dos nomes continua necessária para avaliar clareza.
