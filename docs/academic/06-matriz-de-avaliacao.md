# Matriz dos 16 critérios

“Demonstrado” identifica uma evidência verificável no código ou nos testes; a avaliação oficial é binária e cabe ao professor. Esta matriz não atribui nota.

| Critério | Situação | Evidência no projeto |
| --- | --- | --- |
| 1. Nomes significativos de acordo com o domínio do negócio | Demonstrado | `QuoteSubmissionService.Submit`, `QuoteProcessingRepository.LeaseDue` e `RetrySafe`; [Clean Code](01-clean-code.md) |
| 2. Funções simples, pequenas, com responsabilidade única e sem duplicação desnecessária | Demonstrado | Repositórios especializados e `QuoteRepository.SearchParameters`; [código](../../src/FluxoPro.Api/Infrastructure/QuoteRepository.cs) |
| 3. Ausência de aninhamentos excessivos e máximo de dois parâmetros por função | Demonstrado | Os 16 records longos usam propriedades `init`; auditoria sintática Roslyn não identificou assinaturas acima de dois parâmetros nem estruturas de controle aninhadas em `src/` e `tests/`; [análise](01-clean-code.md) |
| 4. Comentários mínimos e formatação consistente | Demonstrado | Comentários pontuais para transições SQL; `git diff --check` e build Release; [testes](05-testes.md) |
| 5. Interfaces e abstrações adequadas | Demonstrado | `IAutomationService` e `IQuoteDispatchQueue` atendem consumidores específicos; [SOLID](02-solid.md) |
| 6. Classes de acordo com o Princípio da Responsabilidade Única | Demonstrado | `QuoteRepository`, `ServiceCatalogRepository`, `EmailTemplateRepository` e `QuoteProcessingRepository` têm tarefas distintas |
| 7. Avaliação de eventuais violações dos princípios SOLID | Demonstrado | Revisão de SRP, OCP, LSP, ISP e DIP, incluindo as dependências concretas dos serviços; [SOLID](02-solid.md) |
| 8. Aplicação correta de dois ou mais princípios, acompanhada de explicações | Demonstrado | SRP nos repositórios e DIP no `QuoteDispatchService`, com trechos e explicação; [SOLID](02-solid.md) |
| 9. Entendimento de quando e como aplicar padrões de projeto | Demonstrado | Builder, Adapter e State atendem problemas distintos; [padrões](03-design-patterns.md) |
| 10. Aplicação e explicação de um padrão criacional | Demonstrado | `EmailMessageBuilder.ForQuote`, `UsingTemplate` e `Build` |
| 11. Aplicação e explicação de um padrão estrutural | Demonstrado | `N8nAutomationAdapter : IAutomationService`; cliente `QuoteDispatchService` |
| 12. Aplicação e explicação de um padrão comportamental | Demonstrado | `IQuoteState` e estados concretos em `QuoteProcessingRepository.ChangeStatus` |
| 13. Extensibilidade e introdução de funcionalidades sem afetar as existentes | Demonstrado no contrato | `DispatchServiceAcceptsAlternativeAutomationImplementation` usa outra implementação de `IAutomationService` sem alterar `QuoteDispatchService`; a aplicação continua com um adapter de produção |
| 14. Padrões de projeto apoiando a arquitetura em camadas | Demonstrado | Builders em serviços, State no modelo e Adapter na infraestrutura; [arquitetura](04-arquitetura-integracoes.md) |
| 15. Padrões de projeto facilitando a integração com APIs de terceiros | Demonstrado | Adapter isola o webhook n8n; `AdapterTests` verifica o contrato HTTP |
| 16. Padrões de projeto apoiando as estratégias e regras do negócio | Demonstrado | State protege conclusão com PDF e reenvio seguro; Builder gera mensagens a partir de pedido e template |

O critério 3 foi verificado sintaticamente; essa conferência não substitui a avaliação da clareza das funções. O critério 13 é demonstrado por uma substituição em teste, sem afirmar que há uma segunda integração implantada. Incluir um novo estado ainda exige atualizar `QuoteStates.ForStatus`. Os limites dos testes externos estão descritos em [Testes](05-testes.md).
