using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WpcErp.Domain.Financeiro;
using WpcErp.Domain.Sistema;

namespace WpcErp.IntegrationTests.Api;

[Collection(ApiCollection.Nome)]
public sealed class FinanceiroTests(ApiFixture api)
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

    private static async Task<Guid> ProdutoAsync(ClienteApi c, decimal preco, decimal custo, int estoque)
    {
        var cat = (await Json(await c.PostAsync("/api/categorias", new { nome = "Cat " + Guid.NewGuid().ToString("N")[..6] }))).GetProperty("id").GetGuid();
        return (await Json(await c.PostAsync("/api/produtos", new
        {
            sku = "F-" + Guid.NewGuid().ToString("N")[..6], nome = "Placa", categoriaId = cat, custoAquisicao = custo, precoVenda = preco,
            estoqueMinimo = 0, estoqueInicial = estoque,
        }))).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Caixa_confere_dinheiro_e_exige_caixa_aberto_para_vender_em_dinheiro()
    {
        using var c = await AdminAsync();
        var prod = await ProdutoAsync(c, preco: 50, custo: 20, estoque: 10);

        // Fecha o caixa compartilhado conferindo o valor esperado.
        var atual = await Json(await c.Http.GetAsync("/api/caixa/atual"));
        var esperado = atual.GetProperty("saldoEsperado").GetDecimal();
        var fechado = await Json(await c.PostAsync("/api/caixa/fechar", new { valorContado = esperado }));
        Assert.Equal(0m, fechado.GetProperty("diferenca").GetDecimal());

        var semCaixa = await c.PostAsync("/api/vendas", new
        {
            itens = new[] { new { produtoId = prod, quantidade = 1 } }, desconto = 0, clienteId = api.ClienteVendaId,
            pagamentos = new[] { new { forma = "Dinheiro", valor = 50, parcelas = 1 } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, semCaixa.StatusCode);
        Assert.Contains("caixa", (await Json(semCaixa)).GetProperty("detail").GetString());

        // Novo caixa: abertura 100 + venda 2×50 em dinheiro (com troco) + suprimento 30 − sangria 40 = 190.
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsync("/api/caixa/abrir", new { valorAbertura = 100 })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsync("/api/caixa/abrir", new { valorAbertura = 1 })).StatusCode);
        (await c.PostAsync("/api/vendas", new
        {
            itens = new[] { new { produtoId = prod, quantidade = 2 } }, desconto = 0, clienteId = api.ClienteVendaId,
            pagamentos = new[] { new { forma = "Dinheiro", valor = 120, parcelas = 1 } },
        })).EnsureSuccessStatusCode();
        (await c.PostAsync("/api/caixa/suprimento", new { valor = 30, descricao = "Troco do banco" })).EnsureSuccessStatusCode();
        var aposSangria = await Json(await c.PostAsync("/api/caixa/sangria", new { valor = 40, descricao = "Depósito" }));
        Assert.Equal(100m, aposSangria.GetProperty("vendasDinheiro").GetDecimal());
        Assert.Equal(190m, aposSangria.GetProperty("saldoEsperado").GetDecimal());

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsync("/api/caixa/fechar", new { valorContado = 185 })).StatusCode); // diferença sem observação
        var comQuebra = await Json(await c.PostAsync("/api/caixa/fechar", new { valorContado = 185, observacao = "Quebra de caixa" }));
        Assert.Equal(-5m, comQuebra.GetProperty("diferenca").GetDecimal());

        await api.GarantirCaixaAbertoAsync();
    }

    [Fact]
    public async Task Conta_a_pagar_parcelada_quitada_e_estornada_gera_lancamentos_inversos()
    {
        using var c = await AdminAsync();
        var criadas = (await Json(await c.PostAsync("/api/financeiro/contas-pagar", new
        {
            descricao = "Aluguel da loja", categoriaFinanceiraId = CategoriasFinanceirasPadrao.Aluguel, valor = 3000, vencimento = Hoje, parcelas = 2,
        }))).EnumerateArray().ToList();
        Assert.Equal(2, criadas.Count);
        var id = criadas[0].GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsync("/api/financeiro/contas-pagar", new
        {
            descricao = "Categoria errada", categoriaFinanceiraId = CategoriasFinanceirasPadrao.Vendas, valor = 10, vencimento = Hoje,
        })).StatusCode);

        var quitada = await Json(await c.PostAsync($"/api/financeiro/contas-pagar/{id}/quitar", new { valorPago = 1500, forma = "Pix" }));
        Assert.Equal("Quitada", quitada.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsync($"/api/financeiro/contas-pagar/{id}/quitar", new { valorPago = 1500, forma = "Pix" })).StatusCode);

        var estornada = await Json(await c.PostAsync($"/api/financeiro/contas-pagar/{id}/estornar", new { motivo = "Pago na conta errada" }));
        Assert.Equal("Aberta", estornada.GetProperty("status").GetString());

        var fluxo = await Json(await c.Http.GetAsync($"/api/financeiro/lancamentos?de={Hoje}&ate={Hoje}&categoriaId={CategoriasFinanceirasPadrao.Aluguel}"));
        Assert.Equal(1500m, fluxo.GetProperty("entradas").GetDecimal());
        Assert.Equal(1500m, fluxo.GetProperty("saidas").GetDecimal());

        var cancelada = await Json(await c.PostAsync($"/api/financeiro/contas-pagar/{criadas[1].GetProperty("id").GetGuid()}/cancelar", new { motivo = "Contrato encerrado" }));
        Assert.Equal("Cancelada", cancelada.GetProperty("status").GetString());

        var lista = await Json(await c.Http.GetAsync("/api/financeiro/contas-pagar?busca=aluguel&status=Aberta"));
        Assert.Contains(lista.GetProperty("pagina").GetProperty("itens").EnumerateArray(), i => i.GetProperty("id").GetGuid() == id);
        Assert.True(lista.GetProperty("totais").GetProperty("emAberto").GetDecimal() >= 1500m);
        Assert.Equal(HttpStatusCode.OK, (await c.Http.GetAsync("/api/financeiro/contas-receber?somenteVencidas=true&busca=x")).StatusCode);
    }

    [Fact]
    public async Task Resultado_calcula_lucro_bruto_e_liquido_sem_vendas_canceladas()
    {
        using var c = await AdminAsync();
        var antes = await Json(await c.Http.GetAsync($"/api/financeiro/resultado?de={Hoje}&ate={Hoje}"));
        var prod = await ProdutoAsync(c, preco: 100, custo: 40, estoque: 10);

        (await c.PutAsync("/api/configuracoes/taxas-cartao", new { taxas = new[] { new { forma = "Debito", parcelas = 1, percentual = 2m } } })).EnsureSuccessStatusCode();
        (await c.PostAsync("/api/vendas", new
        {
            itens = new[] { new { produtoId = prod, quantidade = 3 } }, desconto = 0, clienteId = api.ClienteVendaId,
            pagamentos = new[] { new { forma = "Debito", valor = 300, parcelas = 1 } },
        })).EnsureSuccessStatusCode();
        var cancelada = (await Json(await c.PostAsync("/api/vendas", new
        {
            itens = new[] { new { produtoId = prod, quantidade = 1 } }, desconto = 0, clienteId = api.ClienteVendaId,
            pagamentos = new[] { new { forma = "Debito", valor = 100, parcelas = 1 } },
        }))).GetProperty("id").GetGuid();
        (await c.PostAsync($"/api/vendas/{cancelada}/cancelar", new { motivo = "Desistência" })).EnsureSuccessStatusCode();
        (await c.PostAsync("/api/financeiro/lancamentos", new
        {
            tipo = "Saida", categoriaFinanceiraId = CategoriasFinanceirasPadrao.ContasConsumo, valor = 50, descricao = "Energia", forma = "Pix",
        })).EnsureSuccessStatusCode();

        var depois = await Json(await c.Http.GetAsync($"/api/financeiro/resultado?de={Hoje}&ate={Hoje}"));
        decimal D(string campo) => depois.GetProperty(campo).GetDecimal() - antes.GetProperty(campo).GetDecimal();
        Assert.Equal(300m, D("receitaLiquida"));   // a venda cancelada não conta
        Assert.Equal(120m, D("cmv"));
        Assert.Equal(180m, D("lucroBruto"));
        Assert.Equal(6m, D("taxasCartao"));
        Assert.Equal(50m, D("despesasOperacionais"));
        Assert.Equal(124m, D("lucroLiquido"));      // 180 − 6 − 50
    }

    [Fact]
    public async Task Vendedor_nao_acessa_financeiro_e_lancamento_em_categoria_automatica_e_bloqueado()
    {
        var (u, s, _) = await api.CriarUsuarioAsync(Perfis.Vendedor, Permissoes.PadraoVendedor);
        using var v = api.NovoCliente();
        (await v.LoginAsync(u, s)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await v.Http.GetAsync("/api/financeiro/contas-pagar")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await v.Http.GetAsync("/api/caixa/historico")).StatusCode); // vendedor opera o caixa

        using var c = await AdminAsync();
        var r = await c.PostAsync("/api/financeiro/lancamentos", new
        {
            tipo = "Entrada", categoriaFinanceiraId = CategoriasFinanceirasPadrao.Vendas, valor = 10, descricao = "Tentativa",
        });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }
}
