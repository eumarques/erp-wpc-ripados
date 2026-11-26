using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Compras;
using WpcErp.Domain.Estoque;

namespace WpcErp.UnitTests;

public sealed class ComprasDominioTests
{
    private static Produto ComSaldo(int saldo, decimal custo)
    {
        var p = new Produto { Sku = "P", Nome = "P", CustoAquisicao = custo };
        if (saldo > 0) p.Movimentar(TipoMovimentacao.Entrada, saldo, OrigemMovimentacao.Compra, null, null, Guid.Empty, DateTime.UtcNow);
        return p;
    }

    [Fact]
    public void Custo_medio_ponderado_considera_saldo_anterior()
    {
        var p = ComSaldo(10, 50m);
        p.RecalcularCustoMedio(30, 70m);          // (10×50 + 30×70) / 40 = 65
        Assert.Equal(65m, p.CustoAquisicao);
    }

    [Fact]
    public void Sem_saldo_o_custo_passa_a_ser_o_da_compra()
    {
        var p = ComSaldo(0, 50m);
        p.RecalcularCustoMedio(5, 72.40m);
        Assert.Equal(72.40m, p.CustoAquisicao);
    }

    [Fact]
    public void Parcelamento_fecha_o_total_e_vence_mes_a_mes()
    {
        var parcelas = Parcelamento.Gerar(1000m, 3, new DateOnly(2026, 1, 31));
        Assert.Equal(1000m, parcelas.Sum(p => p.Valor));
        Assert.Equal([333.34m, 333.33m, 333.33m], parcelas.Select(p => p.Valor));
        Assert.Equal([new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 31)], parcelas.Select(p => p.Vencimento));
        Assert.Throws<RegraNegocioException>(() => Parcelamento.Gerar(100, 0, new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void Compra_cancelada_nao_cancela_de_novo()
    {
        var c = new Compra { Numero = 3 };
        c.Cancelar("Mercadoria devolvida", Guid.NewGuid(), DateTime.UtcNow);
        Assert.Equal(StatusCompra.Cancelada, c.Status);
        Assert.Throws<ConflitoException>(() => c.Cancelar("Outra vez", Guid.NewGuid(), DateTime.UtcNow));
    }
}
