# Princípios SOLID

O FluxoPro usa abstrações nas fronteiras em que há uma necessidade concreta de troca ou isolamento. SRP aparece na separação entre o ciclo do serviço hospedado, a coordenação das entregas e os repositórios. DIP, OCP e ISP aparecem nos contratos da automação e da fila. LSP foi revisado quanto à coerência desses contratos, sem tratá-lo como uma garantia geral para todas as classes.

## SRP — responsabilidade única

**Objetivo e problema:** separar motivos de mudança. Preços, modelos de e-mail, consultas de pedidos e processamento evoluem por razões diferentes. `QuoteRepository` concentra a persistência dos pedidos; `ServiceCatalogRepository`, `EmailTemplateRepository` e `QuoteProcessingRepository` cuidam das demais operações.

Trecho de [`QuoteRepository.Search`](../../src/FluxoPro.Api/Infrastructure/QuoteRepository.cs):

```csharp
var total = await CountMatches(connection, normalized);
var items = await ReadPage(connection, normalized);
return new() { Items = items, Total = total, Page = normalized.Page, PageSize = normalized.PageSize };
```

**Linhas relevantes:** as chamadas `CountMatches` e `ReadPage` delimitam a busca. `Search` não edita preços nem modelos de e-mail. Isso permite mudar o catálogo sem misturar a alteração à consulta de solicitações.

## OCP — extensão sem modificar o consumidor

**Objetivo e problema:** permitir outra forma de entrega sem reescrever a coordenação das tentativas. `QuoteDispatchService.SendToAutomation` chama o contrato de automação:

```csharp
var accepted = await automation.DispatchAsync(id, cancellationToken);
```

**Linha relevante:** `automation.DispatchAsync` usa [`IAutomationService`](../../src/FluxoPro.Api/Infrastructure/Automation/IAutomationService.cs). A implementação atual é [`N8nAutomationAdapter`](../../src/FluxoPro.Api/Infrastructure/Automation/N8nAutomationAdapter.cs); o teste `DispatchServiceAcceptsAlternativeAutomationImplementation` substitui esse contrato por uma implementação local sem mudar `QuoteDispatchService`. Uma troca de produção também exigiria alterar o registro em `Program.cs`.

## LSP — substituição coerente

**Objetivo e problema:** uma implementação deve cumprir o contrato esperado pelo consumidor. `IAutomationService` define a disponibilidade da automação e a tentativa de entrega:

```csharp
public interface IAutomationService
{
    bool Enabled { get; }
    Task<bool> DispatchAsync(Guid quoteId, CancellationToken cancellationToken);
}
```

**Linhas relevantes:** `Enabled` e `DispatchAsync` formam o contrato consumido por `QuoteDispatchService`. `N8nAutomationAdapter` devolve um resultado booleano para a entrega. O teste com `RecordingAutomation` mostra que outra implementação pode cumprir a mesma expectativa do consumidor. Isso verifica a substituição nesse contrato específico; a aplicação mantém somente o adapter n8n em produção.

## ISP — interface específica para o consumidor

**Objetivo e problema:** o coordenador de entregas não precisa depender de toda a API de pedidos. [`IQuoteDispatchQueue`](../../src/FluxoPro.Api/Infrastructure/QuoteProcessingRepository.cs) expõe somente as operações usadas por `QuoteDispatchService`:

```csharp
public interface IQuoteDispatchQueue
{
    Task ExpireStale();
    Task<List<Guid>> LeaseDue(string owner, int limit);
    Task DispatchResult(DispatchOutcome outcome);
}
```

**Linhas relevantes:** os três métodos da interface correspondem às operações usadas por `QuoteDispatchService`. A interface não inclui busca, preços, PDF ou edição administrativa. `QuoteProcessingRepository` a implementa e também oferece operações próprias a outros consumidores.

## DIP — dependência de abstrações

**Objetivo e problema:** a coordenação das entregas não deve conhecer os detalhes HTTP do n8n nem a classe concreta da fila. O construtor de [`QuoteDispatchService`](../../src/FluxoPro.Api/Infrastructure/QuoteDispatchService.cs) expressa as duas dependências necessárias:

```csharp
public sealed class QuoteDispatchService(IQuoteDispatchQueue queue, IAutomationService automation)
```

**Linha relevante:** os dois parâmetros são contratos usados pelo fluxo; [`Program.cs`](../../src/FluxoPro.Api/Program.cs) associa as implementações `QuoteProcessingRepository` e `N8nAutomationAdapter` por injeção de dependências. O adapter contém URL, cabeçalho e cliente HTTP. Assim, uma troca de transporte não altera a coordenação das tentativas.

## Dependências concretas avaliadas

`QuoteSubmissionService` usa repositórios de pedidos e catálogo; `QuoteMessageService` usa pedidos e templates. `WorkflowPdfService` recebe `QuotePdfService` para localizar e gerar o documento e `QuoteProcessingRepository` para marcar o PDF. Essas dependências internas são concretas e têm uma implementação de produção. Os testes de integração exercitam seus efeitos. A fronteira variável com o n8n permanece abstraída; criar interfaces para todos os repositórios sem outro consumidor ou implementação acrescentaria contratos sem uma necessidade demonstrada.
