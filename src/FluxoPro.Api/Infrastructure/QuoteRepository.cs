using System.Globalization;
using FluxoPro.Api.Models;
using Microsoft.Data.Sqlite;
using static FluxoPro.Api.Infrastructure.SqliteDatabase;

namespace FluxoPro.Api.Infrastructure;

public sealed record CreateQuoteCommand(CreateQuote Quote, string IdempotencyKey, string PayloadHash, decimal UnitPrice);
public sealed record QuoteSearch(string? Search, string? Status, int Page, int PageSize, string Sort = "newest");

public sealed class QuoteRepository
{
    private const string QuoteColumns = "id,name,email,phone,service,description,quantity,value,status,created,updated,pdf_generated,last_error";
    private readonly SqliteDatabase _database;

    public QuoteRepository(SqliteDatabase database)
    {
        _database = database;
    }

    public async Task<(Quote? quote, bool conflict, bool existing)> Create(CreateQuoteCommand command)
    {
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        var existing = await FindExisting(transaction, command);
        if (existing.Id is { } existingId)
        {
            transaction.Commit();
            return (existing.Conflict ? null : await Get(existingId), existing.Conflict, true);
        }

        var newId = await InsertQuote(transaction, command);
        await QuoteHistoryWriter.Add(transaction, new(newId, null, QuoteStatus.Received, "formulário", null));
        transaction.Commit();
        return (await Get(newId), false, false);
    }

    private static async Task<(Guid? Id, bool Conflict)> FindExisting(SqliteTransaction transaction, CreateQuoteCommand command)
    {
        using var find = Command(transaction.Connection!, new(
            "SELECT id,payload_hash FROM quotes WHERE idem_key=$key", transaction,
            ("$key", command.IdempotencyKey)));
        using var reader = await find.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return (null, false);
        return (Guid.Parse(reader.GetString(0)), reader.GetString(1) != command.PayloadHash);
    }

    private static async Task<Guid> InsertQuote(SqliteTransaction transaction, CreateQuoteCommand command)
    {
        var quote = command.Quote;
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow.ToString("O");
        using var insert = Command(transaction.Connection!, new("""
            INSERT INTO quotes(id,name,email,phone,service,description,quantity,value,status,created,updated,idem_key,payload_hash,next_dispatch)
            VALUES($id,$n,$e,$phone,$s,$d,$q,$v,'Recebida',$now,$now,$key,$hash,$now)
            """, transaction, ("$id", id.ToString()), ("$n", quote.Nome), ("$e", quote.Email),
            ("$phone", quote.Telefone), ("$s", quote.Servico), ("$d", quote.Descricao),
            ("$q", quote.Quantidade),
            ("$v", (command.UnitPrice * quote.Quantidade).ToString(CultureInfo.InvariantCulture)),
            ("$now", now), ("$key", command.IdempotencyKey), ("$hash", command.PayloadHash)));
        await insert.ExecuteNonQueryAsync();
        return id;
    }

    private static Quote Read(SqliteDataReader reader) => new(
        Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetString(2),
        reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetString(4),
        reader.GetString(5), reader.GetInt32(6),
        decimal.Parse(reader.GetString(7), CultureInfo.InvariantCulture), reader.GetString(8),
        DateTimeOffset.Parse(reader.GetString(9)), DateTimeOffset.Parse(reader.GetString(10)),
        reader.GetInt32(11) == 1, reader.IsDBNull(12) ? null : reader.GetString(12));

    public async Task<Quote?> Get(Guid id)
    {
        using var connection = _database.OpenConnection();
        using var command = Command(connection, new(
            $"SELECT {QuoteColumns} FROM quotes WHERE id=$id", null, ("$id", id.ToString())));
        using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Read(reader) : null;
    }

    public async Task<QuotePage> Search(QuoteSearch query)
    {
        var normalized = query with
        {
            Search = query.Search?.Trim(),
            Page = Math.Max(1, query.Page),
            PageSize = Math.Clamp(query.PageSize, 1, 5000)
        };
        using var connection = _database.OpenConnection();
        var total = await CountMatches(connection, normalized);
        var items = await ReadPage(connection, normalized);
        return new(items, total, normalized.Page, normalized.PageSize);
    }

    private const string SearchFilter = "WHERE ($status IS NULL OR status=$status) AND ($search IS NULL OR name LIKE $pattern OR email LIKE $pattern OR service LIKE $pattern OR id LIKE $pattern)";

    private static async Task<int> CountMatches(SqliteConnection connection, QuoteSearch query)
    {
        using var command = Command(connection, new(
            "SELECT COUNT(*) FROM quotes " + SearchFilter, null,
            ("$status", string.IsNullOrWhiteSpace(query.Status) ? null : query.Status),
            ("$search", string.IsNullOrWhiteSpace(query.Search) ? null : query.Search),
            ("$pattern", "%" + query.Search + "%")));
        return Convert.ToInt32(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    private static async Task<List<Quote>> ReadPage(SqliteConnection connection, QuoteSearch query)
    {
        var order = query.Sort switch
        {
            "oldest" => "created ASC, id ASC",
            "value_desc" => "CAST(value AS REAL) DESC, created DESC, id DESC",
            "value_asc" => "CAST(value AS REAL) ASC, created DESC, id DESC",
            _ => "created DESC, id DESC"
        };
        using var command = Command(connection, new(
            $"SELECT {QuoteColumns} FROM quotes {SearchFilter} ORDER BY {order} LIMIT $limit OFFSET $offset", null,
            ("$status", string.IsNullOrWhiteSpace(query.Status) ? null : query.Status),
            ("$search", string.IsNullOrWhiteSpace(query.Search) ? null : query.Search),
            ("$pattern", "%" + query.Search + "%"),
            ("$limit", query.PageSize), ("$offset", (query.Page - 1) * query.PageSize)));
        using var reader = await command.ExecuteReaderAsync();
        var items = new List<Quote>();
        while (await reader.ReadAsync())
            items.Add(Read(reader));
        return items;
    }

    public async Task<Dictionary<string, int>> Overview()
    {
        using var connection = _database.OpenConnection();
        using var command = Command(connection, new("SELECT status,COUNT(*) FROM quotes GROUP BY status"));
        using var reader = await command.ExecuteReaderAsync();
        var result = new Dictionary<string, int>
        {
            ["Total"] = 0,
            [QuoteStatus.Received] = 0,
            [QuoteStatus.Processing] = 0,
            [QuoteStatus.Completed] = 0,
            [QuoteStatus.Failed] = 0
        };
        while (await reader.ReadAsync())
        {
            var count = reader.GetInt32(1);
            result[reader.GetString(0)] = count;
            result["Total"] += count;
        }
        return result;
    }

    public async Task<List<HistoryEntry>> History(Guid id)
    {
        using var connection = _database.OpenConnection();
        using var command = Command(connection, new(
            "SELECT at,from_status,to_status,source,detail FROM quote_history WHERE quote_id=$id ORDER BY id", null,
            ("$id", id.ToString())));
        using var reader = await command.ExecuteReaderAsync();
        var items = new List<HistoryEntry>();
        while (await reader.ReadAsync())
            items.Add(new(DateTimeOffset.Parse(reader.GetString(0)),
                reader.IsDBNull(1) ? null : reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4)));
        return items;
    }

}
