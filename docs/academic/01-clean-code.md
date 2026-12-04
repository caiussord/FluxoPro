# Clean Code: evidências e decisões

## Nomes e responsabilidades

Os métodos nomeiam ações do domínio: `QuoteSubmissionService.Submit`, `QuoteProcessingRepository.ExpireStale`, `QuoteProcessingRepository.LeaseDue` e `QuoteHistoryWriter.Add`. Endpoints, serviços, repositórios e renderização têm arquivos próprios. A classe `QuoteRepository` antiga acumulava catálogo, modelos de e-mail, criação, busca, estados e despacho; a versão atual delega essas operações a repositórios específicos. Exemplo real do histórico:

```text
git show df67665:src/FluxoPro.Api/Infrastructure/QuoteRepository.cs
  public async Task<Dictionary<string, decimal>> ActivePrices()
  public async Task<List<EmailTemplate>> Templates()
  public async Task DispatchResult(Guid id, string owner, bool success, string? error)

Código atual:
  ServiceCatalogRepository.ActivePrices()
  EmailTemplateRepository.Templates()
  QuoteProcessingRepository.DispatchResult(DispatchOutcome outcome)
```

## Funções e parâmetros

Os métodos autorais de processamento recebem um objeto de domínio quando os campos formam uma operação: `ChangeStatus(ChangeQuoteStatus change)` e `DispatchResult(DispatchOutcome outcome)`. `SelectDueIds(transaction, limit)` e `ExpireOne(transaction, id)` mantêm até dois parâmetros. `QuoteRepository.Search(QuoteSearch query)` evita cinco argumentos soltos.

Os handlers de `AdminAuthenticationEndpoints`, `AdminCatalogEndpoints`, `AdminQuoteEndpoints`, `PublicEndpoints` e `InternalEndpoints` são callbacks do ASP.NET Core. Em alguns, os três parâmetros representam dados diferentes fornecidos pelo framework: segmento de rota, corpo ou query e serviço por injeção. Exemplo real: `MapPut("/services/{name}", async (string name, PriceUpdate input, ServiceCatalogRepository catalog) => ...)`. Agrupá-los em uma classe artificial esconderia o contrato de binding. O construtor de `WebhookDispatcher` recebe fila, automação e logger para injeção de dependências; nenhum desses objetos é apenas um parâmetro de conveniência. Records como `Quote` e `HistoryEntry` representam dados persistidos e também não são funções procedurais.

## Condições e aninhamento

`ExternalIdentityAuthorizer.Authorize` retorna cedo sem issuer/subject e quando a identidade não está autorizada. O diagnóstico opcional foi extraído para `LogDeniedIdentity`, com guard clauses para configuração e ambiente. `QuoteProcessingRepository.ExpireStale` seleciona IDs, chama `ExpireOne` e registra histórico somente após atualização bem-sucedida; `LeaseDue` separa a seleção da atribuição do lease. `DatabaseInitializer.AddLeaseColumns` consulta as colunas existentes antes de adicionar apenas as ausentes.

```csharp
if (!configuration.GetValue<bool>("Authentication:Diagnostics:LogDeniedIdentity")) return;
if (!string.Equals(configuration["ASPNETCORE_ENVIRONMENT"], "Development", StringComparison.OrdinalIgnoreCase)) return;
```

Trecho: `src/FluxoPro.Api/Services/Authentication/ExternalIdentityAuthorizer.cs`, classe `ExternalIdentityAuthorizer`, método `LogDeniedIdentity`.

## Constantes, duplicação e formatação

`QuoteProcessingRepository` nomeia o limite de tentativas, o comprimento máximo do erro, a duração do lease, o intervalo de reenvio e o tempo de expiração. `WebhookDispatcher` nomeia o tamanho do lote e o intervalo de consulta. Os valores são os mesmos anteriores. `QuoteRepository.SearchParameters` fornece os mesmos parâmetros de filtro a `CountMatches` e `ReadPage`, mantendo a ordenação SQL restrita às opções conhecidas. `dotnet build` em Release e `git diff --check` verificam compilação e espaços; os resultados finais constam em [testes](05-testes.md).

## Limites desta revisão

O critério de dois parâmetros foi aplicado a funções de processamento selecionadas, sem alterar assinaturas impostas pelo ASP.NET Core, construtores de DI ou records de dados. Não há afirmação de que toda função do framework ou toda chamada de biblioteca siga esse limite.
