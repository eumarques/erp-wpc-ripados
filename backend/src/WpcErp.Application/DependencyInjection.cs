using Microsoft.Extensions.DependencyInjection;
using WpcErp.Application.Estoque;
using WpcErp.Application.Produtos;

namespace WpcErp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddAplicacao(this IServiceCollection services)
    {
        services.AddScoped<ServicoEstoque>();
        services.AddScoped<ServicoProdutos>();
        services.AddScoped<ServicoCategorias>();
        return services;
    }
}
