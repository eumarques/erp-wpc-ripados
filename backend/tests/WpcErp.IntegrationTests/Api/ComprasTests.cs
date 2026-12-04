using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WpcErp.Domain.Financeiro;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Persistencia;

namespace WpcErp.IntegrationTests.Api;

[Collection(ApiCollection.Nome)]
public sealed class ComprasTests(ApiFixture api)
{
    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();
    private static string Unico(string p) => p + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(api.Conexao).Options, TimeProvider.System);

    private async Task<ClienteApi> AdminAsync()
    {
        var (u, s, chave) = await api.CriarUsuarioAsync(Perfis.Administrador, com2fa: true);
        var c = api.NovoCliente();
        await c.LoginCom2faAsync(u, s, chave!);
        return c;
    }

    private static async Task<(Guid Fornecedor, Guid Produto)> PrepararAsync(ClienteApi c, int estoque, decimal custo)
    {
        var forn = (await Json(await c.PostAsync("/api/fornecedores", new { razaoSocial = Unico("Fornecedor ") }))).GetProperty("id").GetGuid();
        var cat = (await Json(await c.PostAsync("/api/categorias", new { nome = Unico("Cat ") }))).GetProperty("id").GetGuid();
        var prod = (await Json(await c.PostAsync("/api/produtos", new
        {
            sku = Unico("C-"), nome = "Placa WPC", categoriaId = cat, custoAquisicao = custo, precoVenda = 120, estoqueMinimo = 0, estoqueInicial = estoque,
        }))).GetProperty("id").GetGuid();
        return (forn, prod);
    }

    private static async Task<JsonElement> ProdutoAsync(ClienteApi c, Guid id) => await Json(await c.Http.GetAsync($"/api/produtos/{id}"));

    [Fact]
    public async Task Compra_a_prazo_da_entrada_recalcula_custo_medio_e_gera_contas_a_pagar()
    {
        using var c = await AdminAsync();
        var (forn, prod) = await PrepararAsync(c, estoque: 10, custo: 50);

        var r = await c.PostAsync("/api/compras", new
        {
            fornecedorId = forn, numeroNotaFiscal = "NF 1234", condicao = "APrazo", parcelas = 3,
            primeiroVencimento = DateOnly.FromDateTime(DateTime.Today.AddDays(30)).ToString("yyyy-MM-dd"),
            itens = new[] { new { produtoId = prod, quantidade = 30, custoUnitario = 70m } },
        });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var compra = await Json(r);
        Assert.Equal(2100m, compra.GetProperty("total").GetDecimal());
        var parcelas = compra.GetProperty("parcelas").EnumerateArray().ToList();
        Assert.Equal(3, parcelas.Count);
        Assert.Equal(2100m, parcelas.Sum(p => p.GetProperty("valor").GetDecimal()));
        Assert.All(parcelas, p => Assert.Equal("Aberta", p.GetProperty("status").GetString()));

        var p = await ProdutoAsync(c, prod);
        Assert.Equal(40, p.GetProperty("quantidadeEstoque").GetInt32());
        Assert.Equal(65m, p.GetProperty("custoAquisicao").GetDecimal());
    }

    [Fact]
    public async Task Compra_a_vista_lanca_saida_e_cancelamento_estorna_tudo()
    {
        using var c = await AdminAsync();
        var (forn, prod) = await PrepararAsync(c, estoque: 0, custo: 0);
        var compra = await Json(await c.PostAsync("/api/compras", new
        {
            fornecedorId = forn, condicao = "AVista", itens = new[] { new { produtoId = prod, quantidade = 5, custoUnitario = 40m } },
        }));
        var id = compra.GetProperty("id").GetGuid();
        Assert.Equal(5, (await ProdutoAsync(c, prod)).GetProperty("quantidadeEstoque").GetInt32());

        var cancelada = await c.PostAsync($"/api/compras/{id}/cancelar", new { motivo = "Lançada em duplicidade" });
        cancelada.EnsureSuccessStatusCode();
        Assert.Equal(0, (await ProdutoAsync(c, prod)).GetProperty("quantidadeEstoque").GetInt32());

        await using var db = Db();
        var lanc = await db.LancamentosFinanceiros.Where(l => l.OrigemId == id).ToListAsync();
        Assert.Equal(0m, lanc.Sum(l => l.Tipo == TipoLancamento.Entrada ? l.Valor : -l.Valor));
        Assert.All(await db.ContasPagar.Where(x => x.CompraId == id).ToListAsync(), x => Assert.Equal(StatusConta.Cancelada, x.Status));
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsync($"/api/compras/{id}/cancelar", new { motivo = "De novo, de novo" })).StatusCode);
    }

    [Fact]
    public async Task Nao_cancela_compra_cujas_mercadorias_ja_foram_vendidas()
    {
        using var c = await AdminAsync();
        var (forn, prod) = await PrepararAsync(c, estoque: 0, custo: 0);
        var id = (await Json(await c.PostAsync("/api/compras", new
        {
            fornecedorId = forn, itens = new[] { new { produtoId = prod, quantidade = 2, custoUnitario = 30m } },
        }))).GetProperty("id").GetGuid();
        (await c.PostAsync("/api/vendas", new
        {
            itens = new[] { new { produtoId = prod, quantidade = 2 } }, desconto = 0, clienteId = api.ClienteVendaId,
            pagamentos = new[] { new { forma = "Dinheiro", valor = 240, parcelas = 1 } },
        })).EnsureSuccessStatusCode();

        var r = await c.PostAsync($"/api/compras/{id}/cancelar", new { motivo = "Devolução ao fornecedor" });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(0, (await ProdutoAsync(c, prod)).GetProperty("quantidadeEstoque").GetInt32());
    }

    [Fact]
    public async Task Valida_fornecedor_data_futura_e_permissoes()
    {
        using var c = await AdminAsync();
        var (forn, prod) = await PrepararAsync(c, estoque: 0, custo: 0);
        var futura = await c.PostAsync("/api/compras", new
        {
            fornecedorId = forn, data = DateOnly.FromDateTime(DateTime.Today.AddDays(5)).ToString("yyyy-MM-dd"),
            itens = new[] { new { produtoId = prod, quantidade = 1, custoUnitario = 10m } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, futura.StatusCode);

        var semVencimento = await c.PostAsync("/api/compras", new
        {
            fornecedorId = forn, condicao = "APrazo", parcelas = 2, itens = new[] { new { produtoId = prod, quantidade = 1, custoUnitario = 10m } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, semVencimento.StatusCode);

        var (u, s, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, Permissoes.PadraoVendedor);
        using var vendedor = api.NovoCliente();
        (await vendedor.LoginAsync(u, s)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await vendedor.Http.GetAsync("/api/compras")).StatusCode);

        var (u2, s2, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, [Permissoes.ComprasGerenciar]);
        using var comprador = api.NovoCliente();
        (await comprador.LoginAsync(u2, s2)).EnsureSuccessStatusCode();
        var ok = await comprador.PostAsync("/api/compras", new
        {
            fornecedorId = forn, numeroNotaFiscal = "777", itens = new[] { new { produtoId = prod, quantidade = 1, custoUnitario = 10m } },
        });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var id = (await Json(ok)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Forbidden, (await comprador.PostAsync($"/api/compras/{id}/cancelar", new { motivo = "Sem permissão" })).StatusCode);
        Assert.Equal(1, (await Json(await comprador.Http.GetAsync("/api/compras?notaFiscal=777"))).GetProperty("total").GetInt32());
    }
}
