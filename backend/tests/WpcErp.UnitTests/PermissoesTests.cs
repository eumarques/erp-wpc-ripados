using WpcErp.Domain.Sistema;

namespace WpcErp.UnitTests;

public sealed class PermissoesTests
{
    [Fact]
    public void Catalogo_nao_tem_duplicadas_e_segue_padrao_modulo_operacao()
    {
        Assert.Equal(Permissoes.Todas.Count, Permissoes.Todas.Distinct().Count());
        Assert.All(Permissoes.Todas, p => Assert.Matches(@"^[A-Z][a-zA-Z]+\.[A-Z][a-zA-Z]+$", p));
    }

    [Fact]
    public void Vendedor_recebe_apenas_permissoes_do_catalogo_e_nao_as_sensiveis()
    {
        Assert.All(Permissoes.PadraoVendedor, p => Assert.Contains(p, Permissoes.Todas));
        Assert.DoesNotContain(Permissoes.VendasCancelar, Permissoes.PadraoVendedor);
        Assert.DoesNotContain(Permissoes.EstoqueAjustar, Permissoes.PadraoVendedor);
        Assert.DoesNotContain(Permissoes.EstoquePermitirNegativo, Permissoes.PadraoVendedor);
        Assert.DoesNotContain(Permissoes.UsuariosGerenciar, Permissoes.PadraoVendedor);
    }
}
