using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Models;

namespace FluxoPro.Api.Endpoints;

public static class AdminCatalogEndpoints
{
    public static void MapAdminCatalog(this RouteGroupBuilder admin)
    {
        admin.MapGet("/services", async (ServiceCatalogRepository catalog) =>
            Results.Ok(await catalog.Services()));
        admin.MapPut("/services/{name}", async (string name, PriceUpdate input, ServiceCatalogRepository catalog) =>
        {
            if (input.Preco is <= 0 or > 1000000)
                return Results.BadRequest(new { erro = "Preço deve ser maior que zero e até R$ 1.000.000." });
            return await catalog.UpdateService(name, input) ? Results.NoContent() : Results.NotFound();
        });

        admin.MapGet("/templates", async (EmailTemplateRepository templates) =>
            Results.Ok(await templates.Templates()));
        admin.MapPut("/templates/{key}", async (string key, TemplateUpdate input, EmailTemplateRepository templates) =>
        {
            if (input.Assunto?.Trim().Length is < 5 or > 150 || input.Corpo?.Trim().Length is < 10 or > 2000)
                return Results.BadRequest(new { erro = "Assunto ou corpo fora dos limites." });
            return await templates.UpdateTemplate(key, input) ? Results.NoContent() : Results.NotFound();
        });
    }
}
