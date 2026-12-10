using FluxoPro.Api.Models;
using static FluxoPro.Api.Infrastructure.SqliteDatabase;

namespace FluxoPro.Api.Infrastructure;

public sealed class EmailTemplateRepository(SqliteDatabase database)
{
    public static readonly EmailTemplate[] DefaultTemplates = [
        new() { Chave = "cliente", Assunto = "Orçamento demonstrativo FluxoPro - {{id}}", Corpo = "Olá, {{nome}}. Obrigado por detalhar seu projeto. A solicitação de {{servico}} foi registrada e está sendo processada." },
        new() { Chave = "equipe", Assunto = "Nova solicitação FluxoPro - {{id}}", Corpo = "O pedido de {{nome}} para {{servico}} está pronto para acompanhamento no painel." }
    ];

    public async Task<List<EmailTemplate>> Templates()
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, new SqlStatement { Text = "SELECT key,subject,body FROM email_templates ORDER BY key" });
        using var reader = await command.ExecuteReaderAsync();
        var templates = new List<EmailTemplate>();
        while (await reader.ReadAsync())
            templates.Add(new() { Chave = reader.GetString(0), Assunto = reader.GetString(1), Corpo = reader.GetString(2) });
        return templates;
    }

    public async Task<bool> UpdateTemplate(string key, TemplateUpdate update)
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, new SqlStatement { Text = "UPDATE email_templates SET subject=$subject,body=$body WHERE key=$key", Parameters = [("$key", key), ("$subject", update.Assunto), ("$body", update.Corpo)] });
        return await command.ExecuteNonQueryAsync() > 0;
    }
}
