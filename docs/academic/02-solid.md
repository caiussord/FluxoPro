# Princípios SOLID

## SRP

`WebhookDispatcher` passou a coordenar reserva, resultado e falha; `N8nAutomationAdapter` realiza a comunicação HTTP. `AiAnalysisRepository` cuida do histórico de IA, enquanto `QuoteAnalysisService` coordena estratégias e provedor. `QuoteRepository` ainda concentra responsabilidades distintas, portanto SRP está **parcialmente aplicado**.

## OCP e polimorfismo

`IQuoteAnalysisStrategy` permite acrescentar uma finalidade sem modificar o provedor. Quatro estratégias concretas são registradas por DI. `IAiProvider` admite `SimulatedAiProvider` e `OpenAiProvider`; `IAutomationService` admite o adaptador n8n e futuras plataformas. A composição em `Program.cs` precisa registrar implementações adicionais, o que é esperado.

## ISP e DIP

Os consumidores de IA dependem de `IAiProvider` e `IQuoteAnalysisStrategy`; o dispatcher depende de `IAutomationService`. Os contratos são coesos e pequenos. Os endpoints ainda dependem do `QuoteRepository` concreto; DIP e ISP não estão aplicados integralmente à persistência.

## Evidência

`StrategiesUseSameProviderWithoutSendingPersonalIdentifiers`, `SimulatedAnalysisHasHistoryWithoutChangingQuote` e os testes originais do webhook verificam o comportamento. Não se afirma que toda a arquitetura já obedece SOLID.
