using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;

namespace WpcErp.Domain.Estoque;

public enum TipoMovimentacao { Entrada = 1, Saida = 2 }

public enum OrigemMovimentacao
{
    Venda = 1,
    CancelamentoVenda = 2,
    Compra = 3,
    CancelamentoCompra = 4,
    AjusteManual = 5,
}

/// <summary>Histórico imutável: nunca é alterado nem excluído; correções geram nova movimentação.</summary>
public sealed class MovimentacaoEstoque : Entidade
{
    public Guid ProdutoId { get; set; }
    public Produto? Produto { get; set; }
    public TipoMovimentacao Tipo { get; set; }
    public OrigemMovimentacao Origem { get; set; }
    /// <summary>Id da venda/compra que originou a movimentação.</summary>
    public Guid? OrigemId { get; set; }
    /// <summary>Sempre positiva; o sentido é dado por <see cref="Tipo"/>.</summary>
    public int Quantidade { get; set; }
    public int SaldoAnterior { get; set; }
    public int SaldoPosterior { get; set; }
    /// <summary>Obrigatória em ajustes manuais e quando o saldo fica negativo.</summary>
    public string? Justificativa { get; set; }
    public Guid UsuarioId { get; set; }
    public DateTime Data { get; set; }
}
