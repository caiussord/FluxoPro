# Arquitetura e integrações

O FluxoPro combina uma API ASP.NET Core, banco SQLite, interface web estática e um workflow n8n. Os endpoints recebem as requisições; serviços aplicam as operações do fluxo; modelos definem os dados e as regras de estado; repositórios e adapters lidam com persistência e comunicação externa.

```mermaid
flowchart LR
    U[Solicitante] --> F[Formulário]
    F --> P[PublicEndpoints]
    P --> S[QuoteSubmissionService]
    S --> R[QuoteRepository]
    S --> C[ServiceCatalogRepository]
    R --> DB[(SQLite)]
    C --> DB
    W[WebhookDispatcher] --> DS[QuoteDispatchService]
    DS --> Q[IQuoteDispatchQueue]
    Q --> PR[QuoteProcessingRepository]
    PR --> DB
    DS --> A[IAutomationService]
    A --> N[N8nAutomationAdapter]
    N --> X[n8n]
    X --> I[InternalEndpoints]
    I --> R
    I --> PR
    X --> E[SMTP]
    T[Equipe] --> ADM[AdminEndpoints]
    ADM --> R
    ADM --> C
```

## Processamento do pedido

[`PublicEndpoints`](../../src/FluxoPro.Api/Endpoints/PublicEndpoints.cs) recebe o formulário e a chave de idempotência. `QuoteSubmissionService` valida os dados e usa o catálogo para calcular a estimativa; `QuoteRepository` grava o valor e o histórico inicial. O dispatcher consulta pedidos devidos, reserva um lease e envia `{ id, eventId }` ao n8n por `N8nAutomationAdapter`. O [workflow](../../automation/fluxopro-workflow.json) usa a API interna para iniciar o processamento, consultar o pedido, gerar PDF, obter as mensagens e registrar conclusão ou falha.

O banco mantém estado, tentativas, prazo de nova entrega, dono e validade do lease. `QuoteProcessingRepository.ChangeStatus` consulta `IQuoteState` nas transições solicitadas pela API. `DispatchResult` e `ExpireStale` usam SQL condicionado para atualizar estado, tentativas e histórico na mesma transação. A condição do `UPDATE` impede que uma resposta tardia do webhook altere um pedido que já entrou em processamento. Depois de cinco tentativas sem início do processamento, o pedido passa a `Falha`.

## Autenticação e comunicação externa

O painel usa cookie administrativo. Quando o ambiente fornece credenciais Google, [`AdminAuthenticationRegistration`](../../src/FluxoPro.Api/Services/Authentication/AdminAuthenticationRegistration.cs) configura OpenID Connect com PKCE, validação de emissor e público, e callback `/signin-google`. `ExternalIdentityAuthorizer` libera somente a combinação cadastrada de `issuer` e `subject`; o endereço de e-mail sozinho não concede acesso. O cookie é `HttpOnly` e exige transporte seguro em produção. A configuração também permite login administrativo por senha. O workflow acessa a API interna com `X-Internal-Key`; a comunicação com seu webhook usa `X-Webhook-Key`. Segredos são configurados fora dos arquivos versionados.

Para habilitar o login federado, o ambiente fornece `Authentication__Google__ClientId`, `Authentication__Google__ClientSecret` e, para cada administrador, `Authentication__Administrators__N__Issuer`, `Subject` e `UserId`. O cliente Google precisa registrar o callback correspondente ao endereço HTTPS da API. Sem essas credenciais, o provedor não é registrado. O script [`start-api.ps1`](../../start-api.ps1) aceita `-HttpsPort 7137` para o painel local, mantendo HTTP para a comunicação com o n8n.

O [compose.yaml](../../compose.yaml) fornece n8n e Mailpit para uso local. O workflow consulta o pedido, solicita o PDF, compõe as mensagens, envia a confirmação com anexo e o aviso à equipe, e atualiza o estado pela API interna. Mailpit recebe mensagens de teste; a entrega por outro servidor SMTP depende da configuração do ambiente. Uma falha depois de um envio SMTP pode causar reenvio, pois o banco e o servidor de e-mail não compartilham uma transação. O contrato HTTP do adapter é testado sem depender da disponibilidade do n8n. A execução local e seus limites estão descritos em [Testes](05-testes.md).

As camadas são separadas por classes e pastas no mesmo projeto ASP.NET Core. A aplicação ainda usa alguns repositórios concretos; a inversão de dependência é aplicada especificamente à fila e à integração de automação. O PDF é composto por QuestPDF, enquanto o estado e o histórico permanecem no SQLite.
