using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace WpcErp.Infrastructure.Identidade;

public static class ClaimsErp
{
    public const string Nome = "nome";
    public const string TrocarSenha = "trocar_senha";
    /// <summary>Claim padrão do Identity após login com segundo fator.</summary>
    public const string MetodoAutenticacao = "amr";
    public const string Mfa = "mfa";
}

/// <summary>Adiciona ao cookie o nome do usuário e a pendência de troca de senha.</summary>
internal sealed class FabricaClaimsUsuario(
    UserManager<Usuario> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<Usuario, IdentityRole<Guid>>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Usuario user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(ClaimsErp.Nome, user.NomeCompleto));
        if (user.DeveTrocarSenha)
            identity.AddClaim(new Claim(ClaimsErp.TrocarSenha, "true"));
        return identity;
    }
}
