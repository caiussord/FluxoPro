using FluxoPro.Api.Services.ArtificialIntelligence;
using Microsoft.Data.Sqlite;

namespace FluxoPro.Api.Infrastructure;

public sealed class AiAnalysisRepository(IConfiguration configuration)
{
    private readonly string _path = Path.GetFullPath(configuration["FLUXOPRO_DB_PATH"] ??
        Path.Combine(AppContext.BaseDirectory, "data", "fluxopro.db"));

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _path, DefaultTimeout = 10 }.ToString());
        connection.Open();
        return connection;
    }

    public async Task Initialize()
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS ai_analyses (
                id TEXT PRIMARY KEY, quote_id TEXT NOT NULL, kind TEXT NOT NULL,
                input_hash TEXT NOT NULL, result TEXT NOT NULL DEFAULT '',
                provider TEXT NOT NULL DEFAULT '', model TEXT NOT NULL DEFAULT '',
                created TEXT NOT NULL, status TEXT NOT NULL, requested_by TEXT NOT NULL,
                FOREIGN KEY(quote_id) REFERENCES quotes(id)
            );
            CREATE INDEX IF NOT EXISTS ix_ai_quote ON ai_analyses(quote_id, created DESC);
            CREATE INDEX IF NOT EXISTS ix_ai_created ON ai_analyses(created);
            CREATE UNIQUE INDEX IF NOT EXISTS ux_ai_active_request
                ON ai_analyses(quote_id, kind, input_hash) WHERE status IN ('processing','completed');
            """;
        await command.ExecuteNonQueryAsync();
    }

    public async Task<int> CountToday()
    {
        using var db = Open(); using var command = db.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM ai_analyses WHERE created >= $today";
        command.Parameters.AddWithValue("$today", DateTimeOffset.UtcNow.Date.ToString("yyyy-MM-dd"));
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task<bool> Reserve(AiSuggestion suggestion, string hash)
    {
        using var db = Open(); using var command = db.CreateCommand();
        command.CommandText = """
            INSERT OR IGNORE INTO ai_analyses(id,quote_id,kind,input_hash,created,status,requested_by)
            VALUES($id,$quote,$kind,$hash,$created,'processing',$user)
            """;
        command.Parameters.AddWithValue("$id", suggestion.Id.ToString());
        command.Parameters.AddWithValue("$quote", suggestion.QuoteId.ToString());
        command.Parameters.AddWithValue("$kind", suggestion.Kind);
        command.Parameters.AddWithValue("$hash", hash);
        command.Parameters.AddWithValue("$created", suggestion.CreatedAt.ToString("O"));
        command.Parameters.AddWithValue("$user", suggestion.RequestedBy);
        return await command.ExecuteNonQueryAsync() == 1;
    }

    public async Task Complete(AiSuggestion suggestion)
    {
        using var db = Open(); using var command = db.CreateCommand();
        command.CommandText = "UPDATE ai_analyses SET result=$result,provider=$provider,model=$model,status='completed' WHERE id=$id AND status='processing'";
        command.Parameters.AddWithValue("$id", suggestion.Id.ToString());
        command.Parameters.AddWithValue("$result", suggestion.Result);
        command.Parameters.AddWithValue("$provider", suggestion.Provider);
        command.Parameters.AddWithValue("$model", suggestion.Model);
        await command.ExecuteNonQueryAsync();
    }

    public async Task Fail(Guid id)
    {
        using var db = Open(); using var command = db.CreateCommand();
        command.CommandText = "UPDATE ai_analyses SET status='failed' WHERE id=$id AND status='processing'";
        command.Parameters.AddWithValue("$id", id.ToString());
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<AiSuggestion>> History(Guid quoteId)
    {
        using var db = Open(); using var command = db.CreateCommand();
        command.CommandText = "SELECT id,quote_id,kind,result,provider,model,created,status,requested_by FROM ai_analyses WHERE quote_id=$quote ORDER BY created DESC LIMIT 50";
        command.Parameters.AddWithValue("$quote", quoteId.ToString());
        using var reader = await command.ExecuteReaderAsync();
        var suggestions = new List<AiSuggestion>();
        while (await reader.ReadAsync())
            suggestions.Add(new AiSuggestion(Guid.Parse(reader.GetString(0)), Guid.Parse(reader.GetString(1)),
                reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5),
                DateTimeOffset.Parse(reader.GetString(6)), reader.GetString(7), reader.GetString(8)));
        return suggestions;
    }
}
