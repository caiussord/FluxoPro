# Padrões de projeto

Os padrões foram aplicados a necessidades concretas: construir mensagens a partir de dados e templates, isolar a comunicação com o n8n e decidir transições conforme o estado do pedido.

## Builder — padrão criacional

**Objetivo e problema:** montar uma mensagem com assunto, corpo, texto e HTML sem espalhar essas etapas pelo serviço que busca os dados. Em [`EmailMessageBuilder`](../../src/FluxoPro.Api/Services/EmailMessageBuilder.cs), `ForQuote` informa o pedido, `UsingTemplate` informa o modelo e `Build` produz um `ComposedMessage` completo. [`QuoteMessageService.Compose`](../../src/FluxoPro.Api/Services/QuoteMessageService.cs) usa a sequência:

```csharp
return availableTemplates.ToDictionary(template => template.Chave,
    template => new EmailMessageBuilder().ForQuote(quote).UsingTemplate(template).Build());
```

**Destaque:** `ForQuote(quote) → UsingTemplate(template) → Build()` separa as entradas da criação do produto. `Build` exige ambas as entradas e chama `EmailComposer.ComposeText` e `ComposeHtml`, de modo que o resultado reúne as duas versões da mensagem. O serviço consumidor apenas obtém pedido e templates.

**Participantes:** `QuoteMessageService` é o cliente, `EmailMessageBuilder` é o construtor e `ComposedMessage` é o produto. O serviço depende da construção em etapas, sem montar assunto, texto e HTML por conta própria. Um novo campo no produto pode ser acrescentado à construção sem espalhar essa regra pelo consumidor.

Esta é uma forma simplificada do Builder: não há interface de builder nem Director separado. O encadeamento `ForQuote`, `UsingTemplate` e `Build` expressa as etapas usadas pelo fluxo real.

```mermaid
flowchart LR
    Q[Quote] --> B[EmailMessageBuilder]
    T[EmailTemplate] --> B
    B -->|Build| M[ComposedMessage]
```

Como exemplo complementar, [`QuoteDocumentBuilder`](../../src/FluxoPro.Api/Services/QuoteDocumentBuilder.cs) recebe um `Quote` e constrói `QuoteDocument`, usado por `PdfService.GeneratePdf`. Há uma construção concreta para cada produto; o padrão não exige uma interface de builder quando não existe outra família de construção.

## Adapter — padrão estrutural

**Objetivo e problema:** a coordenação das entregas precisa enviar um evento, mas não precisa conhecer URL, cabeçalhos ou detalhes do cliente HTTP. [`IAutomationService`](../../src/FluxoPro.Api/Infrastructure/Automation/IAutomationService.cs) define `Enabled` e `DispatchAsync`. [`N8nAutomationAdapter.DispatchAsync`](../../src/FluxoPro.Api/Infrastructure/Automation/N8nAutomationAdapter.cs) adapta esse contrato ao webhook do n8n:

```csharp
using var request = new HttpRequestMessage(HttpMethod.Post, configuration["FLUXOPRO_N8N_WEBHOOK_URL"]);
request.Headers.Add("X-Webhook-Key", configuration["FLUXOPRO_N8N_WEBHOOK_KEY"]);
request.Content = JsonContent.Create(new { id = quoteId, eventId = quoteId });
using var response = await clients.CreateClient("webhook").SendAsync(request, cancellationToken);
return response.IsSuccessStatusCode;
```

**Linha relevante:** `clients.CreateClient("webhook").SendAsync` realiza a chamada HTTP; `QuoteDispatchService.SendToAutomation` chama `automation.DispatchAsync(id, cancellationToken)` pelo contrato. **Participantes:** `QuoteDispatchService` é o cliente, `IAutomationService` é a interface esperada, `N8nAutomationAdapter` é o adapter e o webhook n8n é o serviço adaptado. Outra implementação pode ocupar essa fronteira por injeção de dependências, sem alterar a lógica de tentativas; o teste `DispatchServiceAcceptsAlternativeAutomationImplementation` exercita essa substituição localmente.

```mermaid
flowchart LR
    D[QuoteDispatchService] --> I[IAutomationService]
    I --> A[N8nAutomationAdapter]
    A --> H[Webhook n8n]
```

## State — padrão comportamental

**Objetivo e problema:** as ações permitidas dependem do estado atual e da existência do PDF. [`IQuoteState`](../../src/FluxoPro.Api/Models/QuoteStates.cs) declara `CanTransition` e `CanRetry`; `ReceivedState`, `ProcessingState`, `CompletedState`, `FailedState` e `UnknownState` implementam regras distintas. [`QuoteProcessingRepository.ChangeStatus`](../../src/FluxoPro.Api/Infrastructure/QuoteProcessingRepository.cs) seleciona a regra pelo estado persistido:

```csharp
if (!QuoteStates.ForStatus(current.Value.Status).CanTransition(change.NextStatus, current.Value.PdfGenerated))
    return ChangeResult.Conflict;
```

**Linha relevante:** `ForStatus(...).CanTransition(...)` é a chamada polimórfica. **Participantes:** `QuoteProcessingRepository` exerce o papel de contexto ao consultar a regra, `IQuoteState` é a interface, e `ReceivedState`, `ProcessingState`, `CompletedState`, `FailedState` e `UnknownState` são os estados concretos. `ProcessingState` só permite concluir se o PDF já foi gerado; `FailedState` permite reenvio apenas antes do PDF. A implementação seleciona o estado a partir do valor persistido em cada operação, em vez de manter uma referência interna a um estado mutável como em uma estrutura clássica de Context. Acrescentar um estado também exige atualizar `QuoteStates.ForStatus`.

```mermaid
stateDiagram-v2
    state "Em processamento" as Processamento
    state "Concluída" as Concluida
    [*] --> Recebida
    Recebida --> Processamento: iniciar
    Recebida --> Falha: tentativas esgotadas
    Processamento --> Concluida: PDF gerado
    Processamento --> Falha: erro ou tempo esgotado
    Falha --> Recebida: reenvio sem PDF
```

`DispatchResult` e `ExpireStale` fazem duas transições diretamente em SQL: `Recebida → Falha` e `Em processamento → Falha`. As condições do `UPDATE` e o histórico ficam na mesma transação, preservando atomicidade diante de entregas concorrentes. Essas transições são permitidas pelos estados correspondentes e têm testes específicos. O diagrama resume as mudanças de estado; a geração do PDF, isoladamente, não conclui o pedido.
