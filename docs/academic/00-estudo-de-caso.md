# Estudo de caso: FluxoPro

## Problema e solução

Receber pedidos de orçamento por mensagens soltas dificulta identificar o pedido, calcular uma estimativa consistente e acompanhar seu andamento. O FluxoPro é uma aplicação demonstrativa que reúne formulário público, catálogo de serviços, persistência SQLite, painel administrativo, PDF e notificações automatizadas pelo n8n. Os preços e documentos são ilustrativos; não constituem proposta comercial.

## Escopo e usuários

- **Solicitante:** consulta os serviços, informa seus dados e recebe um protocolo após o envio.
- **Equipe:** autentica-se no painel, consulta pedidos e histórico, altera preços e modelos de e-mail e baixa PDFs.
- **Workflow n8n:** recebe o webhook, usa a API interna para iniciar e concluir o processamento, obtém PDF e mensagens e envia e-mails quando configurado.

O login administrativo oferece senha local e, quando configurado, Google OpenID Connect para identidades cadastradas por *issuer* e *subject*. Microsoft e IA não fazem parte do produto.

## Regras de negócio observáveis

1. O catálogo fornece o preço unitário. O valor estimado é calculado no envio e armazenado com o pedido; alterações futuras do catálogo não recalculam pedidos anteriores (`QuoteSubmissionService.Submit`, `QuoteRepository.InsertQuote`).
2. A chave de idempotência evita criar dois pedidos iguais e recusa o reuso com payload diferente (`QuoteRepository.FindExisting`).
3. O estado começa em `Recebida`. A conclusão exige processamento e PDF gerado; uma falha só pode ser reenviada com segurança antes do PDF (`QuoteStates`, `QuoteProcessingRepository`).
4. Cada mudança aceita de estado tem histórico; o dispatcher usa lease, limite de tentativas e expiração para lidar com falhas do webhook (`QuoteProcessingRepository`, `QuoteHistoryWriter`).
5. O administrador autenticado pode consultar e editar o catálogo e os modelos; chamadas do workflow exigem a chave interna (`AdminEndpoints`, `InternalEndpoints`).

## Objetos principais

| Objeto | Responsabilidade | Código |
| --- | --- | --- |
| `Quote` | Pedido, valor histórico e estado | `src/FluxoPro.Api/Models/QuoteModels.cs` |
| `HistoryEntry` | Registro auditável das mudanças | `src/FluxoPro.Api/Models/QuoteModels.cs` |
| `ServiceItem` | Serviço, preço e disponibilidade | `src/FluxoPro.Api/Models/QuoteModels.cs` |
| `EmailTemplate` | Assunto e corpo editáveis | `src/FluxoPro.Api/Models/QuoteModels.cs` |
| `QuoteDocument` | Dados imutáveis usados pelo PDF | `src/FluxoPro.Api/Services/QuoteDocumentBuilder.cs` |

## Limites

O repositório contém o workflow n8n em `automation/fluxopro-workflow.json`, mas não contém credenciais, banco local ou garantia de entrega de e-mail sem a infraestrutura configurada. Os testes automatizados cobrem regras da aplicação e contratos locais; a autenticação real Google e o envio externo dependem de serviços e credenciais locais.
