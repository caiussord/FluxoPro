# Clean Code — evidências e lacunas

Referência anterior: `main` antes da branch acadêmica. Referência atual: arquivos nesta branch. Não se atribui a esta evolução melhorias já presentes no código original.

| Critério | Problema observado | Alteração real | Benefício e teste |
|---|---|---|---|
| Nomes | `q`, `r` e `db` em métodos longos de `QuoteRepository.cs` | Novos tipos usam `quote`, `suggestion`, `strategy`, `provider` | Finalidade explícita; `StrategiesUseSameProviderWithoutSendingPersonalIdentifiers` |
| Funções pequenas | `WebhookDispatcher.ExecuteAsync` misturava coordenação e HTTP | HTTP movido para `N8nAutomationAdapter.DispatchAsync` | Dispatcher coordena entrega; testes de webhook existentes |
| Parâmetros | `ChangeStatus(Guid id, string next, string? error, string source)` e `Create(...)` excediam o limite | `ChangeQuoteStatus`, `CreateQuoteCommand`, `QuoteSearch`, `DispatchOutcome` e `HistoryChange` encapsulam operações coesas | Melhoria parcial; limite de dois parâmetros **não atendido em todo o código** |
| Duplicação | Composição de e-mail repetia `Render(t.Corpo, quote)` | `EmailMessageBuilder.Build` renderiza uma vez e produz texto e HTML | `BuilderRequiresQuoteAndTemplateAndRendersBothFormats` |
| Condicionais | Dispatcher verificava URL, segredo, HTTP e resposta | `IAutomationService` encapsula a variação externa | Menos responsabilidades no laço de despacho; testes de webhook existentes |
| Aninhamentos | Composição de mensagens ficava no endpoint interno | Builder concentra construção | Endpoint menor; teste de mensagens existente |
| Comentários | Sem comentários redundantes novos no código | Decisões e limites ficam nos documentos acadêmicos | Revisão manual |
| Formatação | Código anterior concentra diversas instruções em linhas únicas | Novos arquivos usam blocos e nomes explícitos | `dotnet build` e `node --check` |

Exemplo original de `InternalEndpoints.cs`:

```csharp
corpo = Render(t.Corpo, quote),
texto = EmailComposer.Text(quote, Render(t.Corpo, quote), t.Chave == "equipe"),
html = EmailComposer.Html(quote, Render(t.Corpo, quote), t.Chave == "equipe")
```

Depois:

```csharp
template => new EmailMessageBuilder().ForQuote(quote).UsingTemplate(template).Build()
```

Exceções técnicas: delegates de endpoints mínimos e callbacks de middleware seguem assinaturas exigidas pelo ASP.NET Core. `QuoteRepository.Command` e construtores próprios acima de dois parâmetros permanecem como pendência real, sem classificá-los como exceção do framework.
