# Relatório da evolução acadêmica

## 1. Introdução e contextualização

O FluxoPro é uma aplicação ASP.NET Core para receber e acompanhar solicitações de orçamento. A evolução buscou aplicar Clean Code, SOLID e padrões GoF, além de incorporar identidade federada e apoio de IA. O código original e seu histórico foram preservados em `main`; o trabalho está em `academic/clean-code-design-patterns`.

## 2. Problema, solução e escopo

A solução original já calculava valores, guardava pedidos em SQLite, gerava PDF e integrava n8n. A senha compartilhada não distinguia administradores; não havia módulo de IA. A evolução mantém formulário público, SQLite, QuestPDF e workflow, acrescentando componentes opcionais. O estudo de caso detalha usuários e objetos de negócio.

## 3. Regras de negócio e arquitetura

O cálculo permanece `preço unitário × quantidade`, gravado no pedido. Concluir requer PDF; reenviar falha exige PDF ainda não gerado. IA não altera preços, aprovações, estados ou envio de mensagens. O projeto segue em um assembly com responsabilidades separadas por pastas e contratos; a persistência ainda contém acoplamentos concretos.

## 4. Clean Code e SOLID

O Builder elimina renderização repetida. O adaptador separa HTTP n8n da coordenação de despacho. As estratégias e provedores aplicam OCP e DIP localmente; State concentra transições. Permanecem funções grandes, construtores e métodos próprios com mais de dois parâmetros e o repositório central com várias responsabilidades. Logo, os critérios de Clean Code e SOLID estão parcialmente atendidos, conforme a matriz.

## 5. Padrões GoF

Builder compõe mensagens; Adapter traduz a comunicação n8n e OpenAI; State governa transição e reenvio; Strategy diferencia quatro análises. Diagramas, justificativas e testes constam em `03-design-patterns.md`.

## 6. Integrações

Microsoft e Google usam middleware OpenID Connect e liberação exata de emissor e assunto. OpenAI é opcional; o provedor simulado permite execução sem custo. O n8n mantém chave interna e fluxo original. Não houve validação operacional com provedores externos por falta de credenciais.

## 7. Testes e resultados

Base: 11/11 testes. Evolução: 20/20 testes. Build sem erros ou avisos e JavaScript sintaticamente válido. Os testes verificam que a análise simulada não altera o pedido, que o limite diário é atômico, que timeout registra falha e que os adaptadores geram os contratos HTTP esperados. A validação externa e critérios parciais constam na matriz, sem presumir aprovação acadêmica final.

## 8. Conclusão

A evolução melhora a separação de integrações e introduz recursos optativos mantendo o fluxo principal. Ainda são necessários refatoração do repositório, limite de dois parâmetros em todo código próprio, testes adicionais de falha/limite e validação real de SSO, OpenAI e n8n antes de declarar todos os critérios concluídos.
