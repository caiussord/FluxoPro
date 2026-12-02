# Matriz de avaliação

| Critério | Implementação | Arquivo | Evidência | Teste | Situação |
|---|---|---|---|---|---|
| Nomes significativos | Nomes de domínio em novos componentes | `Services/ArtificialIntelligence/*` | `QuoteAnalysisService`, `AiSuggestion` | Estratégias | Parcial |
| Funções pequenas | HTTP n8n extraído | `Infrastructure/Automation/N8nAutomationAdapter.cs` | `DispatchAsync` | Webhook original | Parcial |
| Máximo de dois parâmetros | Commands de criação, busca, estado e despacho | `Infrastructure/QuoteRepository.cs` | Assinaturas `Create`, `Search`, `ChangeStatus`, `DispatchResult` | Fluxo original | Parcial: helper e construtores excedem |
| Duplicação | Renderização única | `Services/EmailMessageBuilder.cs` | `Build` | Builder | Atendido no fluxo de e-mail |
| Condicionais | Estado polimórfico | `Models/QuoteStates.cs` | `CanTransition` | State | Parcial |
| Aninhamentos | Composição extraída de endpoint | `Endpoints/InternalEndpoints.cs` | `ToDictionary` | E-mail original | Parcial |
| Comentários | Decisões documentadas fora do código | `docs/academic/*` | Diagnóstico | Revisão | Parcial |
| Formatação | Novos arquivos consistentes | `Services/ArtificialIntelligence/*` | Build | Build | Parcial |
| SOLID | SRP, OCP, DIP pontuais | `Infrastructure/Automation/*` | Contratos e adaptadores | Webhook, IA | Parcial |
| Interfaces | IA, estratégia, automação, estado | `Services/ArtificialIntelligence/*` | `IAiProvider` etc. | Estratégias, State | Atendido |
| Abstrações | Provedores intercambiáveis | `Program.cs` | DI | Estratégias | Atendido |
| Responsabilidade única | Dispatcher/HTTP separados | `Infrastructure/WebhookDispatcher.cs` | Adapter | Webhook original | Parcial |
| Padrão criacional | Builder de mensagem | `Services/EmailMessageBuilder.cs` | `Build` | Builder | Atendido |
| Padrão estrutural | Adaptador n8n/OpenAI | `Infrastructure/Automation/*` | HTTP encapsulado | `AdapterTests` | Parcial: externo pendente |
| Padrão comportamental | State e Strategy | `Models/QuoteStates.cs` | Delegação | State, Strategies | Atendido |
| Polimorfismo | Estratégias e provedor | `Services/ArtificialIntelligence/*` | Interfaces | Strategies | Atendido |
| Código adaptável | Novo provedor via DI | `Program.cs` | Contratos | IA simulada | Parcial |
| Arquitetura em camadas | Responsabilidades por pastas | `src/FluxoPro.Api/*` | Diagrama | Build | Parcial |
| Integração com terceiros | OIDC, OpenAI, n8n | `Program.cs`, `Infrastructure/*` | Configuração | Simulados | Pendente de validação real |
