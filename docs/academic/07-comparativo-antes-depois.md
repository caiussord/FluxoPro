# Comparativo antes e depois

Os trechos anteriores abaixo constam da branch `main`; os posteriores constam da branch acadêmica. Use `git show main:CAMINHO` para reproduzir o original.

## Comunicação n8n

Antes, `WebhookDispatcher` construía `HttpRequestMessage`, adicionava `X-Webhook-Key`, serializava o evento e chamava `HttpClient`. Depois, chama `automation.DispatchAsync(id, stop)`, implementado por `N8nAutomationAdapter`. O comportamento de reserva e tentativas permaneceu no dispatcher. Aplicação: SRP, DIP e Adapter. Teste relacionado: `WebhookTimeoutCanRetryAndAcceptedWebhookMustStartProcessing`.

## Estados

Antes, `QuoteStatus.CanTransition` usava um único switch de pares `(current,next)`. Depois, usa `QuoteStates.For(current).CanTransition(next,pdfGenerated)`; `RetrySafe` consulta `CanRetry`. Aplicação: State com comportamento de transição e reenvio. Testes: `StatePreservesPdfAndRetryRules`, `StatusTransitionsRequirePdfAndLeaveAnAuditTrail`.

## Mensagens

Antes, `InternalEndpoints` chamava `Render(t.Corpo,quote)` para `corpo`, `texto` e `html`. Depois, `EmailMessageBuilder` renderiza uma vez, valida quote/template e monta os formatos. Aplicação: Builder e redução de duplicação. Teste: `BuilderRequiresQuoteAndTemplateAndRendersBothFormats`.

## Administração

Antes, a identidade criada após senha compartilhada tinha apenas nome e `RequireAuthorization()` aceitava qualquer cookie autenticado. Depois, a política `AdminAccess` exige papel `Admin`; a validação federada exige `(issuer,subject)` liberado. Aplicação: autorização explícita. Testes: `ExternalIdentityRequiresExactIssuerAndSubject` e testes administrativos existentes. Validação real dos provedores continua pendente.
