using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Models;
using FluxoPro.Api.Services;
using Microsoft.AspNetCore.Authentication;

namespace FluxoPro.Api.Endpoints;

public sealed class AdminQuoteFilters
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Sort { get; set; }
    public int? Page { get; set; }

    public QuoteSearch ToSearch(int pageSize) => new()
    {
        Search = Search,
        Status = Status,
        Page = Page ?? 1,
        PageSize = pageSize,
        Sort = Sort ?? "newest"
    };
}

public static class AdminQuoteEndpoints
{
    public static void MapAdminQuotes(this RouteGroupBuilder admin)
    {
        admin.MapGet("/session", () => Results.Ok(new { authenticated = true }));
        admin.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync("Admin");
            return Results.NoContent();
        });
        admin.MapGet("/overview", async (QuoteRepository repository) =>
            Results.Ok(await repository.Overview()));
        admin.MapGet("/quotes", async ([AsParameters] AdminQuoteFilters filters, QuoteRepository repository) =>
        {
            var query = filters.ToSearch(20);
            if (!IsValidSearch(query))
                return Results.BadRequest(new { erro = "Filtro inválido." });
            return Results.Ok(await repository.Search(query));
        });
        admin.MapGet("/quotes/{id:guid}", async (Guid id, QuoteRepository repository) =>
        {
            var quote = await repository.Get(id);
            return quote is null ? Results.NotFound() : Results.Ok(new { quote, history = await repository.History(id) });
        });
        admin.MapGet("/quotes/{id:guid}/pdf", async (Guid id, QuotePdfService documents) =>
        {
            var bytes = await documents.GeneratePdf(id);
            return bytes is null ? Results.NotFound() : Results.File(bytes,
                "application/pdf", $"orcamento-{id:N}.pdf");
        });
        admin.MapPost("/quotes/{id:guid}/retry", async (Guid id, QuoteProcessingRepository processing) =>
            InternalEndpoints.ToHttpResult(await processing.RetrySafe(id)));
        admin.MapGet("/export.csv", async ([AsParameters] AdminQuoteFilters filters, QuoteRepository repository) =>
        {
            var query = filters.ToSearch(5000) with { Page = 1 };
            if (!IsValidSearch(query)) return Results.BadRequest(new { erro = "Filtro inválido." });
            var quotes = (await repository.Search(query)).Items;
            return Results.File(QuoteCsvExporter.Export(quotes), "text/csv; charset=utf-8", "solicitacoes-fluxopro.csv");
        });
    }

    private static bool IsValidSearch(QuoteSearch query) =>
        (query.Search is null || query.Search.Length <= 100) &&
        (string.IsNullOrWhiteSpace(query.Status) || query.Status is QuoteStatus.Received or QuoteStatus.Processing or QuoteStatus.Completed or QuoteStatus.Failed) &&
        query.Sort is "newest" or "oldest" or "value_desc" or "value_asc";
}
