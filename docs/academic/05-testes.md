# Testes e resultados

## Execução inicial desta revisão

Na branch de trabalho, antes das correções finais, foram executados:

| Comando | Resultado observado |
| --- | --- |
| `dotnet restore FluxoPro.slnx` | Ambos os projetos restaurados |
| `dotnet build FluxoPro.slnx --configuration Release` | Sucesso, 0 avisos e 0 erros |
| `dotnet test FluxoPro.slnx --configuration Release` | 18 aprovados, 0 falhas, 0 ignorados |
| `node --check src/FluxoPro.Api/wwwroot/app.js` | Sucesso |
| `node --check src/FluxoPro.Api/wwwroot/admin.js` | Sucesso |

## Cenários automatizados

`FluxoProTests` exercita validação e idempotência, status e histórico, PDF, preço histórico, edição administrativa, templates, CSV, tentativas de webhook, lease concorrente e migração de banco. `IntegrationEvolutionTests` verifica o State, Builder, opções OpenID Connect do Google e autorização por *issuer*/*subject*. `AdapterTests` verifica o contrato HTTP enviado ao n8n com um handler controlado.

Foram adicionados nesta revisão:

- `StaleProcessingExpiresOnlyThroughAllowedStateTransition`: um pedido vencido passa de `Em processamento` para `Falha`, um pedido recente permanece em processamento, o histórico é escrito uma vez e nova varredura não duplica o registro.
- `DispatchResultCannotChangeQuoteAfterProcessingStarts`: uma resposta atrasada do webhook não altera o pedido que já entrou em processamento nem acrescenta histórico indevido.

## Execução final

Após as edições, foram executados novamente `dotnet restore FluxoPro.slnx`, `dotnet build FluxoPro.slnx --configuration Release` e `dotnet test FluxoPro.slnx --configuration Release`. Resultado: restauração atualizada, compilação com **0 avisos e 0 erros** e **20 testes aprovados, 0 falhas, 0 ignorados**. Os dois comandos `node --check` passaram e `git diff --check` não apontou erros de espaços.

O arquivo `automation/fluxopro-workflow.json` foi analisado pelo Node.js: JSON válido, nove nós esperados e todas as referências entre conexões apontando para nós existentes. `docker compose ps` mostrou os containers n8n e Mailpit ativos; `GET /healthz` do n8n e `GET /api/v1/info` do Mailpit responderam HTTP 200. Essa verificação não executou o workflow nem enviou mensagens.

## Limites dos testes

O teste do adapter simula a resposta HTTP e não chama um n8n real. A suíte não usa credenciais Google reais nem envia e-mail para Gmail. O teste de configuração Google verifica PKCE e opções de validação; a autorização é testada com identidades fictícias. O workflow n8n e o SMTP devem ser verificados separadamente no ambiente local antes de alegar entrega de e-mail ponta a ponta.
