# Arquitetura e integrações

## Fluxo de uma solicitação

```text
Navegador → API pública → QuoteSubmissionService → SQLite
                                  ↓
                           WebhookDispatcher
                                  ↓
                         IAutomationService
                                  ↓
                         N8nAutomationAdapter → n8n
                                                    ↓
                              API interna ← n8n → SMTP/Mailpit ou SMTP configurado
```

`PublicEndpoints` recebe o formulário e a chave de idempotência. `QuoteSubmissionService` valida os dados e o preço; `QuoteRepository` persiste o pedido e o histórico inicial. `WebhookDispatcher` obtém pedidos vencidos pela interface `IQuoteDispatchQueue` e entrega o evento pelo adapter n8n. O workflow versionado em `automation/fluxopro-workflow.json` chama a API interna para iniciar, consultar, gerar PDF, obter mensagens e registrar conclusão ou falha.

## Autenticação e autorização

`AdminAuthenticationRegistration` configura cookie administrativo e, quando há `ClientId` e `ClientSecret`, Google OpenID Connect com PKCE. `ExternalIdentityAuthorizer.Authorize` compara *issuer* e *subject* exatos com a lista local de administradores; e-mail igual não concede acesso. `AdminEndpoints` exige a política `AdminAccess` e cabeçalho adicional em métodos de escrita. `InternalEndpoints` exige a chave `X-Internal-Key` do workflow. Não há provedor Microsoft nem integração de IA.

As credenciais são lidas da configuração/ambiente e não ficam nos arquivos versionados. `.env.example` contém apenas marcadores vazios ou fictícios. A validação automatizada confere opções do Google e a regra de autorização; o login real exige credenciais e conta cadastrada. A sessão local anterior validou uma conta autorizada e outra recusada, mas esse teste manual não é reproduzido pela suíte.

## Concorrência e State

`QuoteProcessingRepository.ChangeStatus` consulta `IQuoteState` antes de aplicar uma atualização condicional. `DispatchResult` e `ExpireStale` preservam transições em SQL porque precisam atualizar estado, tentativas, lease e histórico dentro da mesma transação SQLite. O `WHERE` condiciona `DispatchResult` a `Recebida` e ao dono do lease; `ExpireStale` exige `Em processamento` e tempo vencido. A mudança `Recebida → Falha` é permitida por `ReceivedState`; `Em processamento → Falha` é permitida por `ProcessingState`. Os testes cobrem limite de tentativas, lease exclusivo, expiração, histórico e resposta tardia.

## Integração n8n e e-mail

`N8nAutomationAdapter` envia `{ id, eventId }` ao webhook configurado, com `X-Webhook-Key`, e retorna o sucesso HTTP. `WebhookDispatcher` decide sobre novas tentativas. O workflow utiliza `FLUXOPRO_API_URL` e `FLUXOPRO_INTERNAL_KEY` para chamar a API. `compose.yaml` oferece n8n e Mailpit locais; o servidor SMTP pode ser configurado para um teste controlado fora da suíte. A presença do JSON e dos containers não garante que credenciais, workflow ativado e entrega de e-mail estejam funcionando em outra máquina.

## Camadas e limites externos

| Camada | Exemplos | Dependência externa |
| --- | --- | --- |
| Apresentação | `PublicEndpoints`, `AdminQuoteEndpoints`, `InternalEndpoints` | HTTP/ASP.NET Core |
| Aplicação | `QuoteSubmissionService`, `WorkflowPdfService`, `WebhookDispatcher` | contratos e repositórios |
| Domínio | `QuoteStates`, `QuoteDocumentBuilder` | nenhuma API externa |
| Infraestrutura | `SqliteDatabase`, repositórios, `N8nAutomationAdapter` | SQLite e webhook n8n |

O padrão Adapter termina na fronteira HTTP do n8n; o login Google é configurado pelo middleware OpenID Connect do ASP.NET Core, não por um adapter criado para fins acadêmicos.
