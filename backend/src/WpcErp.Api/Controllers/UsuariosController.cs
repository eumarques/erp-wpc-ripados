using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WpcErp.Api.Contratos;
using WpcErp.Application.Comum;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Identidade;
using WpcErp.Infrastructure.Persistencia;

namespace WpcErp.Api.Controllers;

[ApiController]
[Route("api/usuarios")]
[Authorize(Policy = Permissoes.UsuariosGerenciar)]
public sealed class UsuariosController(
    UserManager<Usuario> users,
    AppDbContext db,
    IAuditoria auditoria,
    TimeProvider relogio) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<UsuarioResponse>> Listar(CancellationToken ct)
    {
        var lista = await users.Users.AsNoTracking().OrderBy(u => u.NomeCompleto).ToListAsync(ct);
        var admins = (await users.GetUsersInRoleAsync(Perfis.Administrador)).Select(u => u.Id).ToHashSet();
        var claims = await db.UserClaims.AsNoTracking()
            .Where(c => c.ClaimType == Permissoes.TipoClaim)
            .GroupBy(c => c.UserId)
            .ToDictionaryAsync(g => g.Key, g => g.Select(c => c.ClaimValue!).Order().ToList(), ct);

        return lista.Select(u => Mapear(u, admins.Contains(u.Id),
            admins.Contains(u.Id) ? Permissoes.Todas : claims.GetValueOrDefault(u.Id) ?? [])).ToList();
    }

    [HttpGet("permissoes")]
    public IReadOnlyList<string> CatalogoPermissoes() => Permissoes.Todas;

    [HttpPost]
    public async Task<ActionResult<UsuarioResponse>> Criar(CriarUsuarioRequest req)
    {
        if (ValidarPerfilEPermissoes(req.Perfil, req.Permissoes) is { } erro) return erro;

        var u = new Usuario
        {
            UserName = req.Usuario.Trim(),
            Email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim(),
            NomeCompleto = req.NomeCompleto.Trim(),
            ComissaoPercentual = Math.Round(req.ComissaoPercentual, 2),
            DeveTrocarSenha = true,
            CriadoEm = relogio.GetUtcNow().UtcDateTime,
        };

        await using var tx = await db.Database.BeginTransactionAsync();
        var r = await users.CreateAsync(u, req.SenhaTemporaria);
        if (!r.Succeeded) return ErroIdentity(r);
        r = await users.AddToRoleAsync(u, req.Perfil);
        if (!r.Succeeded) return ErroIdentity(r);
        var permissoes = PermissoesIndividuais(req.Perfil, req.Permissoes);
        if (permissoes.Count > 0)
        {
            r = await users.AddClaimsAsync(u, permissoes.Select(p => new Claim(Permissoes.TipoClaim, p)));
            if (!r.Succeeded) return ErroIdentity(r);
        }
        await auditoria.RegistrarAsync("Usuario.Criado", "Usuario", u.Id.ToString(),
            valoresNovos: new { u.UserName, u.NomeCompleto, u.Email, req.Perfil, u.ComissaoPercentual, permissoes });
        await tx.CommitAsync();

        return CreatedAtAction(nameof(Listar), Mapear(u, req.Perfil == Perfis.Administrador,
            req.Perfil == Perfis.Administrador ? Permissoes.Todas : permissoes));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UsuarioResponse>> Atualizar(Guid id, AtualizarUsuarioRequest req)
    {
        if (ValidarPerfilEPermissoes(req.Perfil, req.Permissoes) is { } erro) return erro;
        var u = await users.FindByIdAsync(id.ToString());
        if (u is null) return NotFound();

        var eraAdmin = await users.IsInRoleAsync(u, Perfis.Administrador);
        var seraAdmin = req.Perfil == Perfis.Administrador;
        var ehProprio = u.Id == UsuarioLogadoId();
        if (ehProprio && (!req.Ativo || !seraAdmin && eraAdmin))
            return Problem("Você não pode desativar nem rebaixar o próprio usuário.", statusCode: 400);
        if (eraAdmin && (!seraAdmin || !req.Ativo) && await ContarAdminsAtivosAsync() <= 1)
            return Problem("O sistema precisa de pelo menos um administrador ativo.", statusCode: 400);

        var antes = new
        {
            u.NomeCompleto, u.Email, u.Ativo, u.ComissaoPercentual, Perfil = eraAdmin ? Perfis.Administrador : Perfis.Vendedor,
            Permissoes = (await users.GetClaimsAsync(u)).Where(c => c.Type == Permissoes.TipoClaim).Select(c => c.Value).Order().ToList(),
        };

        await using var tx = await db.Database.BeginTransactionAsync();
        u.NomeCompleto = req.NomeCompleto.Trim();
        u.Email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim();
        u.Ativo = req.Ativo;
        u.ComissaoPercentual = Math.Round(req.ComissaoPercentual, 2);
        var r = await users.UpdateAsync(u);
        if (!r.Succeeded) return ErroIdentity(r);

        if (eraAdmin != seraAdmin)
        {
            await users.RemoveFromRoleAsync(u, eraAdmin ? Perfis.Administrador : Perfis.Vendedor);
            await users.AddToRoleAsync(u, req.Perfil);
        }

        var atuais = (await users.GetClaimsAsync(u)).Where(c => c.Type == Permissoes.TipoClaim).ToList();
        if (atuais.Count > 0) await users.RemoveClaimsAsync(u, atuais);
        var permissoes = PermissoesIndividuais(req.Perfil, req.Permissoes);
        if (permissoes.Count > 0)
            await users.AddClaimsAsync(u, permissoes.Select(p => new Claim(Permissoes.TipoClaim, p)));

        await users.UpdateSecurityStampAsync(u); // força renovação/encerramento da sessão do usuário
        await auditoria.RegistrarAsync("Usuario.Atualizado", "Usuario", u.Id.ToString(), antes,
            new { u.NomeCompleto, u.Email, u.Ativo, u.ComissaoPercentual, req.Perfil, permissoes });
        await tx.CommitAsync();

        return Mapear(u, seraAdmin, seraAdmin ? Permissoes.Todas : permissoes);
    }

    [HttpPost("{id:guid}/redefinir-senha")]
    public async Task<IActionResult> RedefinirSenha(Guid id, RedefinirSenhaRequest req)
    {
        var u = await users.FindByIdAsync(id.ToString());
        if (u is null) return NotFound();

        var token = await users.GeneratePasswordResetTokenAsync(u);
        var r = await users.ResetPasswordAsync(u, token, req.SenhaTemporaria);
        if (!r.Succeeded) return ErroIdentity(r);

        u.DeveTrocarSenha = true;
        await users.UpdateAsync(u);
        await users.SetLockoutEndDateAsync(u, null);
        await users.ResetAccessFailedCountAsync(u);
        await auditoria.RegistrarAsync("Usuario.SenhaRedefinida", "Usuario", u.Id.ToString());
        return NoContent();
    }

    [HttpPost("{id:guid}/redefinir-2fa")]
    public async Task<IActionResult> Redefinir2fa(Guid id)
    {
        var u = await users.FindByIdAsync(id.ToString());
        if (u is null) return NotFound();

        await users.SetTwoFactorEnabledAsync(u, false);
        await users.ResetAuthenticatorKeyAsync(u);
        await users.UpdateSecurityStampAsync(u);
        await auditoria.RegistrarAsync("Usuario.2faRedefinido", "Usuario", u.Id.ToString());
        return NoContent();
    }

    [HttpPost("{id:guid}/desbloquear")]
    public async Task<IActionResult> Desbloquear(Guid id)
    {
        var u = await users.FindByIdAsync(id.ToString());
        if (u is null) return NotFound();

        await users.SetLockoutEndDateAsync(u, null);
        await users.ResetAccessFailedCountAsync(u);
        await auditoria.RegistrarAsync("Usuario.Desbloqueado", "Usuario", u.Id.ToString());
        return NoContent();
    }

    private ObjectResult? ValidarPerfilEPermissoes(string perfil, IReadOnlyList<string>? permissoes)
    {
        if (perfil is not (Perfis.Administrador or Perfis.Vendedor))
            return Problem("Perfil inválido.", statusCode: 400);
        var invalidas = (permissoes ?? []).Except(Permissoes.Todas).ToList();
        return invalidas.Count > 0
            ? Problem("Permissões inválidas: " + string.Join(", ", invalidas), statusCode: 400)
            : null;
    }

    /// <summary>Administrador recebe tudo pelo perfil; vendedor recebe as permissões marcadas.</summary>
    private static List<string> PermissoesIndividuais(string perfil, IReadOnlyList<string>? permissoes) =>
        perfil == Perfis.Administrador ? [] : (permissoes ?? []).Distinct().Order().ToList();

    private async Task<int> ContarAdminsAtivosAsync() =>
        (await users.GetUsersInRoleAsync(Perfis.Administrador)).Count(a => a.Ativo);

    private Guid? UsuarioLogadoId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private static UsuarioResponse Mapear(Usuario u, bool admin, IReadOnlyList<string> permissoes) =>
        new(u.Id, u.NomeCompleto, u.UserName!, u.Email, admin ? Perfis.Administrador : Perfis.Vendedor, u.Ativo,
            u.TwoFactorEnabled, u.LockoutEnd > DateTimeOffset.UtcNow ? u.LockoutEnd : null, u.UltimoAcessoEm, permissoes,
            u.ComissaoPercentual);

    private ObjectResult ErroIdentity(IdentityResult r) =>
        Problem(string.Join(" ", r.Errors.Select(e => e.Description)), statusCode: 400);
}
