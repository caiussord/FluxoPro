# Testes e validação

Em 02/12/2026, antes da evolução: `dotnet test FluxoPro.slnx --nologo` aprovou 11/11 testes. Após as mudanças: 16/16 testes aprovados, sem ignorados. `dotnet build` concluiu com zero avisos e zero erros; `node --check src/FluxoPro.Api/wwwroot/admin.js` concluiu sem erros.

Os testes originais verificam validação, idempotência, transições, histórico, PDF, preços históricos, templates, CSV, reserva concorrente e falha do webhook. Os novos verificam vínculo externo por emissor e identificador, acesso administrativo, histórico de IA sem mutação de preço/estado, reutilização de análise e limite diário, regras State, Builder e quatro Strategies com exclusão de identificadores pessoais do prompt.

Não foram executados testes de login real Microsoft/Google, chamada paga OpenAI ou workflow n8n externo porque faltam credenciais e ambiente configurado. O teste do adaptador n8n com servidor HTTP simulado, testes de timeout da IA e limites de uso ainda são pendências. Nenhum resultado externo foi inferido do teste simulado.
