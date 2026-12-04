using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Models;
using FluxoPro.Api.Services;

namespace FluxoPro.Api.Endpoints;

public static class PublicEndpoints
{
    public static void MapPublic(this WebApplication app)
    {
        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
        app.MapGet("/api/servicos", async (ServiceCatalogRepository catalog) => Results.Ok(await catalog.ActivePrices()));
        app.MapPost("/api/solicitacoes", async (CreateQuote input, HttpRequest request, QuoteSubmissionService submissions) =>
        {
            var result = await submissions.Submit(input, request.Headers["Idempotency-Key"].ToString());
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
