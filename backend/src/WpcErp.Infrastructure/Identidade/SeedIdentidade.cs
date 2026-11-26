using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WpcErp.Domain.Sistema;

namespace WpcErp.Infrastructure.Identidade;

/// <summary>
/// Idempotente: garante os perfis, mantém o perfil Administrador com todas as permissões e cria o
/// primeiro administrador a partir das variáveis AdminInicial__Usuario/Email/Senha (só se não existir nenhum).
/// </summary>
public static class SeedIdentidade
{
    public static async Task ExecutarAsync(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var log = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(SeedIdentidade));

        foreach (var nome in new[] { Perfis.Administrador, Perfis.Vendedor })
            if (await roles.FindByNameAsync(nome) is null)
                Verificar(await roles.CreateAsync(new IdentityRole<Guid>(nome) { Id = Guid.CreateVersion7() }));

        var admin = (await roles.FindByNameAsync(Perfis.Administrador))!;
        var atuais = (await roles.GetClaimsAsync(admin)).Where(c => c.Type == Permissoes.TipoClaim).ToList();
        foreach (var p in Permissoes.Todas.Except(atuais.Select(c => c.Value)))
            Verificar(await roles.AddClaimAsync(admin, new Claim(Permissoes.TipoClaim, p)));
        foreach (var c in atuais.Where(c => !Permissoes.Todas.Contains(c.Value)))
            Verificar(await roles.RemoveClaimAsync(admin, c));

        if ((await users.GetUsersInRoleAsync(Perfis.Administrador)).Count > 0) return;

        var usuario = config["AdminInicial:Usuario"];
        var senha = config["AdminInicial:Senha"];
        if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(senha))
        {
            log.LogWarning("Nenhum administrador cadastrado. Defina AdminInicial__Usuario e AdminInicial__Senha.");
            return;
        }

        var novo = new Usuario
        {
            UserName = usuario,
            Email = config["AdminInicial:Email"],
            NomeCompleto = config["AdminInicial:Nome"] ?? "Administrador",
            DeveTrocarSenha = true,
            CriadoEm = DateTime.UtcNow,
        };
        Verificar(await users.CreateAsync(novo, senha));
        Verificar(await users.AddToRoleAsync(novo, Perfis.Administrador));
        log.LogInformation("Administrador inicial '{Usuario}' criado.", usuario);
    }

    private static void Verificar(IdentityResult r)
    {
        if (!r.Succeeded)
            throw new InvalidOperationException("Falha no seed de identidade: " +
                string.Join("; ", r.Errors.Select(e => e.Description)));
    }
}
