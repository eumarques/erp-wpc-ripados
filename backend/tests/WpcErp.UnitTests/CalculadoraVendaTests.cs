using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Vendas;

namespace WpcErp.UnitTests;

public sealed class CalculadoraVendaTests
{
    private static readonly ParametrosVenda Parametros = new(
        DescontoPixPercentual: 5, DescontoMaximoVendedorPercentual: 10, MaximoParcelasCredito: 12,
        TaxasCartao: new Dictionary<(FormaPagamento, int), decimal>
        {
            [(FormaPagamento.Debito, 1)] = 1.99m,
            [(FormaPagamento.Credito, 1)] = 3.49m,
            [(FormaPagamento.Credito, 3)] = 5.99m,
        });

    private static Produto P(decimal preco, decimal custo = 0, bool ativo = true) =>
        new() { Sku = "SKU" + Guid.NewGuid().ToString("N")[..4], Nome = "Produto", PrecoVenda = preco, CustoAquisicao = custo, Ativo = ativo };

    private static ResultadoVenda Calcular(IReadOnlyList<ItemSolicitado> itens, decimal desconto,
        params PagamentoSolicitado[] pagamentos) =>
        CalculadoraVenda.Calcular(itens, desconto, pagamentos, Parametros, podeDescontoAcimaLimite: false);

    [Fact]
    public void Calcula_subtotal_custo_e_aceita_pagamento_exato()
    {
        var r = Calcular([new(P(100, 60), 2), new(P(15.50m, 7), 3)], 0, new PagamentoSolicitado(FormaPagamento.Dinheiro, 246.50m));
        Assert.True(r.Valido, string.Join(";", r.Pendencias));
        Assert.Equal(246.50m, r.Subtotal);
        Assert.Equal(246.50m, r.Total);
        Assert.Equal(141m, r.CustoTotal);
        Assert.Equal(0, r.Troco);
    }

    [Fact]
    public void Desconto_pix_so_vale_quando_todo_o_pagamento_e_pix()
    {
        var itens = new List<ItemSolicitado> { new(P(200), 1) };

        var pix = Calcular(itens, 0, new PagamentoSolicitado(FormaPagamento.Pix, 190));
        Assert.True(pix.Valido, string.Join(";", pix.Pendencias));
        Assert.Equal(10, pix.DescontoPix);
        Assert.Equal(190, pix.Total);

        var misto = Calcular(itens, 0, new PagamentoSolicitado(FormaPagamento.Pix, 100), new PagamentoSolicitado(FormaPagamento.Dinheiro, 100));
        Assert.Equal(0, misto.DescontoPix);
        Assert.Equal(200, misto.Total);
        Assert.Equal(190, misto.TotalSePix); // informativo para o PDV
    }

    [Fact]
    public void Desconto_pix_e_opcional_sem_ele_o_pix_paga_o_valor_cheio()
    {
        var itens = new List<ItemSolicitado> { new(P(200), 1) };
        var r = CalculadoraVenda.Calcular(itens, 0, [new PagamentoSolicitado(FormaPagamento.Pix, 200)], Parametros,
            podeDescontoAcimaLimite: false, aplicarDescontoPix: false);
        Assert.True(r.Valido, string.Join(";", r.Pendencias));
        Assert.Equal(0, r.DescontoPix);
        Assert.Equal(200, r.Total);
        Assert.Equal(190, r.TotalSePix); // o PDV ainda mostra quanto ficaria com o desconto
    }

    [Fact]
    public void Desconto_pix_incide_apos_o_desconto_manual_e_e_configuravel()
    {
        var parametros = Parametros with { DescontoPixPercentual = 10 };
        var r = CalculadoraVenda.Calcular([new(P(100), 1)], 10, [new(FormaPagamento.Pix, 81)], parametros, false);
        Assert.True(r.Valido, string.Join(";", r.Pendencias));
        Assert.Equal(9, r.DescontoPix);   // 10% de 90
        Assert.Equal(81, r.Total);
    }

