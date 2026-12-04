namespace FluxoPro.Api.Endpoints;

public static class AdminEndpoints
{
    public static void MapAdmin(this WebApplication app)
    {
        app.MapAdminAuthentication();
        var admin = app.MapGroup("/api/admin")
            .RequireAuthorization("AdminAccess")
            .AddEndpointFilter(async (context, next) =>
            {
                var request = context.HttpContext.Request;
                if ((request.Method is "POST" or "PUT" or "PATCH" or "DELETE") &&
                    request.Headers["X-FluxoPro-Admin"] != "1")
                    return Results.BadRequest(new { erro = "Cabeçalho administrativo ausente." });
                return await next(context);
            });
        admin.MapAdminQuotes();
        admin.MapAdminCatalog();
    }
}
