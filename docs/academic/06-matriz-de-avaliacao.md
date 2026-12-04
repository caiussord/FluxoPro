# Matriz de avaliação

Esta matriz aponta evidências verificáveis no código e nos testes, sem presumir que uma integração externa esteja ativa em todo ambiente.

| Requisito | Evidência no FluxoPro | Verificação e limite |
| --- | --- | --- |
| Estudo de caso | [Contexto, usuários e regras](00-estudo-de-caso.md) | Escopo demonstrativo, sem uso comercial alegado |
| Clean Code | `QuoteSearch`, guard clauses, constantes e separação de repositórios; [análise](01-clean-code.md) | Handlers ASP.NET e construtores DI têm exceção documentada ao limite de parâmetros |
| SRP | `QuoteRepository`, `ServiceCatalogRepository`, `EmailTemplateRepository`, `QuoteProcessingRepository` | [Trechos e histórico](02-solid.md) |
| DIP | `WebhookDispatcher` depende de `IQuoteDispatchQueue` e `IAutomationService` | Composição em `Program.cs`; [trecho](02-solid.md) |
| OCP | Outro adapter pode implementar `IAutomationService` sem mudar o dispatcher | Evidência local, sem afirmação de aplicação universal |
| ISP | `IQuoteDispatchQueue` expõe apenas as operações do dispatcher | Evidência local em `QuoteProcessingRepository.cs` |
| Builder | `QuoteDocumentBuilder` e `EmailMessageBuilder` | Documento e mensagens construídos e testados; [detalhes](03-design-patterns.md) |
| Adapter | `N8nAutomationAdapter : IAutomationService` | `AdapterTests` com HTTP controlado; n8n real depende do ambiente |
| State | `IQuoteState` e estados concretos; `ChangeStatus` usa a regra | Testes de transição e SQL automático; [detalhes](03-design-patterns.md) |
| Integração externa | Google OpenID Connect e webhook n8n | Configuração e contrato testados; login e envio reais requerem credenciais |
| Autenticação | Cookie administrativo, Google SSO e autorização por issuer/subject | `IntegrationEvolutionTests`; teste manual de conta autorizada e recusada foi relatado na sessão local |
| Automação | Dispatcher, lease, novas tentativas, PDF e workflow JSON | Testes locais e validação estrutural; e-mail externo não é teste automatizado |
| Relatório final | [Consolidação](07-relatorio-final.md) | Resultados reais e pendências explicitados |

Não há requisito implementado com Microsoft ou IA. A documentação técnica local antiga continua ignorada por decisão anterior; os oito arquivos desta pasta são a exceção versionável necessária para a entrega acadêmica.
