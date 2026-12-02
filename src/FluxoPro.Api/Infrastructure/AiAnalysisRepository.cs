using FluxoPro.Api.Services.ArtificialIntelligence;
using Microsoft.Data.Sqlite;

namespace FluxoPro.Api.Infrastructure;

public sealed record AiReservation(AiSuggestion Suggestion, string InputHash, int DailyLimit);
public enum AiReservationResult { Created, Duplicate, LimitReached }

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

    public async Task<AiReservationResult> Reserve(AiReservation reservation)
    {
        using var db = Open(); using var transaction = db.BeginTransaction();
        using var expire = db.CreateCommand(); expire.Transaction = transaction;
        expire.CommandText = "UPDATE ai_analyses SET status='failed' WHERE status='processing' AND created < $cutoff";
        expire.Parameters.AddWithValue("$cutoff", DateTimeOffset.UtcNow.AddMinutes(-5).ToString("O"));
        await expire.ExecuteNonQueryAsync();
        using var duplicate = db.CreateCommand(); duplicate.Transaction = transaction;
        duplicate.CommandText = "SELECT COUNT(*) FROM ai_analyses WHERE quote_id=$quote AND kind=$kind AND input_hash=$hash AND status IN ('processing','completed')";
        duplicate.Parameters.AddWithValue("$quote", reservation.Suggestion.QuoteId.ToString());
        duplicate.Parameters.AddWithValue("$kind", reservation.Suggestion.Kind);
        duplicate.Parameters.AddWithValue("$hash", reservation.InputHash);
        if (Convert.ToInt32(await duplicate.ExecuteScalarAsync()) > 0) return AiReservationResult.Duplicate;

        using var count = db.CreateCommand(); count.Transaction = transaction;
        count.CommandText = "SELECT COUNT(*) FROM ai_analyses WHERE created >= $today";
        count.Parameters.AddWithValue("$today", DateTimeOffset.UtcNow.Date.ToString("yyyy-MM-dd"));
        if (Convert.ToInt32(await count.ExecuteScalarAsync()) >= reservation.DailyLimit)
            return AiReservationResult.LimitReached;

        using var command = db.CreateCommand(); command.Transaction = transaction;
        command.CommandText = """
            INSERT OR IGNORE INTO ai_analyses(id,quote_id,kind,input_hash,created,status,requested_by)
            VALUES($id,$quote,$kind,$hash,$created,'processing',$user)
            """;
        command.Parameters.AddWithValue("$id", reservation.Suggestion.Id.ToString());
        command.Parameters.AddWithValue("$quote", reservation.Suggestion.QuoteId.ToString());
        command.Parameters.AddWithValue("$kind", reservation.Suggestion.Kind);
        command.Parameters.AddWithValue("$hash", reservation.InputHash);
        command.Parameters.AddWithValue("$created", reservation.Suggestion.CreatedAt.ToString("O"));
        command.Parameters.AddWithValue("$user", reservation.Suggestion.RequestedBy);
        var created = await command.ExecuteNonQueryAsync() == 1;
        transaction.Commit();
        return created ? AiReservationResult.Created : AiReservationResult.Duplicate;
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
