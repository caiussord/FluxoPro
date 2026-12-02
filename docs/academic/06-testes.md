# Testes e validação

Em 02/12/2026, antes da evolução: `dotnet test FluxoPro.slnx --nologo` aprovou 11/11 testes. Após as mudanças: 20/20 testes aprovados, sem ignorados. `dotnet build` concluiu com zero avisos e zero erros; `node --check src/FluxoPro.Api/wwwroot/admin.js` concluiu sem erros.

Os testes originais verificam validação, idempotência, transições, histórico, PDF, preços históricos, templates, CSV, reserva concorrente e falha do webhook. Os novos verificam vínculo externo por emissor e identificador, acesso administrativo, histórico de IA sem mutação de preço/estado, reutilização de análise, limite diário atômico sob concorrência, timeout simulado com falha registrada, regras State, Builder, quatro Strategies com exclusão de identificadores pessoais do prompt e contratos HTTP simulados dos adaptadores n8n/OpenAI.

Não foram executados testes de login real Microsoft/Google, chamada paga OpenAI ou workflow n8n externo porque faltam credenciais e ambiente configurado. Nenhum resultado externo foi inferido do teste simulado.
