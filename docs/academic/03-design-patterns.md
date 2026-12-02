# Padrões GoF aplicados

## Builder — criacional

`EmailMessageBuilder` recebe `Quote` e `EmailTemplate`, valida os dados obrigatórios, renderiza campos e constrói uma mensagem com assunto, corpo, texto e HTML. Antes, `InternalEndpoints` renderizava o corpo repetidamente. O teste `BuilderRequiresQuoteAndTemplateAndRendersBothFormats` cobre validação e formatos.

```mermaid
classDiagram
  class EmailMessageBuilder { +ForQuote(Quote) +UsingTemplate(EmailTemplate) +Build() ComposedMessage }
  EmailMessageBuilder --> Quote
  EmailMessageBuilder --> EmailTemplate
  EmailMessageBuilder --> ComposedMessage
```

## Adapter — estrutural

`N8nAutomationAdapter` traduz `DispatchAsync(quoteId)` para POST ao webhook, com `X-Webhook-Key` e corpo `{id,eventId}`. O dispatcher conhece apenas `IAutomationService`. `OpenAiProvider` traduz `AiProviderRequest` para Responses API com saída estruturada e traduz o resultado para `AiProviderResult`. Falhas externas não alteram preços nem estados. `AdapterTests` verifica contratos HTTP com handler simulado; o teste de webhook existente cobre timeout e reentrega do repositório. A chamada real ao n8n e à OpenAI ainda requer validação externa.

```mermaid
classDiagram
  IAutomationService <|.. N8nAutomationAdapter
  IAiProvider <|.. OpenAiProvider
  IAiProvider <|.. SimulatedAiProvider
  WebhookDispatcher --> IAutomationService
  QuoteAnalysisService --> IAiProvider
```

## State — comportamental

`QuoteStates.For` reconstrói comportamento a partir do status persistido. `ReceivedState`, `ProcessingState`, `CompletedState` e `FailedState` decidem transições ou reenvio; `ProcessingState` exige PDF para concluir e `FailedState` só permite reenvio antes do PDF. `QuoteRepository` aplica essas decisões na mesma transação SQLite que registra o histórico. `StatePreservesPdfAndRetryRules` e `StatusTransitionsRequirePdfAndLeaveAnAuditTrail` cobrem as regras.

```mermaid
classDiagram
  IQuoteState <|.. ReceivedState
  IQuoteState <|.. ProcessingState
  IQuoteState <|.. CompletedState
  IQuoteState <|.. FailedState
  QuoteRepository --> IQuoteState
```

## Strategy — comportamental

`SummaryStrategy`, `ClassificationStrategy`, `CommercialStrategy` e `ResponseStrategy` geram instruções específicas, e o serviço escolhe pela finalidade. Todas usam o mesmo provedor. O teste `StrategiesUseSameProviderWithoutSendingPersonalIdentifiers` percorre as quatro estratégias e verifica a exclusão de e-mail e telefone do prompt.

```mermaid
classDiagram
  IQuoteAnalysisStrategy <|.. SummaryStrategy
  IQuoteAnalysisStrategy <|.. ClassificationStrategy
  IQuoteAnalysisStrategy <|.. CommercialStrategy
  IQuoteAnalysisStrategy <|.. ResponseStrategy
  QuoteAnalysisService --> IQuoteAnalysisStrategy
```
