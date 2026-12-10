using System.Globalization;
using Microsoft.Data.Sqlite;
using static FluxoPro.Api.Infrastructure.SqliteDatabase;

namespace FluxoPro.Api.Infrastructure;

public sealed class DatabaseInitializer(SqliteDatabase database, IConfiguration configuration)
{
    public async Task Initialize()
    {
        using var connection = database.OpenConnection();
        await CreateSchema(connection);
        await AddLeaseColumns(connection);
        await CreateIndexes(connection);

        using var transaction = connection.BeginTransaction();
        await SeedServices(transaction);
        await SeedTemplates(transaction);
        await BackfillHistory(transaction);
        transaction.Commit();
    }

    private static async Task CreateSchema(SqliteConnection connection)
    {
        using var command = Command(connection, new SqlStatement { Text = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS quotes (
              id TEXT PRIMARY KEY, name TEXT NOT NULL, email TEXT NOT NULL, phone TEXT,
              service TEXT NOT NULL, description TEXT NOT NULL, quantity INTEGER NOT NULL,
              value TEXT NOT NULL, status TEXT NOT NULL, created TEXT NOT NULL, updated TEXT NOT NULL,
              idem_key TEXT NOT NULL UNIQUE, payload_hash TEXT NOT NULL,
              pdf_generated INTEGER NOT NULL DEFAULT 0, attempts INTEGER NOT NULL DEFAULT 0,
              next_dispatch TEXT, last_error TEXT, lease_owner TEXT, lease_until TEXT
            );
            CREATE TABLE IF NOT EXISTS quote_history (
              id INTEGER PRIMARY KEY AUTOINCREMENT, quote_id TEXT NOT NULL,
              at TEXT NOT NULL, from_status TEXT, to_status TEXT NOT NULL,
              source TEXT NOT NULL, detail TEXT,
              FOREIGN KEY(quote_id) REFERENCES quotes(id)
            );
            CREATE TABLE IF NOT EXISTS services (
              name TEXT PRIMARY KEY, price TEXT NOT NULL, active INTEGER NOT NULL DEFAULT 1
            );
            CREATE TABLE IF NOT EXISTS email_templates (
              key TEXT PRIMARY KEY, subject TEXT NOT NULL, body TEXT NOT NULL
            );
            """ });
        await command.ExecuteNonQueryAsync();
    }

    private static async Task AddLeaseColumns(SqliteConnection connection)
    {
        var columns = await ReadQuoteColumns(connection);
        foreach (var column in new[] { "lease_owner", "lease_until" }.Where(column => !columns.Contains(column)))
        {
            using var command = Command(connection, new SqlStatement { Text = $"ALTER TABLE quotes ADD COLUMN {column} TEXT" });
            await command.ExecuteNonQueryAsync();
        }
    }

    private static async Task<HashSet<string>> ReadQuoteColumns(SqliteConnection connection)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var command = Command(connection, new SqlStatement { Text = "PRAGMA table_info(quotes)" });
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            columns.Add(reader.GetString(1));
        return columns;
    }

    private static async Task CreateIndexes(SqliteConnection connection)
    {
        using var command = Command(connection, new SqlStatement { Text = """
            CREATE INDEX IF NOT EXISTS ix_quotes_dispatch ON quotes(status,next_dispatch,lease_until);
            CREATE INDEX IF NOT EXISTS ix_history_quote ON quote_history(quote_id,id);
            """ });
        await command.ExecuteNonQueryAsync();
    }

    private async Task SeedServices(SqliteTransaction transaction)
    {
        var prices = new (string Name, decimal Price)[]
        {
            ("Site institucional", configuration.GetValue("Prices:Site", 800m)),
            ("Landing page", configuration.GetValue("Prices:LandingPage", 500m)),
            ("Automação simples", configuration.GetValue("Prices:Automation", 350m))
        };
        foreach (var (name, price) in prices)
        {
            using var command = Command(transaction.Connection!, new SqlStatement { Text = "INSERT OR IGNORE INTO services(name,price) VALUES($name,$price)", Transaction = transaction, Parameters = [("$name", name), ("$price", price.ToString(CultureInfo.InvariantCulture))] });
            await command.ExecuteNonQueryAsync();
        }
    }

    private static async Task SeedTemplates(SqliteTransaction transaction)
    {
        foreach (var template in EmailTemplateRepository.DefaultTemplates)
        {
            using var command = Command(transaction.Connection!, new SqlStatement { Text = "INSERT OR IGNORE INTO email_templates(key,subject,body) VALUES($key,$subject,$body)", Transaction = transaction, Parameters = [("$key", template.Chave), ("$subject", template.Assunto), ("$body", template.Corpo)] });
            await command.ExecuteNonQueryAsync();
        }

        await RefreshDefaultTemplate(transaction, new()
        {
            Key = "cliente",
            NewBody = EmailTemplateRepository.DefaultTemplates[0].Corpo,
            OldBody = "Olá, {{nome}}. Recebemos sua solicitação demonstrativa. O PDF está em anexo. Este documento não tem validade comercial."
        });
        await RefreshDefaultTemplate(transaction, new()
        {
            Key = "equipe",
            NewBody = EmailTemplateRepository.DefaultTemplates[1].Corpo,
            OldBody = "Nova solicitação demonstrativa de {{nome}}. Consulte a API para detalhes."
        });
    }

    private static async Task RefreshDefaultTemplate(SqliteTransaction transaction, TemplateMigration migration)
    {
        using var command = Command(transaction.Connection!, new SqlStatement { Text = "UPDATE email_templates SET body=$new WHERE key=$key AND body=$old", Transaction = transaction, Parameters = [("$key", migration.Key), ("$new", migration.NewBody), ("$old", migration.OldBody)] });
        await command.ExecuteNonQueryAsync();
    }

    private static async Task BackfillHistory(SqliteTransaction transaction)
    {
        using var command = Command(transaction.Connection!, new SqlStatement { Text = """
            INSERT INTO quote_history(quote_id,at,from_status,to_status,source,detail)
            SELECT q.id,q.created,NULL,q.status,'migração','Registro anterior ao histórico'
            FROM quotes q
            WHERE NOT EXISTS (SELECT 1 FROM quote_history h WHERE h.quote_id=q.id)
            """, Transaction = transaction });
        await command.ExecuteNonQueryAsync();
    }

    private sealed record TemplateMigration
    {
        public string Key { get; init; } = null!;
        public string NewBody { get; init; } = null!;
        public string OldBody { get; init; } = null!;
    }
}
