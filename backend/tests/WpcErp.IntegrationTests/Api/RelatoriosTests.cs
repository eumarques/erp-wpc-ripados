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
        object Venda(int q) => new { itens = new[] { new { produtoId = prod, quantidade = q } }, desconto = 0, clienteId = api.ClienteVendaId,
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
        Assert.StartsWith("﻿Código;Produto;", texto);
        Assert.Contains(";'" + nome + ";", texto);
        Assert.Equal(HttpStatusCode.OK, (await c.Http.GetAsync("/api/relatorios/estoque.csv")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.Http.GetAsync($"/api/relatorios/vendas.csv?de={Hoje}&ate={Hoje}")).StatusCode);
    }

    [Fact]
    public async Task Dashboard_nao_conta_acrescimo_do_credito_como_faturamento_nem_lucro()
    {
        using var c = await AdminAsync();
        (await c.PutAsync("/api/configuracoes/taxas-cartao", new
        {
            taxas = new object[]
            {
                new { forma = "Debito", parcelas = 1, percentual = 2.00m },
                new { forma = "Credito", parcelas = 1, percentual = 3.00m },
                new { forma = "Credito", parcelas = 3, percentual = 6.00m },
            },
        })).EnsureSuccessStatusCode();
        var cat = (await Json(await c.PostAsync("/api/categorias", new { nome = "Cat " + Guid.NewGuid().ToString("N")[..6] }))).GetProperty("id").GetGuid();
        var prod = (await Json(await c.PostAsync("/api/produtos", new
        {
            sku = "K-" + Guid.NewGuid().ToString("N")[..6], codigoCor = "Carvalho", categoriaId = cat,
            custoAquisicao = 30, precoVenda = 100, estoqueMinimo = 0, estoqueInicial = 5,
        }))).GetProperty("id").GetGuid();
        var antes = await Json(await c.Http.GetAsync($"/api/relatorios/dashboard?de={Hoje}&ate={Hoje}"));

        // R$ 100 no crédito 1x a 3%: o cliente paga R$ 103, mas o acréscimo só repassa a taxa.
        var venda = await Json(await c.PostAsync("/api/vendas", new
        {
            itens = new[] { new { produtoId = prod, quantidade = 1 } }, desconto = 0, clienteId = api.ClienteVendaId,
            pagamentos = new[] { new { forma = "Credito", valor = 103, parcelas = 1 } },
        }));
        Assert.Equal(103m, venda.GetProperty("total").GetDecimal());

        var d = await Json(await c.Http.GetAsync($"/api/relatorios/dashboard?de={Hoje}&ate={Hoje}"));
        decimal Delta(string campo) => d.GetProperty("atual").GetProperty(campo).GetDecimal() - antes.GetProperty("atual").GetProperty(campo).GetDecimal();
        Assert.Equal(100m, Delta("faturamento"));
        Assert.Equal(70m, Delta("lucroBruto"));
    }

    [Fact]
    public async Task Comissao_usa_percentual_do_vendedor_na_hora_da_venda_e_ignora_canceladas()
    {
        using var admin = await AdminAsync();
        var (login, senha, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, Permissoes.PadraoVendedor);
        var usuarios = await Json(await admin.Http.GetAsync("/api/usuarios"));
        var vendedor = usuarios.EnumerateArray().Single(u => u.GetProperty("usuario").GetString() == login);
        var vendedorId = vendedor.GetProperty("id").GetGuid();
        object Atualizacao(decimal comissao) => new
        {
            nomeCompleto = vendedor.GetProperty("nomeCompleto").GetString(), email = (string?)null, perfil = Perfis.Vendedor,
            ativo = true, permissoes = Permissoes.PadraoVendedor, comissaoPercentual = comissao,
        };
        var r = await admin.PutAsync($"/api/usuarios/{vendedorId}", Atualizacao(5m));
        r.EnsureSuccessStatusCode();
        Assert.Equal(5m, (await Json(r)).GetProperty("comissaoPercentual").GetDecimal());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync($"/api/usuarios/{vendedorId}", Atualizacao(150m))).StatusCode);

        var cat = (await Json(await admin.PostAsync("/api/categorias", new { nome = "Cat " + Guid.NewGuid().ToString("N")[..6] }))).GetProperty("id").GetGuid();
        var prod = (await Json(await admin.PostAsync("/api/produtos", new
        {
            sku = "C-" + Guid.NewGuid().ToString("N")[..6], codigoCor = "Imbuia", categoriaId = cat,
            custoAquisicao = 30, precoVenda = 100, estoqueMinimo = 0, estoqueInicial = 10,
        }))).GetProperty("id").GetGuid();
        object Venda() => new { itens = new[] { new { produtoId = prod, quantidade = 1 } }, desconto = 0, clienteId = api.ClienteVendaId,
            pagamentos = new[] { new { forma = "Pix", valor = 95, parcelas = 1 } } };

        using var v = api.NovoCliente();
        (await v.LoginAsync(login, senha)).EnsureSuccessStatusCode();
        (await v.PostAsync("/api/vendas", Venda())).EnsureSuccessStatusCode();
        var cancelada = (await Json(await v.PostAsync("/api/vendas", Venda()))).GetProperty("id").GetGuid();
        (await admin.PostAsync($"/api/vendas/{cancelada}/cancelar", new { motivo = "Teste de comissão" })).EnsureSuccessStatusCode();

        // Mudar o % depois não altera a comissão de vendas já feitas.
        (await admin.PutAsync($"/api/usuarios/{vendedorId}", Atualizacao(10m))).EnsureSuccessStatusCode();

        var comissoes = await Json(await admin.Http.GetAsync($"/api/relatorios/comissoes?de={Hoje}&ate={Hoje}"));
        var linha = comissoes.EnumerateArray().Single(l => l.GetProperty("vendedorId").GetGuid() == vendedorId);
        Assert.Equal(1, linha.GetProperty("vendas").GetInt32());
        Assert.Equal(95m, linha.GetProperty("totalVendido").GetDecimal());
        Assert.Equal(4.75m, linha.GetProperty("comissao").GetDecimal());

        var csv = await admin.Http.GetAsync($"/api/relatorios/comissoes.csv?de={Hoje}&ate={Hoje}");
        Assert.StartsWith("﻿Vendedor;Vendas;Total vendido;Comissão", Encoding.UTF8.GetString(await csv.Content.ReadAsByteArrayAsync()));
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
