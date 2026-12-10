using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace FluxoPro.Api.Endpoints;

public sealed record UpdateServiceRequest([FromRoute] string Name, [FromBody] PriceUpdate Input);
public sealed record UpdateTemplateRequest([FromRoute] string Key, [FromBody] TemplateUpdate Input);

public static class AdminCatalogEndpoints
{
    public static void MapAdminCatalog(this RouteGroupBuilder admin)
    {
        admin.MapGet("/services", async (ServiceCatalogRepository catalog) =>
            Results.Ok(await catalog.Services()));
        admin.MapPut("/services/{name}", async ([AsParameters] UpdateServiceRequest request, ServiceCatalogRepository catalog) =>
        {
            if (request.Input.Preco is <= 0 or > 1000000)
                return Results.BadRequest(new { erro = "Preço deve ser maior que zero e até R$ 1.000.000." });
            return await catalog.UpdateService(request.Name, request.Input) ? Results.NoContent() : Results.NotFound();
        });

        admin.MapGet("/templates", async (EmailTemplateRepository templates) =>
            Results.Ok(await templates.Templates()));
        admin.MapPut("/templates/{key}", async ([AsParameters] UpdateTemplateRequest request, EmailTemplateRepository templates) =>
        {
            if (request.Input.Assunto?.Trim().Length is < 5 or > 150 || request.Input.Corpo?.Trim().Length is < 10 or > 2000)
                return Results.BadRequest(new { erro = "Assunto ou corpo fora dos limites." });
            return await templates.UpdateTemplate(request.Key, request.Input) ? Results.NoContent() : Results.NotFound();
        });
    }
}