    [Fact]
    public void Desconto_acima_do_limite_exige_permissao()
    {
        var itens = new List<ItemSolicitado> { new(P(100), 1) };
        // 100 − 15 = 85; PIX 5% = 4,25 → 80,75
        var semPermissao = Calcular(itens, 15, new PagamentoSolicitado(FormaPagamento.Pix, 80.75m));
        Assert.Contains(semPermissao.Pendencias, p => p.Contains("limite"));

        var comPermissao = CalculadoraVenda.Calcular(itens, 15, [new(FormaPagamento.Pix, 80.75m)], Parametros, podeDescontoAcimaLimite: true);
        Assert.True(comPermissao.Valido, string.Join(";", comPermissao.Pendencias));
        Assert.Equal(80.75m, comPermissao.Total);
    }

    [Fact]
    public void Dinheiro_gera_troco_e_cartao_nao_pode_exceder_o_total()
    {
        var itens = new List<ItemSolicitado> { new(P(100), 1) };
        var troco = Calcular(itens, 0, new PagamentoSolicitado(FormaPagamento.Dinheiro, 120));
        Assert.True(troco.Valido, string.Join(";", troco.Pendencias));
        Assert.Equal(20, troco.Troco);
        var dinheiro = Assert.Single(troco.Pagamentos);
        Assert.Equal((100m, 20m), (dinheiro.Valor, dinheiro.Troco));

        var excesso = Calcular(itens, 0, new PagamentoSolicitado(FormaPagamento.Credito, 120));
        Assert.Contains(excesso.Pendencias, p => p.Contains("ultrapassar"));
    }

    [Fact]
    public void Pagamento_incompleto_informa_quanto_falta()
    {
        var r = Calcular([new(P(100), 1)], 0, new PagamentoSolicitado(FormaPagamento.Pix, 40));
        Assert.False(r.Valido);
        Assert.Equal(55, r.Restante); // total com desconto PIX: 95
    }

    [Fact]
    public void Taxa_da_maquininha_e_calculada_por_forma_e_parcelas()
    {
        // Crédito: taxa repassada ao cliente como acréscimo; a loja recebe o valor dos produtos.
        var semAcrescimo = Calcular([new(P(300), 1)], 0, new PagamentoSolicitado(FormaPagamento.Credito, 300, 3));
        Assert.Contains(semAcrescimo.Pendencias, x => x.Contains("Faltam"));

        var r = Calcular([new(P(300), 1)], 0, new PagamentoSolicitado(FormaPagamento.Credito, 317.97m, 3));
        Assert.True(r.Valido, string.Join(";", r.Pendencias));
        Assert.Equal((17.97m, 317.97m), (r.Acrescimo, r.Total));
        var p = Assert.Single(r.Pagamentos);
        Assert.Equal((5.99m, 17.97m, 300m), (p.TaxaPercentual, p.ValorTaxa, p.ValorLiquido));
        Assert.Equal(17.97m, r.TotalTaxas);

        // Débito: taxa continua por conta da loja, sem acréscimo.
        var debito = Calcular([new(P(100), 1)], 0, new PagamentoSolicitado(FormaPagamento.Debito, 100));
        Assert.Equal((0m, 100m), (debito.Acrescimo, debito.Total));
        Assert.Equal(1.99m, Assert.Single(debito.Pagamentos).ValorTaxa);
    }

    [Fact]
    public void Parcelamento_sem_taxa_configurada_ou_fora_do_limite_e_pendencia()
    {
        var semTaxa = Calcular([new(P(300), 1)], 0, new PagamentoSolicitado(FormaPagamento.Credito, 300, 2));
        Assert.Contains(semTaxa.Pendencias, p => p.Contains("não configurada"));

        var demais = Calcular([new(P(300), 1)], 0, new PagamentoSolicitado(FormaPagamento.Credito, 300, 13));
        Assert.Contains(demais.Pendencias, p => p.Contains("entre 1 e 12"));

        var pixParcelado = Calcular([new(P(300), 1)], 0, new PagamentoSolicitado(FormaPagamento.Pix, 285, 2));
        Assert.Contains(pixParcelado.Pendencias, p => p.Contains("não aceita parcelamento"));
    }

