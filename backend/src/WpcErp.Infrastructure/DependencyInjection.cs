using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
        return services;
    }
}
