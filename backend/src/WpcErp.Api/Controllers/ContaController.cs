using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using WpcErp.Api.Contratos;
using WpcErp.Api.Seguranca;
using WpcErp.Application.Comum;
using WpcErp.Infrastructure.Identidade;

namespace WpcErp.Api.Controllers;

/// <summary>Operações do próprio usuário. Liberadas mesmo com pendência de senha/2FA.</summary>
[ApiController]
[Route("api/conta")]
[Authorize(Policy = Politicas.SomenteAutenticado)]
public sealed class ContaController(
    SignInManager<Usuario> signIn,
    UserManager<Usuario> users,
    IAuditoria auditoria) : ControllerBase
{
    private const string Emissor = "WPC Ripados ERP";

    [HttpPost("alterar-senha")]
    public async Task<IActionResult> AlterarSenha(AlterarSenhaRequest req)
    {
        var u = await users.GetUserAsync(User);
        if (u is null) return Unauthorized();
        if (req.NovaSenha == req.SenhaAtual)
            return Problem("A nova senha deve ser diferente da atual.", statusCode: 400);

        var r = await users.ChangePasswordAsync(u, req.SenhaAtual, req.NovaSenha);
        if (!r.Succeeded) return ErroIdentity(r);

        u.DeveTrocarSenha = false;
        await users.UpdateAsync(u);
        await RenovarSessaoAsync(u);
        await auditoria.RegistrarAsync("Senha.Alterada", "Usuario", u.Id.ToString());
        return NoContent();
    }

    [HttpGet("2fa")]
    public async Task<ActionResult<Configuracao2faResponse>> Obter2fa()
    {
        var u = await users.GetUserAsync(User);
        if (u is null) return Unauthorized();
        if (u.TwoFactorEnabled) return new Configuracao2faResponse(true, null, null);

        var chave = await users.GetAuthenticatorKeyAsync(u);
        if (string.IsNullOrEmpty(chave))
        {
            await users.ResetAuthenticatorKeyAsync(u);
            chave = await users.GetAuthenticatorKeyAsync(u);
        }

        var uri = $"otpauth://totp/{UrlEncoder.Default.Encode(Emissor)}:{UrlEncoder.Default.Encode(u.UserName!)}" +
                  $"?secret={chave}&issuer={UrlEncoder.Default.Encode(Emissor)}&digits=6";
        return new Configuracao2faResponse(false, FormatarChave(chave!), uri);
    }

    [HttpPost("2fa/ativar")]
    public async Task<ActionResult<CodigosRecuperacaoResponse>> Ativar2fa(CodigoRequest req)
    {
        var u = await users.GetUserAsync(User);
        if (u is null) return Unauthorized();
        if (u.TwoFactorEnabled) return Problem("A autenticação em dois fatores já está ativa.", statusCode: 400);

        var codigo = new string(req.Codigo.Where(char.IsDigit).ToArray());
        var valido = await users.VerifyTwoFactorTokenAsync(u, users.Options.Tokens.AuthenticatorTokenProvider, codigo);
        if (!valido) return Problem("Código inválido. Confira o horário do celular e tente novamente.", statusCode: 400);

        await users.SetTwoFactorEnabledAsync(u, true);
        var codigos = (await users.GenerateNewTwoFactorRecoveryCodesAsync(u, 10))!.ToList();

        // O usuário acabou de comprovar o segundo fator: a sessão passa a ser MFA.
        await signIn.SignInWithClaimsAsync(u, isPersistent: false,
            [new Claim(ClaimsErp.MetodoAutenticacao, ClaimsErp.Mfa)]);
        await auditoria.RegistrarAsync("2fa.Ativado", "Usuario", u.Id.ToString());
        return new CodigosRecuperacaoResponse(codigos);
    }

    private async Task RenovarSessaoAsync(Usuario u)
    {
        var claimsExtras = User.FindAll(ClaimsErp.MetodoAutenticacao).ToList();
        await signIn.SignInWithClaimsAsync(u, isPersistent: false, claimsExtras);
    }

    private static string FormatarChave(string chave) =>
        string.Join(' ', Enumerable.Range(0, (chave.Length + 3) / 4)
            .Select(i => chave.Substring(i * 4, Math.Min(4, chave.Length - i * 4)))).ToLowerInvariant();

    private ObjectResult ErroIdentity(IdentityResult r) =>
        Problem(string.Join(" ", r.Errors.Select(e => e.Description)), statusCode: 400);
}
