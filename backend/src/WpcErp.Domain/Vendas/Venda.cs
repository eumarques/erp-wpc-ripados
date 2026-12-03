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
    /// <summary>Comissão do vendedor vigente no momento da venda (não muda se o % for alterado depois).</summary>
    public decimal ComissaoPercentual { get; set; }
    /// <summary>Valor da comissão: (Total − Acrescimo) × ComissaoPercentual / 100, arredondado em centavos.</summary>
    public decimal ComissaoValor { get; set; }
    public Guid? CaixaId { get; set; }
    public StatusVenda Status { get; set; } = StatusVenda.Concluida;
    public decimal Subtotal { get; set; }
    /// <summary>Desconto total (manual + PIX).</summary>
    public decimal Desconto { get; set; }
    /// <summary>Parte do desconto concedida automaticamente pelo pagamento integral em PIX.</summary>
    public decimal DescontoPix { get; set; }
    public decimal Total { get; set; }
    /// <summary>Acréscimo cobrado do cliente no crédito (repasse da taxa da maquininha). Total = Subtotal − Desconto + Acréscimo.</summary>
    public decimal Acrescimo { get; set; }
    /// <summary>Soma das taxas de cartão (despesa da venda).</summary>
    public decimal TotalTaxas { get; set; }
    /// <summary>Custo total dos itens no momento da venda.</summary>
    public decimal CustoTotal { get; set; }
    public string? Observacao { get; set; }
    public DateTime? CanceladaEm { get; set; }
    public Guid? CanceladaPorId { get; set; }
    public string? MotivoCancelamento { get; set; }
    /// <summary>Token de concorrência (xmin): impede dois cancelamentos simultâneos.</summary>
    public uint Versao { get; set; }
    public List<VendaItem> Itens { get; set; } = [];
    public List<VendaPagamento> Pagamentos { get; set; } = [];

    public void Cancelar(string motivo, Guid usuarioId, DateTime data)
    {
        if (Status == StatusVenda.Cancelada) throw new ConflitoException($"A venda nº {Numero} já está cancelada.");
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length < 5)
            throw new RegraNegocioException("Informe o motivo do cancelamento (mínimo 5 caracteres).");
        Status = StatusVenda.Cancelada;
        MotivoCancelamento = motivo.Trim();
        CanceladaPorId = usuarioId;
        CanceladaEm = data;
    }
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
    /// <summary>Rateio do desconto da venda neste item.</summary>
    public decimal Desconto { get; set; }
    public decimal Total { get; set; }
}

public sealed class VendaPagamento : Entidade
{
    public Guid VendaId { get; set; }
    public FormaPagamento Forma { get; set; }
    /// <summary>Valor aplicado à venda (em dinheiro, já descontado o troco).</summary>
    public decimal Valor { get; set; }
    public int Parcelas { get; set; } = 1;
    public decimal TaxaPercentual { get; set; }
    public decimal ValorTaxa { get; set; }
    public decimal ValorLiquido { get; set; }
    /// <summary>Somente para dinheiro.</summary>
    public decimal Troco { get; set; }
}
