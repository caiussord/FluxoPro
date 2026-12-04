using FluxoPro.Api.Models;
using Microsoft.Data.Sqlite;
using static FluxoPro.Api.Infrastructure.SqliteDatabase;

namespace FluxoPro.Api.Infrastructure;

public sealed record ChangeQuoteStatus(Guid Id, string NextStatus, string? Error, string Source);
public sealed record DispatchOutcome(Guid Id, string Owner, bool Success, string? Error);
public sealed record HistoryChange(Guid QuoteId, string? FromStatus, string ToStatus, string Source, string? Detail);

public interface IQuoteDispatchQueue
{
    Task ExpireStale();
    Task<List<Guid>> LeaseDue(string owner, int limit);
    Task DispatchResult(DispatchOutcome outcome);
}

public sealed class QuoteProcessingRepository(SqliteDatabase database) : IQuoteDispatchQueue
{
    private const int MaxDispatchAttempts = 5;
    private const int MaxErrorLength = 300;
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ProcessingTimeout = TimeSpan.FromMinutes(30);
    private readonly SqliteDatabase _database = database;

    public async Task<ChangeResult> ChangeStatus(ChangeQuoteStatus change)
    {
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        var current = await LoadState(transaction, change.Id);
        if (current is null) return ChangeResult.NotFound;
        if (!QuoteStates.ForStatus(current.Value.Status).CanTransition(change.NextStatus, current.Value.PdfGenerated))
            return ChangeResult.Conflict;

        var error = TruncateError(change.Error);
        using (var update = Command(connection, new(
            "UPDATE quotes SET status=$next,last_error=$error,updated=$now,next_dispatch=NULL,lease_owner=NULL,lease_until=NULL WHERE id=$id AND status=$current",
            transaction, ("$id", change.Id.ToString()), ("$current", current.Value.Status),
            ("$next", change.NextStatus), ("$error", error), ("$now", DateTimeOffset.UtcNow.ToString("O")))))
            if (await update.ExecuteNonQueryAsync() != 1) return ChangeResult.Conflict;

        await QuoteHistoryWriter.Add(transaction, new(change.Id, current.Value.Status,
            change.NextStatus, change.Source, error));
        transaction.Commit();
        return ChangeResult.Updated;
    }

    public Task<ChangeResult> Claim(Guid id) => ChangeStatus(new(id, QuoteStatus.Processing, null, "n8n"));

    private static string? TruncateError(string? error) => error?[..Math.Min(error.Length, MaxErrorLength)];

    private static async Task<(string Status, bool PdfGenerated)?> LoadState(SqliteTransaction transaction, Guid id)
    {
        using var command = Command(transaction.Connection!, new(
            "SELECT status,pdf_generated FROM quotes WHERE id=$id", transaction, ("$id", id.ToString())));
        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        return (reader.GetString(0), reader.GetInt32(1) == 1);
    }

    public async Task<bool> MarkPdf(Guid id)
    {
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = Command(connection, new(
            "UPDATE quotes SET pdf_generated=1,updated=$now WHERE id=$id AND status='Em processamento' AND pdf_generated=0", transaction,
            ("$id", id.ToString()), ("$now", DateTimeOffset.UtcNow.ToString("O"))));
        if (await command.ExecuteNonQueryAsync() == 1)
            await QuoteHistoryWriter.Add(transaction, new(id, QuoteStatus.Processing,
                QuoteStatus.Processing, "pdf", "Documento gerado"));

        var current = await LoadState(transaction, id);
        var valid = current is { Status: QuoteStatus.Processing, PdfGenerated: true };
        transaction.Commit();
        return valid;
    }

    public async Task<List<Guid>> LeaseDue(string owner, int limit)
    {
        var now = DateTimeOffset.UtcNow;
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        var ids = await SelectDueIds(transaction, limit);

        foreach (var id in ids)
        {
            using var update = Command(connection, new(
                "UPDATE quotes SET lease_owner=$owner,lease_until=$until WHERE id=$id AND status='Recebida'",
                transaction, ("$owner", owner), ("$until", now.Add(LeaseDuration).ToString("O")),
                ("$id", id.ToString())));
            await update.ExecuteNonQueryAsync();
        }

        transaction.Commit();
        return ids;
    }

    private static async Task<List<Guid>> SelectDueIds(SqliteTransaction transaction, int limit)
    {
        var ids = new List<Guid>();
        using var select = Command(transaction.Connection!, new(
            "SELECT id FROM quotes WHERE status='Recebida' AND next_dispatch <= $now AND (lease_until IS NULL OR lease_until < $now) AND attempts < $maxAttempts ORDER BY created LIMIT $limit",
            transaction, ("$now", DateTimeOffset.UtcNow.ToString("O")), ("$limit", limit),
            ("$maxAttempts", MaxDispatchAttempts)));
        using var reader = await select.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            ids.Add(Guid.Parse(reader.GetString(0)));
        return ids;
    }

