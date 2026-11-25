using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;

namespace WpcErp.Domain.Compras;

public enum StatusCompra { Recebida = 1, Cancelada = 2 }

public sealed class Compra : Entidade
{
    public long Numero { get; set; }
    public DateTime Data { get; set; }
    public Guid FornecedorId { get; set; }
    public Fornecedor? Fornecedor { get; set; }
    public string? NumeroNotaFiscal { get; set; }
    public StatusCompra Status { get; set; } = StatusCompra.Recebida;
    public decimal Total { get; set; }
    public string? Observacao { get; set; }
    public DateTime? CanceladaEm { get; set; }
    public Guid? CanceladaPorId { get; set; }
    public string? MotivoCancelamento { get; set; }
    public List<CompraItem> Itens { get; set; } = [];
}

public sealed class CompraItem : Entidade
{
    public Guid CompraId { get; set; }
    public Guid ProdutoId { get; set; }
    public Produto? Produto { get; set; }
    public int Quantidade { get; set; }
    public decimal CustoUnitario { get; set; }
    public decimal Total { get; set; }
}
