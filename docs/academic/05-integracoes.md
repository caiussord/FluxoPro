# Integrações e segurança

## Microsoft e Google

O middleware OpenID Connect do ASP.NET Core usa Authorization Code com PKCE, validação de token e cookies de correlação/nonce. O FluxoPro só cria sessão administrativa quando `(issuer, subject)` coincide exatamente com `Authentication:Administrators`. E-mail não vincula contas. A política `AdminAccess` exige papel `Admin`, atribuído apenas após liberação. O cookie é `HttpOnly`; em produção é `Secure`. A chave `X-Internal-Key` do n8n não participa do login. O login por senha compartilhada permanece como modo local demonstrativo quando `FLUXOPRO_ADMIN_PASSWORD` está configurada.

Configuração: `Authentication__Google__ClientId`, `ClientSecret`; `Authentication__Microsoft__ClientId`, `ClientSecret`, `TenantId`; `Authentication__Administrators__0__Issuer`, `Subject` e `UserId` interno. Registre callbacks HTTPS `/signin-google` e `/signin-microsoft` nos provedores. Os valores de emissor e assunto precisam ser obtidos de uma identidade de teste validada; nunca autorize somente pelo e-mail. Sem credenciais, botões federados ficam ocultos. Login federado real está pendente de teste com contas autorizadas.

## Inteligência artificial

`AI__Enabled=false` mantém o fluxo principal independente. `AI__Provider=Simulated` permite demonstração gratuita; `OpenAI` usa a Responses API com `text.format` JSON Schema, `store=false`, timeout, cancelamento, limite de tokens e chave apenas no servidor. Configure `AI__ApiKey`, `AI__Model`, `AI__TimeoutSeconds`, `AI__MaxOutputTokens` e `AI__DailyLimit`. Nome, e-mail e telefone não são montados no prompt. A descrição do cliente é explicitamente tratada como dado não confiável. Resultados são sugestões editáveis no navegador, nunca enviados automaticamente. A tabela `ai_analyses` guarda tipo, resultado, provedor, modelo, estado, data e solicitante da análise. Falhas são registradas sem detalhes externos sensíveis. Uma solicitação repetida para o mesmo conteúdo não dispara outra chamada. O provedor real ainda não foi testado com chave externa.

## n8n

`N8nAutomationAdapter` encapsula POST, cabeçalho de autenticação e contrato do webhook. O dispatcher conserva reserva SQLite, cinco tentativas, prazo e histórico. O workflow versionado não foi alterado. Uma resposta SMTP perdida ainda pode duplicar e-mail; essa limitação original persiste.

Referências técnicas: [ASP.NET Core OIDC](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-oidc-web-authentication?view=aspnetcore-10.0), [Google no ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/social/google-logins?view=aspnetcore-10.0), [OpenAI Responses API](https://developers.openai.com/api/reference/resources/responses/methods/create).
