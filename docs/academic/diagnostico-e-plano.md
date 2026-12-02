# Diagnóstico técnico e plano de evolução

## Base verificada

Análise do código na branch `main` antes da evolução. `dotnet test FluxoPro.slnx --nologo`: 11 testes aprovados, 0 falhas, 0 ignorados (02/12/2026). A árvore de trabalho estava limpa. O histórico original foi preservado na branch `main`; a evolução ocorre em `academic/clean-code-design-patterns`.

## Arquitetura e fluxo atual

Há um projeto ASP.NET Core 10 (`FluxoPro.Api`) e um projeto xUnit. `Program.cs` compõe os serviços e mapeia endpoints mínimos. `wwwroot` contém formulário e painel em HTML, CSS e JavaScript. `QuoteRepository` concentra SQLite, migração incremental, consultas, criação, estados, histórico e reserva de entrega. `WebhookDispatcher` envia eventos ao n8n; o workflow usa a API interna para iniciar processamento, gerar PDF, compor mensagens e atualizar status. `PdfService` usa QuestPDF. A persistência inclui `quotes`, `quote_history`, `services` e `email_templates`; preços históricos são gravados no pedido.

O formulário público usa validação de servidor, limite por IP e `Idempotency-Key`. Endpoints internos exigem `X-Internal-Key`. A administração usa uma senha compartilhada configurada no ambiente, cookie `HttpOnly` e cabeçalho em mutações. Não há contas individuais, identidade federada ou autorização por usuário. O PDF administrativo não muda o estado; o PDF do workflow é registrado antes da conclusão. A transição `Falha → Recebida` só é permitida antes de gerar PDF. A reserva SQLite reduz duplicação, mas a entrega SMTP não é exatamente uma vez.

## Pontos de melhoria observados

- `QuoteRepository` tem múltiplas razões para mudar (preços, templates, orçamentos, despacho e estados), contrariando SRP. Vários métodos próprios recebem mais de dois parâmetros (`Create`, `Search`, `ChangeStatus`, `DispatchResult`, `AddHistory`, `Command`).
- `AdminEndpoints.MapAdmin` reúne login, autorização, consultas, exportação CSV e edição. `InternalEndpoints` reúne workflow e composição de mensagens. Há funções grandes, instruções compactadas na mesma linha e aninhamentos. Os nomes em português do domínio são razoavelmente consistentes; `db`, `q` e `r` em métodos amplos perdem significado.
- A aplicação depende diretamente do repositório concreto e do dispatcher HTTP. Há pontos claros para DIP e ISP, sem exigir a divisão imediata em quatro projetos.
- `QuoteStatus.CanTransition` centraliza regras, mas o comportamento de estado ainda está distribuído entre repositório, dispatcher e endpoints. Um padrão State precisa encapsular transições reais, inclusive a exigência de PDF e o reenvio seguro.
- A senha compartilhada impede auditoria por usuário. O cabeçalho administrativo é uma barreira adicional simples; a evolução federada precisa usar middleware oficial, autorização explícita e vínculo por emissor e identificador estável.
- Não há IA. Seu uso deve ficar isolado das decisões comerciais, com simulação local, provedor real opcional, histórico e limites.
- Os 11 testes cobrem fluxo essencial, histórico, reserva, valores, PDF, e-mail e CSV. Faltam cenários de SSO, IA e padrões novos.

## Plano de implementação

1. Preservar os contratos HTTP, esquema SQLite e fluxo n8n; adicionar testes de regressão para cada alteração de estado ou autenticação.
2. Extrair regras de transição e contratos coesos primeiro. Reduzir parâmetros próprios com objetos de operação; manter assinaturas obrigatórias de middleware e bibliotecas documentadas como exceção.
3. Isolar automação por contrato de aplicação e adaptador n8n, mantendo reserva e histórico no banco. Introduzir construção de documento por Builder apenas se simplificar a montagem real do PDF.
4. Acrescentar identidades administrativas vinculadas explicitamente por `(issuer, subject)`, middleware OpenID Connect Microsoft e Google, política de autorização e sessão separada da chave interna. Preservar acesso local demonstrativo onde configurado e documentar sua limitação.
5. Criar análises de IA por Strategy, provedor simulado e adaptador de provedor real. Persistir sugestões e falhas sem alterar pedidos; limitar reprocessamento e uso. Integrar ações de revisão ao painel.
6. Atualizar documentação acadêmica com trechos antes/depois reais do Git, diagramas, matriz de rastreabilidade, configuração e resultados reais de build/testes. Marcar validação externa pendente sem credenciais.

## Restrições de validação

Não há credenciais Microsoft, Google ou de IA no repositório. O funcionamento local e a simulação podem ser testados automaticamente; login federado e provedor real exigem validação operacional com credenciais de teste. Alterações em banco serão aditivas. Nenhum workflow remoto será publicado.
