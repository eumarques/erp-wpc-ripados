using Microsoft.AspNetCore.Authorization;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Identidade;

namespace WpcErp.Api.Seguranca;

public static class Politicas
{
    /// <summary>Apenas autenticado: usada nas telas de troca de senha e configuração de 2FA.</summary>
    public const string SomenteAutenticado = "SomenteAutenticado";
    /// <summary>Consulta de fornecedores: quem gerencia fornecedores ou registra compras.</summary>
    public const string FornecedoresConsultar = "Fornecedores.Consultar";
}

/// <summary>
/// Regra de 2FA para administradores. Em produção é SEMPRE obrigatória; fora dela pode ser
/// desligada por <c>Seguranca:Exigir2faAdministradores=false</c> (ex.: máquina de desenvolvimento).
/// </summary>
public sealed class PoliticaDoisFatores(IConfiguration config, IHostEnvironment env)
{
    public bool ExigirParaAdministradores { get; } =
        env.IsProduction() || config.GetValue("Seguranca:Exigir2faAdministradores", true);

    public bool PendenteParaAdmin(System.Security.Claims.ClaimsPrincipal u) =>
        ExigirParaAdministradores && u.IsInRole(Perfis.Administrador)
        && !u.HasClaim(ClaimsErp.MetodoAutenticacao, ClaimsErp.Mfa);
}

/// <summary>
/// Bloqueia o uso do sistema enquanto houver pendência de segurança:
/// senha temporária não trocada ou administrador sem login com segundo fator (quando exigido).
/// </summary>
public sealed class AcessoLiberadoRequirement : IAuthorizationRequirement;

internal sealed class AcessoLiberadoHandler(PoliticaDoisFatores doisFatores) : AuthorizationHandler<AcessoLiberadoRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AcessoLiberadoRequirement requirement)
    {
        var u = context.User;
        if (u.Identity?.IsAuthenticated != true) return Task.CompletedTask;
        if (u.HasClaim(ClaimsErp.TrocarSenha, "true")) return Task.CompletedTask;
        if (doisFatores.PendenteParaAdmin(u)) return Task.CompletedTask;

        context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