    [Fact]
    public void Venda_aceita_uma_unica_forma_de_pagamento()
    {
        var itens = new List<ItemSolicitado> { new(P(100), 1) };
        var mista = Calcular(itens, 0, new PagamentoSolicitado(FormaPagamento.Debito, 60), new PagamentoSolicitado(FormaPagamento.Dinheiro, 40));
        Assert.Contains("A venda aceita somente uma forma de pagamento.", mista.Pendencias);
        var duasPix = Calcular(itens, 0, new PagamentoSolicitado(FormaPagamento.Pix, 50), new PagamentoSolicitado(FormaPagamento.Pix, 45));
        Assert.Contains("A venda aceita somente uma forma de pagamento.", duasPix.Pendencias);
    }

    [Theory]
    [InlineData(FormaPagamento.Dinheiro)]
    [InlineData(FormaPagamento.Debito)]
    [InlineData(FormaPagamento.Credito)]
    public void Desconto_manual_so_no_pix(FormaPagamento forma)
    {
        var itens = new List<ItemSolicitado> { new(P(100), 1) };
        var r = Calcular(itens, 5, new PagamentoSolicitado(forma, 95));
        Assert.Contains("Desconto só é permitido no pagamento em PIX.", r.Pendencias);
        Assert.Equal(0, r.DescontoPix);

        var pix = Calcular(itens, 5, new PagamentoSolicitado(FormaPagamento.Pix, 90.25m));
        Assert.True(pix.Valido, string.Join(";", pix.Pendencias));
    }

    [Fact]
    public void Rateio_do_desconto_fecha_exatamente_com_o_total()
    {
        var itens = new List<ItemSolicitado> { new(P(33.33m), 1), new(P(33.33m), 1), new(P(33.34m), 1) };
        // 100 − 10 = 90; PIX 5% = 4,50 → desconto total 14,50
        var r = Calcular(itens, 10, new PagamentoSolicitado(FormaPagamento.Pix, 85.50m));
        Assert.True(r.Valido, string.Join(";", r.Pendencias));
        Assert.Equal(14.50m, r.Itens.Sum(i => i.Desconto));
        Assert.Equal(r.Total, r.Itens.Sum(i => i.Total));
        Assert.All(r.Itens, i => Assert.True(i.Desconto >= 0));
    }

    [Fact]
    public void Produto_inativo_nao_pode_ser_vendido()
    {
        var r = Calcular([new(P(10, ativo: false), 1)], 0, new PagamentoSolicitado(FormaPagamento.Dinheiro, 10));
        Assert.Contains(r.Pendencias, p => p.Contains("inativo"));
    }

    [Fact]
    public void Erros_estruturais_lancam_excecao()
    {
        Assert.Throws<RegraNegocioException>(() => Calcular([], 0));
        var p = P(10);
        Assert.Throws<RegraNegocioException>(() => Calcular([new(p, 1), new(p, 2)], 0));
        Assert.Throws<RegraNegocioException>(() => Calcular([new(P(10), 0)], 0));
    }

    [Fact]
    public void Criar_venda_com_pendencia_falha_e_valida_cria_itens_e_pagamentos()
    {
        var invalida = Calcular([new(P(50), 1)], 0);
        Assert.Throws<RegraNegocioException>(() => invalida.CriarVenda(Guid.NewGuid(), null, DateTime.UtcNow, null));

        var r = Calcular([new(P(50, 20), 2)], 0, new PagamentoSolicitado(FormaPagamento.Pix, 95));
        var v = r.CriarVenda(Guid.NewGuid(), null, DateTime.UtcNow, "  ");
        Assert.Equal((100m, 5m, 5m, 95m, 40m), (v.Subtotal, v.Desconto, v.DescontoPix, v.Total, v.CustoTotal));
        Assert.Null(v.Observacao);
        Assert.Single(v.Itens);
        Assert.Single(v.Pagamentos);
        Assert.All(v.Itens, i => Assert.Equal(v.Id, i.VendaId));
    }

    [Fact]
    public void Cancelar_exige_motivo_e_nao_cancela_duas_vezes()
    {
        var v = new Venda { Numero = 7 };
        Assert.Throws<RegraNegocioException>(() => v.Cancelar("x", Guid.NewGuid(), DateTime.UtcNow));
        v.Cancelar("Cliente desistiu", Guid.NewGuid(), DateTime.UtcNow);
        Assert.Equal(StatusVenda.Cancelada, v.Status);
        Assert.Throws<ConflitoException>(() => v.Cancelar("De novo", Guid.NewGuid(), DateTime.UtcNow));
    }
}
