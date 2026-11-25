using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;

namespace WpcErp.Domain.Vendas;

public enum StatusVenda { Concluida = 1, Cancelada = 2 }

public sealed class Venda : Entidade
{
    /// <summary>Número sequencial gerado pelo banco (exibido no comprovante).</summary>
    public long Numero { get; set; }
    public DateTime Data { get; set; }
    public Guid? ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public Guid VendedorId { get; set; }
    public Guid? CaixaId { get; set; }
    public StatusVenda Status { get; set; } = StatusVenda.Concluida;
    public decimal Subtotal { get; set; }
    public decimal Desconto { get; set; }
    public decimal Total { get; set; }
    /// <summary>Soma das taxas de cartão (despesa da venda).</summary>
    public decimal TotalTaxas { get; set; }
    /// <summary>Custo total dos itens no momento da venda.</summary>
    public decimal CustoTotal { get; set; }
    public string? Observacao { get; set; }
    public DateTime? CanceladaEm { get; set; }
    public Guid? CanceladaPorId { get; set; }
    public string? MotivoCancelamento { get; set; }
    public List<VendaItem> Itens { get; set; } = [];
    public List<VendaPagamento> Pagamentos { get; set; } = [];
}

public sealed class VendaItem : Entidade
{
    public Guid VendaId { get; set; }
    public Guid ProdutoId { get; set; }
    public Produto? Produto { get; set; }
    public int Quantidade { get; set; }
    /// <summary>Preço e custo congelados no momento da venda.</summary>
    public decimal PrecoUnitario { get; set; }
    public decimal CustoUnitario { get; set; }
    public decimal Desconto { get; set; }
    public decimal Total { get; set; }
}

public sealed class VendaPagamento : Entidade
{
    public Guid VendaId { get; set; }
    public FormaPagamento Forma { get; set; }
    public decimal Valor { get; set; }
    public int Parcelas { get; set; } = 1;
    public decimal TaxaPercentual { get; set; }
    public decimal ValorTaxa { get; set; }
    public decimal ValorLiquido { get; set; }
    /// <summary>Somente para dinheiro.</summary>
    public decimal Troco { get; set; }
}
