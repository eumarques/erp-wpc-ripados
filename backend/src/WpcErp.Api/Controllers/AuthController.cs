using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WpcErp.Api.Contratos;
using WpcErp.Api.Seguranca;
using WpcErp.Application.Comum;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Identidade;

namespace WpcErp.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    SignInManager<Usuario> signIn,
    UserManager<Usuario> users,
    IAuditoria auditoria,
    PoliticaDoisFatores doisFatores,
    TimeProvider relogio) : ControllerBase
{
    private const string MsgFalha = "Usuário ou senha inválidos, ou acesso temporariamente bloqueado.";

    [HttpGet("eu")]
    [AllowAnonymous]
    public async Task<SessaoResponse> Eu()
    {
        if (User.Identity?.IsAuthenticated != true) return new SessaoResponse(false);
        var u = await users.GetUserAsync(User);
        if (u is null) return new SessaoResponse(false);

        var admin = User.IsInRole(Perfis.Administrador);
        return new SessaoResponse(
            Autenticado: true,
            Id: u.Id,
            Nome: u.NomeCompleto,
            Usuario: u.UserName,
            Perfil: admin ? Perfis.Administrador : Perfis.Vendedor,
            Permissoes: User.FindAll(Permissoes.TipoClaim).Select(c => c.Value).Distinct().Order().ToList(),
            DoisFatoresAtivo: u.TwoFactorEnabled,
            ExigeTrocarSenha: u.DeveTrocarSenha,
            ExigeConfigurar2fa: doisFatores.PendenteParaAdmin(User));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(SegurancaExtensions.PoliticaLimiteLogin)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest req)
    {
        var u = await users.FindByNameAsync(req.Usuario.Trim());
        if (u is null || !u.Ativo)
        {
            await auditoria.RegistrarAsync("Login.Falha", "Usuario", u?.Id.ToString(), valoresNovos: new { usuario = req.Usuario });
            return Problem(MsgFalha, statusCode: 401);
        }

        var r = await signIn.PasswordSignInAsync(u, req.Senha, isPersistent: false, lockoutOnFailure: true);
        if (r.RequiresTwoFactor) return new LoginResponse("requer2fa");
        if (!r.Succeeded)
        {
            await auditoria.RegistrarAsync(r.IsLockedOut ? "Login.Bloqueado" : "Login.Falha", "Usuario", u.Id.ToString());
            return Problem(MsgFalha, statusCode: 401);
        }

        await RegistrarAcessoAsync(u);
        return new LoginResponse("ok");
    }

    [HttpPost("login/2fa")]
    [AllowAnonymous]
    [EnableRateLimiting(SegurancaExtensions.PoliticaLimiteLogin)]
    public async Task<ActionResult<LoginResponse>> Login2fa(CodigoRequest req)
    {
        var u = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (u is null) return Problem("Sessão de login expirada. Entre novamente.", statusCode: 401);

        var codigo = new string(req.Codigo.Where(char.IsDigit).ToArray());
        var r = await signIn.TwoFactorAuthenticatorSignInAsync(codigo, isPersistent: false, rememberClient: false);
        return await ConcluirSegundoFatorAsync(u, r, "Login.2fa");
    }

    [HttpPost("login/recuperacao")]
    [AllowAnonymous]
    [EnableRateLimiting(SegurancaExtensions.PoliticaLimiteLogin)]
    public async Task<ActionResult<LoginResponse>> LoginRecuperacao(CodigoRequest req)
    {
        var u = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (u is null) return Problem("Sessão de login expirada. Entre novamente.", statusCode: 401);

        var r = await signIn.TwoFactorRecoveryCodeSignInAsync(req.Codigo.Replace(" ", ""));
        return await ConcluirSegundoFatorAsync(u, r, "Login.CodigoRecuperacao");
    }

    [HttpPost("logout")]
    [Authorize(Policy = Politicas.SomenteAutenticado)]
    public async Task<IActionResult> Logout()
    {
        await auditoria.RegistrarAsync("Logout", "Usuario", User.FindFirstValue(ClaimTypes.NameIdentifier));
        await signIn.SignOutAsync();
        return NoContent();
    }

    private async Task<ActionResult<LoginResponse>> ConcluirSegundoFatorAsync(Usuario u, Microsoft.AspNetCore.Identity.SignInResult r, string acao)
    {
        if (!r.Succeeded || !u.Ativo)
        {
            if (r.Succeeded) await signIn.SignOutAsync();
            await auditoria.RegistrarAsync(r.IsLockedOut ? "Login.Bloqueado" : acao + ".Falha", "Usuario", u.Id.ToString());
            return Problem("Código inválido ou acesso temporariamente bloqueado.", statusCode: 401);
        }
        await RegistrarAcessoAsync(u, acao);
        return new LoginResponse("ok");
    }

    private async Task RegistrarAcessoAsync(Usuario u, string acao = "Login")
    {
        u.UltimoAcessoEm = relogio.GetUtcNow().UtcDateTime;
        await users.UpdateAsync(u);
        await auditoria.RegistrarAsync(acao, "Usuario", u.Id.ToString());
    }
}
