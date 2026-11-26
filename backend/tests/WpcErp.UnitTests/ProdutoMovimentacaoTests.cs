using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Estoque;

namespace WpcErp.UnitTests;

public sealed class ProdutoMovimentacaoTests
{
    private static readonly Guid Usuario = Guid.NewGuid();
    private static readonly DateTime Agora = new(2026, 11, 25, 12, 0, 0, DateTimeKind.Utc);

    private static Produto NovoProduto(int saldo = 0)
    {
        var p = new Produto { Sku = "WPC-01", Nome = "Placa WPC", CategoriaId = Guid.NewGuid() };
        if (saldo > 0) p.Movimentar(TipoMovimentacao.Entrada, saldo, OrigemMovimentacao.Compra, null, null, Usuario, Agora);
        return p;
    }

    [Fact]
    public void Entrada_soma_ao_saldo_e_registra_historico()
    {
        var p = NovoProduto(5);
        var mov = p.Movimentar(TipoMovimentacao.Entrada, 3, OrigemMovimentacao.Compra, Guid.NewGuid(), null, Usuario, Agora);

        Assert.Equal(8, p.QuantidadeEstoque);
        Assert.Equal((5, 8, 3), (mov.SaldoAnterior, mov.SaldoPosterior, mov.Quantidade));
        Assert.Equal(p.Id, mov.ProdutoId);
        Assert.Equal(Usuario, mov.UsuarioId);
    }

    [Fact]
    public void Saida_subtrai_do_saldo()
    {
        var p = NovoProduto(5);
        p.Movimentar(TipoMovimentacao.Saida, 5, OrigemMovimentacao.Venda, null, null, Usuario, Agora);
        Assert.Equal(0, p.QuantidadeEstoque);
    }

    [Fact]
    public void Saida_maior_que_o_saldo_e_bloqueada_e_nao_altera_nada()
    {
        var p = NovoProduto(2);
        var ex = Assert.Throws<ConflitoException>(() =>
            p.Movimentar(TipoMovimentacao.Saida, 3, OrigemMovimentacao.Venda, null, null, Usuario, Agora));
        Assert.Contains("Estoque insuficiente", ex.Message);
        Assert.Equal(2, p.QuantidadeEstoque);
    }

    [Fact]
    public void Estoque_negativo_autorizado_exige_justificativa()
    {
        var p = NovoProduto(1);
        Assert.Throws<RegraNegocioException>(() =>
            p.Movimentar(TipoMovimentacao.Saida, 2, OrigemMovimentacao.Venda, null, null, Usuario, Agora, permitirNegativo: true));

        var mov = p.Movimentar(TipoMovimentacao.Saida, 2, OrigemMovimentacao.Venda, null, "Cliente levou da vitrine",
            Usuario, Agora, permitirNegativo: true);
        Assert.Equal(-1, p.QuantidadeEstoque);
        Assert.Equal("Cliente levou da vitrine", mov.Justificativa);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Quantidade_deve_ser_positiva(int quantidade)
    {
        var p = NovoProduto(10);
        Assert.Throws<RegraNegocioException>(() =>
            p.Movimentar(TipoMovimentacao.Entrada, quantidade, OrigemMovimentacao.Compra, null, null, Usuario, Agora));
    }

    [Fact]
    public void Ajuste_manual_exige_justificativa()
    {
        var p = NovoProduto(10);
        Assert.Throws<RegraNegocioException>(() =>
            p.Movimentar(TipoMovimentacao.Entrada, 1, OrigemMovimentacao.AjusteManual, null, "  ", Usuario, Agora));
    }

    [Fact]
    public void Abaixo_do_minimo_considera_igualdade()
    {
        var p = NovoProduto(3);
        p.EstoqueMinimo = 3;
        Assert.True(p.AbaixoDoMinimo);
        p.EstoqueMinimo = 2;
        Assert.False(p.AbaixoDoMinimo);
    }
}
