# SOLID no FluxoPro

## SRP — Princípio da Responsabilidade Única

**Objetivo:** uma classe deve ter um motivo principal para mudar. `QuoteRepository` cuida de criação, consulta e listagem de pedidos; `ServiceCatalogRepository` cuida dos preços; `EmailTemplateRepository` cuida dos modelos; `QuoteProcessingRepository` cuida das transições e do despacho. A separação evita que uma alteração de template exija mexer na busca de pedidos.

Trecho real de `src/FluxoPro.Api/Infrastructure/QuoteRepository.cs`, classe `QuoteRepository`, método `Search`:

```csharp
var total = await CountMatches(connection, normalized);
var items = await ReadPage(connection, normalized);
return new(items, total, normalized.Page, normalized.PageSize);
```

Antes, `git show df67665:src/FluxoPro.Api/Infrastructure/QuoteRepository.cs` mostra `ActivePrices`, `Templates`, `ChangeStatus`, `LeaseDue` e `DispatchResult` na mesma classe. A versão atual distribui as responsabilidades sem mudar o banco ou a API pública.

## DIP — Princípio da Inversão de Dependência

**Objetivo:** o dispatcher depende de contratos para a fila e a automação, permitindo que o transporte n8n seja trocado ou simulado sem mudar sua lógica. Trecho real de `src/FluxoPro.Api/Infrastructure/WebhookDispatcher.cs`, classe `WebhookDispatcher`, construtor primário:

```csharp
public sealed class WebhookDispatcher(
    IQuoteDispatchQueue queue,
    IAutomationService automation,
    ILogger<WebhookDispatcher> logger) : BackgroundService
```

As interfaces são `IQuoteDispatchQueue` em `QuoteProcessingRepository.cs` e `IAutomationService` em `Infrastructure/Automation/IAutomationService.cs`. As implementações são `QuoteProcessingRepository` e `N8nAutomationAdapter`; o vínculo fica na composição em `Program.cs`:

```csharp
builder.Services.AddSingleton<IQuoteDispatchQueue>(provider => provider.GetRequiredService<QuoteProcessingRepository>());
builder.Services.AddSingleton<IAutomationService, N8nAutomationAdapter>();
```

Antes, `git show df67665:src/FluxoPro.Api/Infrastructure/WebhookDispatcher.cs` mostra o construtor recebendo `QuoteRepository`, `IHttpClientFactory` e `IConfiguration`, com a chamada HTTP dentro do dispatcher. A extração do adapter isola esse detalhe externo.

## OCP e ISP como propriedades locais

**OCP — aberto a extensão, fechado a modificação. Objetivo:** acrescentar outra forma de automação sem editar a lógica de despacho. A classe `WebhookDispatcher` usa `IAutomationService.DispatchAsync`; outra implementação do contrato pode ser registrada na composição sem mudar o loop. Trecho real de `src/FluxoPro.Api/Infrastructure/WebhookDispatcher.cs`, classe `WebhookDispatcher`, método `DispatchOne`:

```csharp
var accepted = await automation.DispatchAsync(id, cancellationToken);
```

**ISP — segregação de interfaces. Objetivo:** cada consumidor depende apenas das operações que utiliza. `IQuoteDispatchQueue` expõe só `ExpireStale`, `LeaseDue` e `DispatchResult`, as operações necessárias ao dispatcher. Ele não recebe toda a API de consulta, catálogo ou edição. Trecho real de `src/FluxoPro.Api/Infrastructure/QuoteProcessingRepository.cs`, interface `IQuoteDispatchQueue`, usada por `WebhookDispatcher.DispatchBatch` e `DispatchOne`:

```csharp
public interface IQuoteDispatchQueue
{
    Task ExpireStale();
    Task<List<Guid>> LeaseDue(string owner, int limit);
    Task DispatchResult(DispatchOutcome outcome);
}
```

Essas evidências são pontuais; não afirmam que todas as classes do sistema implementam integralmente OCP ou ISP. LSP não foi usado como evidência independente nesta avaliação.

## Revisão das dependências concretas

`QuoteSubmissionService` depende dos repositórios de pedidos e catálogo, `QuoteMessageService` dos repositórios de pedidos e templates, e `WorkflowPdfService` dos repositórios de pedidos e processamento mais `PdfService`. Cada colaboração corresponde a uma operação real e já é exercitada pelos testes de integração. Não foi criada uma interface para cada classe concreta: há uma única implementação de cada uma e nenhum benefício comprovado de troca nesses três fluxos. O DIP demonstrado no dispatcher cobre a fronteira externa variável.
