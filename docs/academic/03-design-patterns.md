# Padrões de projeto aplicados

## Builder — criação de objeto (padrão criacional)

**Objetivo:** construir o documento do pedido a partir de dados persistidos, sem espalhar a montagem de seus campos pela renderização. `QuoteDocumentBuilder` é a classe construtora concreta; `QuoteDocument` é o produto. Não há interface de builder porque só existe uma construção documentada.

Trecho real de `src/FluxoPro.Api/Services/QuoteDocumentBuilder.cs`, classe `QuoteDocumentBuilder`, métodos `ForQuote` e `Build`:

```csharp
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
```

`PdfService.GeneratePdf` chama `new QuoteDocumentBuilder().ForQuote(quote).Build()`. `EmailMessageBuilder` aplica a mesma construção encadeada a assunto e corpo; as versões HTML e texto saem do mesmo pedido e template. A extensão possível é adicionar etapas ou produtos de documento sem modificar a persistência. O polimorfismo não é elemento necessário neste Builder concreto; não há interface fictícia.

## Adapter — integração (padrão estrutural)

**Objetivo:** adaptar a chamada HTTP do n8n ao contrato usado pelo dispatcher. `IAutomationService` é a abstração, `N8nAutomationAdapter` é a classe concreta, e o serviço externo é o webhook n8n.

Trecho real de `src/FluxoPro.Api/Infrastructure/Automation/N8nAutomationAdapter.cs`, método `DispatchAsync`:

```csharp
using var request = new HttpRequestMessage(HttpMethod.Post, configuration["FLUXOPRO_N8N_WEBHOOK_URL"]);
request.Headers.Add("X-Webhook-Key", configuration["FLUXOPRO_N8N_WEBHOOK_KEY"]);
request.Content = JsonContent.Create(new { id = quoteId, eventId = quoteId });
using var response = await clients.CreateClient("webhook").SendAsync(request, cancellationToken);
return response.IsSuccessStatusCode;
```

`WebhookDispatcher` usa `IAutomationService` polimorficamente e não conhece cabeçalho, URL ou `HttpClient`. Uma implementação alternativa pode substituir o adapter na composição de `Program.cs`. O teste `AdapterTests` usa um handler HTTP controlado para conferir payload e cabeçalho sem chamar n8n real. O fluxo atravessa serviço em segundo plano, contrato de infraestrutura, adapter HTTP e API externa.

## State — ciclo de vida (padrão comportamental)

**Objetivo:** representar as regras de transição por estado de pedido. `IQuoteState` define `CanTransition` e `CanRetry`; `ReceivedState`, `ProcessingState`, `CompletedState`, `FailedState` e `UnknownState` são implementações concretas. `QuoteStates.ForStatus` seleciona a implementação, e `QuoteProcessingRepository.ChangeStatus` usa o contrato de forma polimórfica.

Trecho real de `src/FluxoPro.Api/Infrastructure/QuoteProcessingRepository.cs`, método `ChangeStatus`:

```csharp
if (!QuoteStates.ForStatus(current.Value.Status).CanTransition(change.NextStatus, current.Value.PdfGenerated))
    return ChangeResult.Conflict;
```

Trecho real de `src/FluxoPro.Api/Models/QuoteStates.cs`, classe `ProcessingState`:

```csharp
public bool CanTransition(string next, bool pdfGenerated) =>
    next == QuoteStatus.Failed || next == QuoteStatus.Completed && pdfGenerated;
```

Adicionar um novo estado exige uma implementação e registro em `ForStatus`; não há troca automática sem essa alteração explícita. `DispatchResult` e `ExpireStale` fazem as transições `Recebida → Falha` e `Em processamento → Falha` diretamente no SQL para preservar guarda, contagem de tentativas e histórico na mesma transação. Ambas são permitidas pelo contrato `IQuoteState`. O teste de expiração e os testes de webhook conferem essa consistência; a decisão está detalhada em [arquitetura](04-arquitetura-integracoes.md).

## Arquitetura em camadas e histórico

Endpoints HTTP chamam serviços e repositórios; a construção de documentos pertence à camada de serviços, a automação externa à infraestrutura e os estados ao modelo. O commit base `df67665` pode ser consultado com `git show` para comparar o antigo `QuoteRepository` e o antigo `WebhookDispatcher` com os arquivos citados acima. Builder, Adapter e State permanecem padrões distintos, sem reimplementação nesta revisão final.
