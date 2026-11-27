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
        services.AddScoped<Configuracoes.ServicoConfiguracoes>();
        services.AddScoped<Vendas.ServicoVendas>();
        services.AddScoped<Cadastros.ServicoClientes>();
        services.AddScoped<Cadastros.ServicoFornecedores>();
        services.AddScoped<Compras.ServicoCompras>();
        services.AddScoped<Financeiro.ServicoCaixa>();
        services.AddScoped<Financeiro.ServicoContas>();
        services.AddScoped<Financeiro.ServicoLancamentos>();
        services.AddScoped<Relatorios.ServicoRelatorios>();
        services.AddScoped<Auditoria.ServicoConsultaAuditoria>();
        return services;
    }
}
