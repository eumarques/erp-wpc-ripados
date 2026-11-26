using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using WpcErp.Domain.Sistema;

namespace WpcErp.IntegrationTests.Api;

[Collection(ApiCollection.Nome)]
public sealed class RelatoriosTests(ApiFixture api)
{
    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();
    private static string Hoje => DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");

    private async Task<ClienteApi> AdminAsync()
    {
        var (u, s, chave) = await api.CriarUsuarioAsync(Perfis.Administrador, com2fa: true);
        var c = api.NovoCliente();
        await c.LoginCom2faAsync(u, s, chave!);
        return c;
    }

    [Fact]
    public async Task Dashboard_soma_somente_vendas_concluidas_e_monta_serie_e_rankings()
    {
        using var c = await AdminAsync();
        var antes = await Json(await c.Http.GetAsync($"/api/relatorios/dashboard?de={Hoje}&ate={Hoje}"));

        var cat = (await Json(await c.PostAsync("/api/categorias", new { nome = "Cat " + Guid.NewGuid().ToString("N")[..6] }))).GetProperty("id").GetGuid();
        var nome = "=Produto perigoso " + Guid.NewGuid().ToString("N")[..4];
        var prod = (await Json(await c.PostAsync("/api/produtos", new
        {
            sku = "R-" + Guid.NewGuid().ToString("N")[..6], nome, categoriaId = cat, custoAquisicao = 30, precoVenda = 100, estoqueMinimo = 0, estoqueInicial = 10,
        }))).GetProperty("id").GetGuid();
        object Venda(int q) => new { itens = new[] { new { produtoId = prod, quantidade = q } }, desconto = 0,
            pagamentos = new[] { new { forma = "Pix", valor = 95 * q, parcelas = 1 } } };
        (await c.PostAsync("/api/vendas", Venda(2))).EnsureSuccessStatusCode();
        var cancelada = (await Json(await c.PostAsync("/api/vendas", Venda(1)))).GetProperty("id").GetGuid();
        (await c.PostAsync($"/api/vendas/{cancelada}/cancelar", new { motivo = "Teste de relatório" })).EnsureSuccessStatusCode();

        var d = await Json(await c.Http.GetAsync($"/api/relatorios/dashboard?de={Hoje}&ate={Hoje}"));
        decimal Delta(string campo) => d.GetProperty("atual").GetProperty(campo).GetDecimal() - antes.GetProperty("atual").GetProperty(campo).GetDecimal();
        Assert.Equal(190m, Delta("faturamento"));
        Assert.Equal(1m, Delta("vendas"));
        Assert.Equal(130m, Delta("lucroBruto"));
        Assert.Single(d.GetProperty("serie").EnumerateArray());
        Assert.Contains(d.GetProperty("topProdutos").EnumerateArray(), p => p.GetProperty("rotulo").GetString() == nome);
        Assert.Contains(d.GetProperty("formasPagamento").EnumerateArray(), f => f.GetProperty("rotulo").GetString() == "PIX");

        // CSV: BOM, separador ";" e fórmula neutralizada (proteção contra CSV injection).
        var csv = await c.Http.GetAsync($"/api/relatorios/produtos-vendidos.csv?de={Hoje}&ate={Hoje}");
        var bytes = await csv.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Take(3).SequenceEqual(Encoding.UTF8.GetPreamble()));
        var texto = Encoding.UTF8.GetString(bytes);
        Assert.StartsWith("﻿SKU;Produto;", texto);
        Assert.Contains(";'" + nome + ";", texto);
        Assert.Equal(HttpStatusCode.OK, (await c.Http.GetAsync("/api/relatorios/estoque.csv")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.Http.GetAsync($"/api/relatorios/vendas.csv?de={Hoje}&ate={Hoje}")).StatusCode);
    }

    [Fact]
    public async Task Relatorios_exigem_permissao_e_periodo_valido()
    {
        var (u, s, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, Permissoes.PadraoVendedor);
        using var v = api.NovoCliente();
        (await v.LoginAsync(u, s)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await v.Http.GetAsync($"/api/relatorios/dashboard?de={Hoje}&ate={Hoje}")).StatusCode);

        using var c = await AdminAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Http.GetAsync("/api/relatorios/dashboard?de=2026-02-01&ate=2026-01-01")).StatusCode);
    }
}
