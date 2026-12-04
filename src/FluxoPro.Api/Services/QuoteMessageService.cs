using FluxoPro.Api.Infrastructure;

namespace FluxoPro.Api.Services;

public sealed class QuoteMessageService(QuoteRepository quotes, EmailTemplateRepository templates)
{
    public async Task<Dictionary<string, ComposedMessage>?> Compose(Guid id)
    {
        var quote = await quotes.Get(id);
        if (quote is null) return null;

        var availableTemplates = await templates.Templates();
        return availableTemplates.ToDictionary(template => template.Chave,
            template => new EmailMessageBuilder().ForQuote(quote).UsingTemplate(template).Build());
    }
}
