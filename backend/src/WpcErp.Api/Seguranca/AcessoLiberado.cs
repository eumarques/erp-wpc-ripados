using Microsoft.AspNetCore.Authorization;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Identidade;

namespace WpcErp.Api.Seguranca;

public static class Politicas
{
    /// <summary>Apenas autenticado: usada nas telas de troca de senha e configuração de 2FA.</summary>
    public const string SomenteAutenticado = "SomenteAutenticado";
}

/// <summary>
/// Bloqueia o uso do sistema enquanto houver pendência de segurança:
/// senha temporária não trocada ou administrador sem login com segundo fator.
/// </summary>
public sealed class AcessoLiberadoRequirement : IAuthorizationRequirement;

internal sealed class AcessoLiberadoHandler : AuthorizationHandler<AcessoLiberadoRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AcessoLiberadoRequirement requirement)
    {
        var u = context.User;
        if (u.Identity?.IsAuthenticated != true) return Task.CompletedTask;
        if (u.HasClaim(ClaimsErp.TrocarSenha, "true")) return Task.CompletedTask;
        if (u.IsInRole(Perfis.Administrador) && !u.HasClaim(ClaimsErp.MetodoAutenticacao, ClaimsErp.Mfa))
            return Task.CompletedTask;

        context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
