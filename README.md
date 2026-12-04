# FluxoPro — Gestão e Automação de Orçamentos

**Um lugar para receber pedidos, preparar orçamentos e acompanhar cada etapa.**

O FluxoPro reúne o formulário de solicitação, o documento em PDF, as notificações por e-mail e o acompanhamento da equipe em um só fluxo. É um projeto autoral demonstrativo de portfólio, desenvolvido com dados fictícios.

![Dashboard do FluxoPro com indicadores e pedidos demonstrativos](docs/images/01-capa-dashboard.jpg)

*No painel, a equipe vê os pedidos recentes e o andamento de cada solicitação.*

## Como funciona

1. A pessoa descreve o projeto, escolhe o serviço e recebe um protocolo.
2. O sistema registra o pedido, prepara o PDF e aciona a automação de e-mail configurada.
3. A equipe acompanha o status e o histórico no painel, encontra pedidos por busca e ajusta serviços e preços.

## Conheça as telas

### Um pedido claro desde o início

O formulário apresenta os serviços, calcula uma estimativa ilustrativa e orienta o preenchimento.

![Formulário do FluxoPro preenchido com dados fictícios](docs/images/02-formulario.jpg)

Após o envio, a pessoa recebe um protocolo para identificar a solicitação.

![Tela de confirmação com o protocolo de uma solicitação fictícia](docs/images/03-confirmacao.jpg)

### Acompanhamento sem perder o contexto

A equipe pode buscar, filtrar e ordenar os pedidos. Em cada detalhe, consulta as informações e o histórico de alterações.

![Lista de solicitações com opções de busca, filtro e ordenação](docs/images/04-listagem-filtros.jpg)

![Detalhe de uma solicitação demonstrativa e seu histórico](docs/images/05-detalhe-historico.jpg)

### Serviços e valores ajustáveis

Os preços podem ser editados no painel para novos pedidos, preservando o valor registrado nos anteriores.

![Painel de configuração de serviços e preços](docs/images/06-servicos-precos.jpg)

### Documento e comunicação no mesmo fluxo

O PDF apresenta serviço, quantidade e valor ilustrativo. A confirmação por e-mail tem versões HTML e texto, com o documento anexado quando a automação está configurada.

![PDF demonstrativo gerado pela API do FluxoPro](docs/images/07-pdf-orcamento.png)

![Versão HTML de um e-mail demonstrativo entregue ao Mailpit](docs/images/10-email-confirmacao.jpg)

Veja também o [PDF demonstrativo completo](docs/exemplo-orcamento.pdf).

### Automação no n8n

O workflow recebe a solicitação, consulta a API, pede a geração do PDF e encaminha os e-mails de confirmação e aviso à equipe.

![Workflow real do FluxoPro no n8n, da solicitação ao envio de e-mails](docs/images/11-workflow-n8n.png)

## Sobre o projeto

O FluxoPro é uma demonstração autoral para apresentar uma solução de gestão e automação de orçamentos. As capturas mostram a aplicação em funcionamento com dados fictícios; não representam clientes ou resultados comerciais.

**Tecnologias:** ASP.NET Core (.NET 10), SQLite, QuestPDF, JavaScript, n8n e Docker.

### Para explorar a implementação

O código da API está em [src/FluxoPro.Api](src/FluxoPro.Api), os testes em [tests/FluxoPro.Tests](tests/FluxoPro.Tests) e a configuração dos serviços em [compose.yaml](compose.yaml). Use [.env.example](.env.example) como referência para as variáveis de ambiente; mantenha segredos apenas no ambiente local.

Para verificar o projeto localmente:

```bash
dotnet restore FluxoPro.slnx
dotnet build FluxoPro.slnx
dotnet test FluxoPro.slnx
```

## Evolução acadêmica

O projeto demonstra Clean Code, SRP, DIP e os padrões Builder, Adapter e State. O acesso federado usa somente Google para identidades explicitamente autorizadas. A automação usa n8n; as credenciais ficam fora do repositório.

Documentação: [estudo de caso](docs/academic/00-estudo-de-caso.md), [Clean Code](docs/academic/01-clean-code.md), [SOLID](docs/academic/02-solid.md), [padrões de projeto](docs/academic/03-design-patterns.md), [arquitetura e integrações](docs/academic/04-arquitetura-integracoes.md), [testes](docs/academic/05-testes.md), [matriz de avaliação](docs/academic/06-matriz-de-avaliacao.md) e [relatório final](docs/academic/07-relatorio-final.md).

**Autor:** [caiussord](https://github.com/caiussord)
