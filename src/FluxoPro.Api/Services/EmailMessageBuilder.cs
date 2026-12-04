using FluxoPro.Api.Models;

namespace FluxoPro.Api.Services;

public sealed record ComposedMessage(string Assunto, string Corpo, string Texto, string Html);

public sealed class EmailMessageBuilder
{
    private Quote? _quote;
    private EmailTemplate? _template;

    public EmailMessageBuilder ForQuote(Quote quote)
    {
        _quote = quote;
        return this;
    }

    public EmailMessageBuilder UsingTemplate(EmailTemplate template)
    {
        _template = template;
        return this;
    }

    public ComposedMessage Build()
    {
        if (_quote is null || _template is null)
            throw new InvalidOperationException("Solicitação e modelo são obrigatórios.");
        var subject = Render(_template.Assunto, _quote);
        var body = Render(_template.Corpo, _quote);
        var forTeam = _template.Chave == "equipe";
        var content = new EmailContent(_quote, body, forTeam);
        return new ComposedMessage(subject, body, EmailComposer.ComposeText(content),
            EmailComposer.ComposeHtml(content));
    }

    private static string Render(string text, Quote quote) => text.Replace("{{id}}", quote.Id.ToString())
        .Replace("{{nome}}", quote.Nome).Replace("{{servico}}", quote.Servico);
}
