# Arquitetura após a evolução

O projeto continua em um único assembly ASP.NET Core para evitar migração estrutural sem benefício comprovado. As pastas estabelecem responsabilidades incrementais:

```mermaid
flowchart LR
  UI[Formulário e painel] --> API[Endpoints]
  API --> ORC[Serviços de aplicação]
  ORC --> DB[(SQLite)]
  ORC --> AI[IAiProvider]
  AI --> SIM[Simulated]
  AI --> OPENAI[OpenAI]
  ORC --> AUTO[IAutomationService]
  AUTO --> N8N[n8n]
  API --> OIDC[Microsoft e Google]
```

`Models` contém contratos e estados; `Services` contém PDF, e-mail, validação, identidade e análise; `Infrastructure` contém SQLite e adaptadores externos; `Endpoints` contém HTTP. A direção de dependências ainda não equivale a quatro projetos independentes: `Services` e `Infrastructure` compartilham o assembly, e `QuoteRepository` permanece concreto nos endpoints. Essa é uma limitação arquitetural documentada.

O fluxo público e o n8n mantêm as rotas originais. A migração cria apenas `ai_analyses` e índices; não reescreve pedidos existentes. O histórico de estados continua em `quote_history`. Os resultados de IA ficam separados e não integram o cálculo nem as transições.
