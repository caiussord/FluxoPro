using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Models;
using FluxoPro.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace FluxoPro.Api.Endpoints;

public sealed record ChangeStatusRequest([FromRoute] Guid Id, [FromBody] StatusInput Input);

public static class InternalEndpoints
{
    public static void MapInternal(this WebApplication app)
    {
        var configuration = app.Configuration;
        var routes = app.MapGroup("/api").AddEndpointFilter(async (context, next) =>
        {
            var request = context.HttpContext.Request;
            return InternalAuth.IsAuthorized(request, configuration) ? await next(context) : Results.Unauthorized();
        });
        routes.MapGet("/solicitacoes", async (QuoteRepository repository) => Results.Ok((await repository.Search(new() { Page = 1, PageSize = 100 })).Items));
        routes.MapGet("/solicitacoes/{id:guid}", async (Guid id, QuoteRepository repository) => await repository.Get(id) is { } quote ? Results.Ok(quote) : Results.NotFound());
        routes.MapPost("/solicitacoes/{id:guid}/iniciar", async (Guid id, QuoteProcessingRepository processing) => ToHttpResult(await processing.Claim(id)));
        routes.MapPost("/solicitacoes/{id:guid}/gerar-pdf", async (Guid id, WorkflowPdfService documents) =>
        {
            var result = await documents.Generate(id);
            return result.Status switch
            {
                WorkflowPdfStatus.NotFound => Results.NotFound(),
                WorkflowPdfStatus.NotProcessing => Results.Conflict(new { erro = "A solicitação não está em processamento." }),
                WorkflowPdfStatus.StateChanged => Results.Conflict(new { erro = "O processamento mudou durante a geração do PDF." }),
                _ => Results.File(result.Pdf!, "application/pdf", $"orcamento-{id:N}.pdf")
            };
        });
        routes.MapPatch("/solicitacoes/{id:guid}/status", async ([AsParameters] ChangeStatusRequest request, QuoteProcessingRepository processing) =>
        {
            if (request.Input.Status is not (QuoteStatus.Completed or QuoteStatus.Failed)) return Results.BadRequest(new { erro = "Status inválido para o workflow." });
            return ToHttpResult(await processing.ChangeStatus(new()
            {
                Id = request.Id, NextStatus = request.Input.Status, Error = request.Input.Erro, Source = "n8n"
            }));
        });
        routes.MapGet("/solicitacoes/{id:guid}/mensagens", async (Guid id, QuoteMessageService messages) =>
        {
            var rendered = await messages.Compose(id);
            return rendered is null ? Results.NotFound() : Results.Ok(rendered);
        });
    }

    internal static IResult ToHttpResult(ChangeResult result) => result switch
    {
        ChangeResult.Updated => Results.NoContent(),
        ChangeResult.NotFound => Results.NotFound(),
        _ => Results.Conflict(new { erro = "Transição de status não permitida." })
    };
}
