using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace FluxoPro.Api.Services.Authentication;

public sealed class AuthorizedOpenIdConnectEvents(
    ExternalIdentityAuthorizer authorizer,
    ILogger<AuthorizedOpenIdConnectEvents> logger) : OpenIdConnectEvents
{
    public override Task TokenValidated(TokenValidatedContext context)
    {
        var provider = context.Scheme.Name;
        if (!authorizer.Authorize(context.Principal, context.SecurityToken.Issuer))
        {
            logger.LogWarning("Acesso federado recusado para {Provider}", provider);
            context.Fail("Usuário não autorizado.");
        }
        else
            logger.LogInformation("Acesso federado autorizado para {Provider}", provider);
        return Task.CompletedTask;
    }

    public override Task RemoteFailure(RemoteFailureContext context)
    {
        context.Response.Redirect("/admin?auth=denied");
        context.HandleResponse();
        return Task.CompletedTask;
    }
}
