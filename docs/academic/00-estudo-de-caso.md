# Estudo de caso: FluxoPro

## Contexto e problema

Pedidos de orçamento recebidos por canais dispersos podem perder contexto: a equipe precisa recuperar dados, refazer cálculos e descobrir em que etapa está cada atendimento. O FluxoPro propõe centralizar a entrada desses pedidos e automatizar as tarefas repetitivas de registro, geração de documento e comunicação. É uma aplicação demonstrativa de portfólio, com valores ilustrativos e sem resultados comerciais atribuídos a clientes.

## Solução e público-alvo

O sistema atende a equipes que recebem solicitações de serviços digitais, como sites, landing pages e automações. A pessoa solicitante escolhe um serviço, descreve sua necessidade e recebe um protocolo. A equipe consulta os pedidos no painel, acompanha o histórico, baixa o PDF e ajusta preços e modelos de e-mail para novos atendimentos.

O **escopo interno** inclui formulário, API ASP.NET Core, cálculo da estimativa, persistência SQLite, painel administrativo, geração de PDF e controle dos estados do pedido. O **escopo externo** inclui o login federado Google, o webhook n8n e o envio de e-mails por SMTP configurado. O n8n executa o fluxo de comunicação; o Mailpit permite observar mensagens durante testes locais.

## Funcionalidades e regras de negócio

O catálogo fornece o preço unitário no momento do envio. A estimativa é armazenada no pedido, de modo que uma alteração posterior do catálogo não modifique o valor já registrado. Uma chave de idempotência identifica a submissão: repetir a mesma chave e os mesmos dados retorna o pedido existente; reutilizá-la com dados diferentes gera conflito.

Todo pedido começa em `Recebida`. O processamento pode gerar o PDF e concluir o pedido; a conclusão exige que o PDF tenha sido marcado como gerado. Falhas são registradas e podem ser reenviadas antes da geração do PDF. As mudanças aceitas produzem entradas de histórico. O dispatcher usa leases e tentativas limitadas para evitar que instâncias concorrentes processem a mesma entrega ao mesmo tempo.

O painel aceita senha administrativa e, quando configurado, Google OpenID Connect. No login federado, a autorização confere os identificadores `issuer` e `subject` cadastrados, não apenas o endereço de e-mail. A API interna usada pelo n8n exige uma chave própria.

## Objetos e sistemas envolvidos

| Elemento | Papel no fluxo |
| --- | --- |
| [`Quote`](../../src/FluxoPro.Api/Models/QuoteModels.cs) | Dados do pedido, valor estimado e estado atual |
| [`HistoryEntry`](../../src/FluxoPro.Api/Models/QuoteModels.cs) | Rastreabilidade das mudanças de estado |
| [`ServiceItem`](../../src/FluxoPro.Api/Models/QuoteModels.cs) | Nome, preço e disponibilidade do serviço |
| [`EmailTemplate`](../../src/FluxoPro.Api/Models/QuoteModels.cs) | Assunto e corpo editáveis das mensagens |
| [`QuoteDocument`](../../src/FluxoPro.Api/Services/QuoteDocumentBuilder.cs) | Dados preparados para o PDF |
| Google | Identificação federada do administrador |
| n8n e SMTP | Processamento do workflow e envio das mensagens |

O funcionamento de Google e do envio externo depende de credenciais e serviços configurados no ambiente. Os testes automatizados cobrem as regras da aplicação e os contratos locais; os resultados estão em [Testes](05-testes.md).

Código-fonte: [github.com/caiussord/FluxoPro](https://github.com/caiussord/FluxoPro).
