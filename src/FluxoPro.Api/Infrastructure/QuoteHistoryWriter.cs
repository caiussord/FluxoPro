using Microsoft.Data.Sqlite;
using static FluxoPro.Api.Infrastructure.SqliteDatabase;

namespace FluxoPro.Api.Infrastructure;

internal static class QuoteHistoryWriter
{
    public static async Task Add(SqliteTransaction transaction, HistoryChange change)
    {
        using var cmd = Command(transaction.Connection!, new SqlStatement { Text = "INSERT INTO quote_history(quote_id,at,from_status,to_status,source,detail) VALUES($id,$at,$from,$to,$source,$detail)", Transaction = transaction, Parameters = [("$id", change.QuoteId.ToString()), ("$at", DateTimeOffset.UtcNow.ToString("O")), ("$from", change.FromStatus), ("$to", change.ToStatus), ("$source", change.Source), ("$detail", change.Detail)] });
        await cmd.ExecuteNonQueryAsync();
    }

}
