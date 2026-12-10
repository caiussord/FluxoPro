# Testes e validação

Os testes automatizados usam xUnit e exercitam a aplicação por chamadas HTTP e por classes de domínio e infraestrutura. Eles verificam comportamento observável, como códigos de resposta, valores persistidos, histórico e conteúdo gerado.

| Área | Cenários cobertos |
| --- | --- |
| Pedidos | Validação, idempotência, preço histórico e busca |
| Contrato HTTP | Ausência da chave de idempotência e binding de rota, corpo e cabeçalho nos endpoints |
| Serialização | `CreateQuote` sem telefone opcional, nomes JSON e requisições HTTP após a conversão dos records |
| Estados | Início, conclusão condicionada ao PDF, falha, reenvio e histórico |
| Concorrência | Lease exclusivo, limite de tentativas, expiração e resposta tardia do webhook |
| Administração | Autorização, edição de serviços e templates, exportação CSV e download de PDF |
| Documentos | PDF, mensagens HTML e texto e construção pelos Builders |
| Integrações | Contrato HTTP do adapter n8n, substituição local de `IAutomationService`, configuração Google OpenID Connect e autorização por `issuer`/`subject` |

`StaleProcessingExpiresOnlyThroughAllowedStateTransition` confirma que apenas o pedido vencido passa a `Falha` e recebe uma entrada de histórico. `DispatchResultCannotChangeQuoteAfterProcessingStarts` confirma que uma resposta atrasada não modifica um pedido já iniciado. Ambos estão em [`FluxoProTests.cs`](../../tests/FluxoPro.Tests/FluxoProTests.cs). [`AdapterTests.cs`](../../tests/FluxoPro.Tests/AdapterTests.cs) substitui a resposta HTTP externa por um handler controlado para conferir payload e cabeçalho.

## Resultado verificado

| Comando | Resultado |
| --- | --- |
| `dotnet restore FluxoPro.slnx` | Restauração concluída |
| `dotnet build FluxoPro.slnx --configuration Release` | Compilação concluída, sem avisos ou erros |
| `dotnet test FluxoPro.slnx --configuration Release` | 22 aprovados, 0 falhas, 0 ignorados |
| `node --check` nos arquivos `app.js` e `admin.js` | Ambos válidos |
| Validação estrutural de `automation/fluxopro-workflow.json` | JSON válido, nós e conexões referenciados corretamente |

A autenticação Google também foi testada com uma conta autorizada e outra sem permissão de acesso ao painel. Na suíte, essa integração usa dados fictícios para verificar a configuração e a regra de autorização; não faz login externo. O teste do adapter não executa o workflow n8n. Em uma execução local anterior, um pedido fictício concluiu o workflow com PDF e duas mensagens no Mailpit, uma com anexo. Isso demonstra o SMTP local, sem comprovar entrega a uma caixa externa. Uma avaliação ponta a ponta dessas integrações depende das credenciais e serviços configurados no ambiente.

O pacote de criptografia recebido pela cadeia do OpenID Connect está fixado na versão corrigida `10.0.16` no projeto da API. O restore e os testes locais terminaram sem o aviso `NU1903` que aparecia com a versão transitiva anterior. Isso não substitui uma auditoria completa de dependências.
