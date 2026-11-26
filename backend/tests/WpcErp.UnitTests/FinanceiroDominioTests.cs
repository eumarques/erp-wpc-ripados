using WpcErp.Domain.Comum;
using WpcErp.Domain.Financeiro;

namespace WpcErp.UnitTests;

public sealed class FinanceiroDominioTests
{
    [Fact]
    public void Fechamento_sem_diferenca_dispensa_observacao()
    {
        var c = new Caixa { ValorAbertura = 100 };
        c.Fechar(250, 250, Guid.NewGuid(), DateTime.UtcNow, null);
        Assert.Equal(StatusCaixa.Fechado, c.Status);
        Assert.Equal(0, c.Diferenca);
        Assert.Throws<ConflitoException>(() => c.Fechar(250, 250, Guid.NewGuid(), DateTime.UtcNow, null));
    }

    [Fact]
    public void Diferenca_no_fechamento_exige_justificativa()
    {
        var c = new Caixa();
        Assert.Throws<RegraNegocioException>(() => c.Fechar(90, 100, Guid.NewGuid(), DateTime.UtcNow, " "));
        c.Fechar(90, 100, Guid.NewGuid(), DateTime.UtcNow, "Troco a mais");
        Assert.Equal(-10, c.Diferenca);
    }

    [Fact]
    public void Regras_de_conta()
    {
        Assert.Throws<ConflitoException>(() => RegrasConta.ValidarQuitacao(StatusConta.Quitada, 10));
        Assert.Throws<RegraNegocioException>(() => RegrasConta.ValidarQuitacao(StatusConta.Cancelada, 10));
        Assert.Throws<RegraNegocioException>(() => RegrasConta.ValidarQuitacao(StatusConta.Aberta, 0));
        Assert.Throws<RegraNegocioException>(() => RegrasConta.ValidarEstorno(StatusConta.Aberta));
        Assert.Throws<RegraNegocioException>(() => RegrasConta.ValidarCancelamento(StatusConta.Quitada));
        RegrasConta.ValidarQuitacao(StatusConta.Aberta, 10);
    }
}
