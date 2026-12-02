# Estudo de caso — FluxoPro

## Contexto e problema

O FluxoPro recebe solicitações comerciais por formulário, calcula um valor ilustrativo, registra o pedido e aciona um workflow n8n para gerar PDF e enviar mensagens. A equipe consulta pedidos, histórico, serviços, preços e templates no painel. Antes desta evolução, a administração usava uma senha compartilhada e não havia apoio de IA.

## Solução e escopo

O escopo interno compreende validação, cálculo determinístico, persistência SQLite, histórico, painel, PDF QuestPDF e reserva de despacho. O escopo externo compreende n8n, provedores de identidade Microsoft e Google e OpenAI opcional. O formulário público permanece anônimo. O n8n conserva a chave interna própria.

Os usuários são solicitantes e administradores autorizados. A solicitação, o serviço, o preço unitário, o template, a identidade administrativa e a análise de IA são os principais objetos de negócio. Um pedido novo congela o valor estimado. Conclusão requer PDF do workflow; reenvio de falha só é permitido antes desse PDF. A IA produz sugestões para revisão humana, sem alterar preço, estado ou mensagens enviadas.

## Resultado observado

A evolução adicionou autorização federada por `(issuer, subject)`, análise de IA simulada ou via OpenAI, histórico das análises, estratégias por finalidade e separação da chamada n8n. Microsoft, Google e OpenAI ainda dependem de credenciais externas para validação real. Consulte o [diagnóstico](diagnostico-e-plano.md) e a [matriz](08-matriz-de-avaliacao.md).
