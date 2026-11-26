using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WpcErp.Application.Comum;
using WpcErp.Infrastructure.Auditoria;
using WpcErp.Infrastructure.Identidade;
using WpcErp.Infrastructure.Persistencia;

namespace WpcErp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfraestrutura(this IServiceCollection services, IConfiguration config)
    {
        var conexao = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "Connection string 'Default' não configurada (variável de ambiente ConnectionStrings__Default).");

        services.AddSingleton(TimeProvider.System);
        // Sem retry automático: operações de estoque/financeiro usam transações explícitas.
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(conexao));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IAuditoria, ServicoAuditoria>();

        services.AddIdentityCore<Usuario>(o =>
            {
                o.Password.RequiredLength = 10;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = true;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
                o.User.RequireUniqueEmail = false; // e-mail é opcional para vendedores
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddClaimsPrincipalFactory<FabricaClaimsUsuario>()
            .AddErrorDescriber<MensagensIdentidade>();

        return services;
    }
}
