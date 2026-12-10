using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Models;
using FluxoPro.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace FluxoPro.Api.Endpoints;

public sealed record SubmitQuoteRequest(
    [FromBody] CreateQuote Input,
    [FromHeader(Name = "Idempotency-Key")] string? IdempotencyKey);

public static class PublicEndpoints
{
    public static void MapPublic(this WebApplication app)
    {
        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
        app.MapGet("/api/servicos", async (ServiceCatalogRepository catalog) => Results.Ok(await catalog.ActivePrices()));
        app.MapPost("/api/solicitacoes", async ([AsParameters] SubmitQuoteRequest request, QuoteSubmissionService submissions) =>
        {
            var result = await submissions.Submit(request.Input, request.IdempotencyKey ?? "");
            return result.Status switch
            {
                QuoteSubmissionStatus.InvalidQuote => Results.ValidationProblem(result.Errors!),
                QuoteSubmissionStatus.InvalidKey => Results.BadRequest(new { erro = "Envie Idempotency-Key de 8 a 128 caracteres." }),
                QuoteSubmissionStatus.Conflict => Results.Conflict(new { erro = "Chave de idempotência já usada com outros dados." }),
                _ => Results.Json(new
                {
                    result.Quote!.Id,
                    result.Quote.Status,
                    result.Quote.CriadoEm,
                    result.Quote.ValorEstimado
                }, statusCode: result.Status == QuoteSubmissionStatus.Existing ? 200 : 201)
            };
        }).RequireRateLimiting("public");
    }
}