    public async Task DispatchResult(DispatchOutcome outcome)
    {
        var now = DateTimeOffset.UtcNow;
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        // Received -> Failed is allowed by ReceivedState; SQL keeps the attempt limit and lease guard atomic.
        using var command = Command(connection, new("""
            UPDATE quotes SET
              attempts=attempts+1,
              next_dispatch=CASE WHEN attempts+1 >= $maxAttempts THEN NULL ELSE $next END,
              status=CASE WHEN attempts+1 >= $maxAttempts THEN 'Falha' ELSE status END,
              last_error=CASE
                WHEN $success=1 AND attempts+1 >= $maxAttempts THEN 'Webhook aceito sem início do processamento'
                WHEN $success=1 THEN NULL
                ELSE $error
              END,
              lease_owner=NULL,lease_until=NULL,updated=$now
            WHERE id=$id AND lease_owner=$owner AND status='Recebida'
            """, transaction,
            ("$id", outcome.Id.ToString()), ("$owner", outcome.Owner),
            ("$now", now.ToString("O")), ("$next", now.Add(RetryInterval).ToString("O")),
            ("$maxAttempts", MaxDispatchAttempts), ("$success", outcome.Success ? 1 : 0),
            ("$error", TruncateError(outcome.Error))));
        if (await command.ExecuteNonQueryAsync() == 1)
            await RecordDispatchHistory(transaction, outcome);
        transaction.Commit();
    }

    private static async Task RecordDispatchHistory(SqliteTransaction transaction, DispatchOutcome outcome)
    {
        using var command = Command(transaction.Connection!, new(
            "SELECT status,last_error FROM quotes WHERE id=$id", transaction,
            ("$id", outcome.Id.ToString())));
        using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        var status = reader.GetString(0);
        var detail = reader.IsDBNull(1) ? null : reader.GetString(1);
        reader.Close();
        if (status == QuoteStatus.Failed || !outcome.Success)
            await QuoteHistoryWriter.Add(transaction, new(outcome.Id, QuoteStatus.Received,
                status, "dispatcher", detail));
    }

    public async Task ExpireStale()
    {
        var cutoff = DateTimeOffset.UtcNow.Subtract(ProcessingTimeout).ToString("O");
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        var ids = await SelectStaleIds(transaction, cutoff);
        foreach (var id in ids)
            await ExpireOne(transaction, id);
        transaction.Commit();
    }

    private static async Task<List<Guid>> SelectStaleIds(SqliteTransaction transaction, string cutoff)
    {
        var ids = new List<Guid>();
        using var select = Command(transaction.Connection!, new(
            "SELECT id FROM quotes WHERE status='Em processamento' AND updated < $cutoff",
            transaction, ("$cutoff", cutoff)));
        using var reader = await select.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            ids.Add(Guid.Parse(reader.GetString(0)));
        return ids;
    }

    private static async Task ExpireOne(SqliteTransaction transaction, Guid id)
    {
        // The guarded SQL transition Processing -> Failed matches ProcessingState and stays atomic.
        using var update = Command(transaction.Connection!, new(
            "UPDATE quotes SET status='Falha',last_error='Tempo de processamento excedido',updated=$now WHERE id=$id AND status='Em processamento' AND updated < $cutoff",
            transaction, ("$id", id.ToString()), ("$now", DateTimeOffset.UtcNow.ToString("O")),
            ("$cutoff", DateTimeOffset.UtcNow.Subtract(ProcessingTimeout).ToString("O"))));
        if (await update.ExecuteNonQueryAsync() != 1) return;
        await QuoteHistoryWriter.Add(transaction, new(id, QuoteStatus.Processing,
            QuoteStatus.Failed, "dispatcher", "Tempo de processamento excedido"));
    }

    public async Task<ChangeResult> RetrySafe(Guid id)
    {
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        var current = await LoadState(transaction, id);
        if (current is null) return ChangeResult.NotFound;
        if (!QuoteStates.ForStatus(current.Value.Status).CanRetry(current.Value.PdfGenerated))
            return ChangeResult.Conflict;

        using var command = Command(connection, new(
            "UPDATE quotes SET status='Recebida',attempts=0,next_dispatch=$now,last_error=NULL,updated=$now,lease_owner=NULL,lease_until=NULL WHERE id=$id AND status='Falha' AND pdf_generated=0",
            transaction,
            ("$id", id.ToString()), ("$now", DateTimeOffset.UtcNow.ToString("O"))));
        if (await command.ExecuteNonQueryAsync() != 1) return ChangeResult.Conflict;
        await QuoteHistoryWriter.Add(transaction, new(id, QuoteStatus.Failed,
            QuoteStatus.Received, "admin", "Reenvio seguro antes de gerar PDF"));
        transaction.Commit();
        return ChangeResult.Updated;
    }
}
