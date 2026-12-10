using FluxoPro.Api.Models;

namespace FluxoPro.Api.Services;

public sealed record ComposedMessage
{
    public string Assunto { get; init; } = null!;
    public string Corpo { get; init; } = null!;
    public string Texto { get; init; } = null!;
    public string Html { get; init; } = null!;
}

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
        var content = new EmailContent { Quote = _quote, Message = body, ForTeam = forTeam };
        return new ComposedMessage
        {
            Assunto = subject,
            Corpo = body,
            Texto = EmailComposer.ComposeText(content),
            Html = EmailComposer.ComposeHtml(content)
        };
    }

    private static string Render(string text, Quote quote) => text.Replace("{{id}}", quote.Id.ToString())
        .Replace("{{nome}}", quote.Nome).Replace("{{servico}}", quote.Servico);
}
