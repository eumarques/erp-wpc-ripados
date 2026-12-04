using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WpcErp.Domain.Financeiro;
using WpcErp.Domain.Sistema;
using WpcErp.Infrastructure.Persistencia;

namespace WpcErp.IntegrationTests.Api;

/// <summary>
/// Estes testes alteram configurações globais (taxas/desconto PIX), por isso rodam na mesma coleção
/// (sequencial) e cada um define os valores de que precisa.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class VendasTests(ApiFixture api)
{
    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();
    private static string Unico(string prefixo) => prefixo + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(api.Conexao).Options, TimeProvider.System);

    /// <summary>Administrador com 2FA (pode tudo, inclusive configurar taxas e cancelar).</summary>
    private async Task<ClienteApi> AdminAsync()
    {
        var (u, s, chave) = await api.CriarUsuarioAsync(Perfis.Administrador, com2fa: true);
        var c = api.NovoCliente();
        await c.LoginCom2faAsync(u, s, chave!);
        (await c.PutAsync("/api/configuracoes/Vendas.DescontoPixPercentual", new { valor = "5" })).EnsureSuccessStatusCode();
        (await c.PutAsync("/api/configuracoes/taxas-cartao", new
        {
            taxas = new object[]
            {
                new { forma = "Debito", parcelas = 1, percentual = 2.00m },
                new { forma = "Credito", parcelas = 1, percentual = 3.00m },
                new { forma = "Credito", parcelas = 3, percentual = 6.00m },
            },
        })).EnsureSuccessStatusCode();
        return c;
    }

    private async Task<ClienteApi> VendedorAsync()
    {
        var (u, s, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, Permissoes.PadraoVendedor);
        var c = api.NovoCliente();
        (await c.LoginAsync(u, s)).EnsureSuccessStatusCode();
        return c;
    }

    private static async Task<Guid> CriarProdutoAsync(ClienteApi admin, decimal preco, int estoque, decimal custo = 50)
    {
        var cat = await Json(await admin.PostAsync("/api/categorias", new { nome = Unico("Cat ") }));
        var r = await admin.PostAsync("/api/produtos", new
        {
            sku = Unico("V-"), nome = "Placa WPC", categoriaId = cat.GetProperty("id").GetGuid(),
            custoAquisicao = custo, precoVenda = preco, estoqueMinimo = 0, estoqueInicial = estoque,
        });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await Json(r)).GetProperty("id").GetGuid();
    }

    private object Venda(Guid produto, int qtd, decimal desconto, params object[] pagamentos) =>
        new { itens = new[] { new { produtoId = produto, quantidade = qtd } }, desconto, pagamentos, clienteId = api.ClienteVendaId };

    private static async Task<int> EstoqueAsync(ClienteApi c, Guid produto) =>
        (await Json(await c.Http.GetAsync($"/api/produtos/{produto}"))).GetProperty("quantidadeEstoque").GetInt32();

    [Fact]
    public async Task Venda_baixa_estoque_lanca_receita_e_taxa_e_usa_o_preco_do_cadastro()
    {
        using var admin = await AdminAsync();
        var produto = await CriarProdutoAsync(admin, preco: 100, estoque: 10);
        using var vendedor = await VendedorAsync();

        var r = await vendedor.PostAsync("/api/vendas", Venda(produto, 3, 0, new { forma = "Credito", valor = 318, parcelas = 3 }));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var venda = await Json(r);
        Assert.True(venda.GetProperty("numero").GetInt64() > 0);
        // Crédito 3x com taxa de 6%: o cliente paga 300 + 18 de acréscimo; a loja recebe 300.
        Assert.Equal(318m, venda.GetProperty("total").GetDecimal());
        Assert.Equal(18m, venda.GetProperty("acrescimo").GetDecimal());
        Assert.Equal(18m, venda.GetProperty("totalTaxas").GetDecimal());
        Assert.Equal(7, await EstoqueAsync(admin, produto));

        var id = venda.GetProperty("id").GetGuid();
        await using var db = Db();
        var lancamentos = await db.LancamentosFinanceiros.Where(l => l.OrigemId == id).ToListAsync();
        Assert.Contains(lancamentos, l => l.Tipo == TipoLancamento.Entrada && l.Valor == 318 && l.CategoriaFinanceiraId == CategoriasFinanceirasPadrao.Vendas);
        Assert.Contains(lancamentos, l => l.Tipo == TipoLancamento.Saida && l.Valor == 18 && l.CategoriaFinanceiraId == CategoriasFinanceirasPadrao.TaxasCartao);
        Assert.All(lancamentos, l => Assert.Contains($"nº {venda.GetProperty("numero").GetInt64()}", l.Descricao));
        Assert.Single(await db.MovimentacoesEstoque.Where(m => m.OrigemId == id).ToListAsync());
    }

    [Fact]
    public async Task Pix_aplica_o_desconto_configurado()
    {
        using var admin = await AdminAsync();
        (await admin.PutAsync("/api/configuracoes/Vendas.DescontoPixPercentual", new { valor = "10" })).EnsureSuccessStatusCode();
        var produto = await CriarProdutoAsync(admin, preco: 200, estoque: 5);

        var sim = await Json(await admin.PostAsync("/api/vendas/simular", Venda(produto, 1, 0, new { forma = "Pix", valor = 180 })));
        Assert.Equal(20m, sim.GetProperty("descontoPix").GetDecimal());
        Assert.Empty(sim.GetProperty("pendencias").EnumerateArray());

        var venda = await Json(await admin.PostAsync("/api/vendas", Venda(produto, 1, 0, new { forma = "Pix", valor = 180 })));
        Assert.Equal(180m, venda.GetProperty("total").GetDecimal());
        Assert.Equal(20m, venda.GetProperty("descontoPix").GetDecimal());
    }

    [Fact]
    public async Task Estoque_insuficiente_bloqueia_a_venda_sem_gravar_nada()
    {
        using var admin = await AdminAsync();
        var produto = await CriarProdutoAsync(admin, preco: 50, estoque: 2);
        using var vendedor = await VendedorAsync();

        var sim = await Json(await vendedor.PostAsync("/api/vendas/simular", Venda(produto, 3, 0, new { forma = "Dinheiro", valor = 150 })));
        Assert.NotEmpty(sim.GetProperty("avisos").EnumerateArray());

        var r = await vendedor.PostAsync("/api/vendas", Venda(produto, 3, 0, new { forma = "Dinheiro", valor = 150 }));
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(2, await EstoqueAsync(admin, produto));
    }

    [Fact]
    public async Task Vendedor_nao_concede_desconto_acima_do_limite_mas_admin_sim()
    {
        using var admin = await AdminAsync();
        var produto = await CriarProdutoAsync(admin, preco: 100, estoque: 5);
        using var vendedor = await VendedorAsync();

        // 100 − 30 = 70; desconto PIX 5% = 3,50 → 66,50
        var negado = await vendedor.PostAsync("/api/vendas", Venda(produto, 1, 30, new { forma = "Pix", valor = 66.50m }));
        Assert.Equal(HttpStatusCode.BadRequest, negado.StatusCode);

        var ok = await admin.PostAsync("/api/vendas", Venda(produto, 1, 30, new { forma = "Pix", valor = 66.50m }));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        await using var db = Db();
        var id = (await Json(ok)).GetProperty("id").GetGuid().ToString();
        Assert.True(await db.LogsAuditoria.AnyAsync(l => l.Acao == "Venda.DescontoAcimaLimite" && l.EntidadeId == id));
    }

    [Fact]
    public async Task Api_recusa_pagamento_misto_e_desconto_fora_do_pix()
    {
        using var admin = await AdminAsync();
        var produto = await CriarProdutoAsync(admin, preco: 100, estoque: 5);
        var mista = await admin.PostAsync("/api/vendas", Venda(produto, 1, 0,
            new { forma = "Pix", valor = 50 }, new { forma = "Debito", valor = 50 }));
        Assert.Equal(HttpStatusCode.BadRequest, mista.StatusCode);
        var descontoCartao = await admin.PostAsync("/api/vendas", Venda(produto, 1, 5, new { forma = "Credito", valor = 95 }));
        Assert.Equal(HttpStatusCode.BadRequest, descontoCartao.StatusCode);
        Assert.Equal(5, await EstoqueAsync(admin, produto));
    }

    [Fact]
    public async Task Cancelamento_estorna_estoque_e_financeiro_e_nao_pode_repetir()
    {
        using var admin = await AdminAsync();
        var produto = await CriarProdutoAsync(admin, preco: 80, estoque: 4);
        var venda = await Json(await admin.PostAsync("/api/vendas", Venda(produto, 2, 0,
            new { forma = "Dinheiro", valor = 200 })));
        var id = venda.GetProperty("id").GetGuid();
        Assert.Equal(40m, venda.GetProperty("pagamentos").EnumerateArray().Single(p => p.GetProperty("forma").GetString() == "Dinheiro")
            .GetProperty("troco").GetDecimal());
        Assert.Equal(2, await EstoqueAsync(admin, produto));

        using var vendedor = await VendedorAsync();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await vendedor.PostAsync($"/api/vendas/{id}/cancelar", new { motivo = "Cliente desistiu" })).StatusCode);

        var cancelada = await admin.PostAsync($"/api/vendas/{id}/cancelar", new { motivo = "Cliente desistiu" });
        cancelada.EnsureSuccessStatusCode();
        Assert.Equal("Cancelada", (await Json(cancelada)).GetProperty("status").GetString());
        Assert.Equal(4, await EstoqueAsync(admin, produto));

        await using var db = Db();
        var lanc = await db.LancamentosFinanceiros.Where(l => l.OrigemId == id).ToListAsync();
        var saldo = lanc.Sum(l => l.Tipo == TipoLancamento.Entrada ? l.Valor : -l.Valor);
        Assert.Equal(0m, saldo); // receita totalmente estornada

        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsync($"/api/vendas/{id}/cancelar", new { motivo = "Segunda vez" })).StatusCode);
        Assert.Equal(4, await EstoqueAsync(admin, produto));
    }

    [Fact]
    public async Task Cancelamentos_simultaneos_estornam_uma_unica_vez()
    {
        using var admin = await AdminAsync();
        var produto = await CriarProdutoAsync(admin, preco: 10, estoque: 3);
        var id = (await Json(await admin.PostAsync("/api/vendas", Venda(produto, 3, 0, new { forma = "Dinheiro", valor = 30 }))))
            .GetProperty("id").GetGuid();
        await admin.ObterTokenXsrfAsync();

        var respostas = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => admin.PostAsync($"/api/vendas/{id}/cancelar", new { motivo = "Teste de concorrência" })));
        Assert.Equal(1, respostas.Count(r => r.IsSuccessStatusCode));
        Assert.Equal(3, await EstoqueAsync(admin, produto));
    }

    [Fact]
    public async Task Duas_vendas_simultaneas_da_ultima_unidade_apenas_uma_conclui()
    {
        using var admin = await AdminAsync();
        var produto = await CriarProdutoAsync(admin, preco: 10, estoque: 1);
        await admin.ObterTokenXsrfAsync();

        var respostas = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => admin.PostAsync("/api/vendas", Venda(produto, 1, 0, new { forma = "Dinheiro", valor = 10 }))));
        Assert.Equal(1, respostas.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(0, await EstoqueAsync(admin, produto));
    }

    [Fact]
    public async Task Taxa_nao_configurada_impede_a_venda_no_cartao()
    {
        using var admin = await AdminAsync();
        var produto = await CriarProdutoAsync(admin, preco: 100, estoque: 2);
        var r = await admin.PostAsync("/api/vendas", Venda(produto, 1, 0, new { forma = "Credito", valor = 100, parcelas = 5 }));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("não configurada", (await Json(r)).GetProperty("detail").GetString());
        Assert.Equal(2, await EstoqueAsync(admin, produto));
    }

    [Fact]
    public async Task Historico_filtra_por_status_e_vendedor_nao_altera_configuracoes()
    {
        using var admin = await AdminAsync();
        var produto = await CriarProdutoAsync(admin, preco: 10, estoque: 5);
        var venda = await Json(await admin.PostAsync("/api/vendas", Venda(produto, 1, 0, new { forma = "Dinheiro", valor = 10 })));
        var numero = venda.GetProperty("numero").GetInt64();

        var lista = await Json(await admin.Http.GetAsync($"/api/vendas?numero={numero}&status=Concluida"));
        var item = Assert.Single(lista.GetProperty("itens").EnumerateArray());
        Assert.Equal(1, item.GetProperty("quantidadeItens").GetInt32());
        Assert.False(string.IsNullOrEmpty(item.GetProperty("vendedorNome").GetString()));

        using var vendedor = await VendedorAsync();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await vendedor.PutAsync("/api/configuracoes/Vendas.DescontoPixPercentual", new { valor = "50" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PutAsync("/api/configuracoes/Vendas.DescontoPixPercentual", new { valor = "150" })).StatusCode);
    }

    [Fact]
    public async Task Venda_exige_cliente_e_venda_antiga_sem_cliente_pode_ser_vinculada_uma_vez()
    {
        using var admin = await AdminAsync();
        var produto = await CriarProdutoAsync(admin, preco: 10, estoque: 5);
        var semCliente = new
        {
            itens = new[] { new { produtoId = produto, quantidade = 1 } }, desconto = 0,
            pagamentos = new[] { new { forma = "Dinheiro", valor = 10, parcelas = 1 } },
        };

        var sim = await Json(await admin.PostAsync("/api/vendas/simular", semCliente));
        Assert.Contains("Selecione o cliente da venda.", sim.GetProperty("pendencias").EnumerateArray().Select(p => p.GetString()));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/vendas", semCliente)).StatusCode);
        Assert.Equal(5, await EstoqueAsync(admin, produto)); // nada foi gravado

        // Simula uma venda antiga (de antes da regra) sem cliente.
        var id = (await Json(await admin.PostAsync("/api/vendas", Venda(produto, 1, 0, new { forma = "Dinheiro", valor = 10 }))))
            .GetProperty("id").GetGuid();
        await using (var db = Db())
            await db.Vendas.Where(v => v.Id == id).ExecuteUpdateAsync(s => s.SetProperty(v => v.ClienteId, (Guid?)null));

        using var vendedor = await VendedorAsync();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await vendedor.PostAsync($"/api/vendas/{id}/cliente", new { clienteId = api.ClienteVendaId })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsync($"/api/vendas/{id}/cliente", new { clienteId = Guid.NewGuid() })).StatusCode);

        var vinculada = await Json(await admin.PostAsync($"/api/vendas/{id}/cliente", new { clienteId = api.ClienteVendaId }));
        Assert.Equal(api.ClienteVendaId, vinculada.GetProperty("clienteId").GetGuid());
        Assert.Equal(4, await EstoqueAsync(admin, produto)); // estoque não muda
        Assert.Equal(HttpStatusCode.BadRequest, // não troca cliente já informado
            (await admin.PostAsync($"/api/vendas/{id}/cliente", new { clienteId = api.ClienteVendaId })).StatusCode);
        await using (var db = Db())
            Assert.True(await db.LogsAuditoria.AnyAsync(l => l.Acao == "Venda.ClienteVinculado" && l.EntidadeId == id.ToString()));
    }
}
