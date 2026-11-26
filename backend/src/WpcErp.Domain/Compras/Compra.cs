using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;

namespace WpcErp.Domain.Compras;

public enum StatusCompra { Recebida = 1, Cancelada = 2 }

public enum CondicaoPagamentoCompra { AVista = 1, APrazo = 2 }

public sealed class Compra : Entidade
{
    public long Numero { get; set; }
    public DateTime Data { get; set; }
    public Guid FornecedorId { get; set; }
    public Fornecedor? Fornecedor { get; set; }
    public string? NumeroNotaFiscal { get; set; }
    public StatusCompra Status { get; set; } = StatusCompra.Recebida;
    public CondicaoPagamentoCompra Condicao { get; set; } = CondicaoPagamentoCompra.AVista;
    public decimal Total { get; set; }
    public string? Observacao { get; set; }
    public DateTime? CanceladaEm { get; set; }
    public Guid? CanceladaPorId { get; set; }
    public string? MotivoCancelamento { get; set; }
    /// <summary>Token de concorrência (xmin): impede cancelamento duplo.</summary>
    public uint Versao { get; set; }
    public List<CompraItem> Itens { get; set; } = [];

    public void Cancelar(string motivo, Guid usuarioId, DateTime data)
    {
        if (Status == StatusCompra.Cancelada) throw new ConflitoException($"A compra nº {Numero} já está cancelada.");
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length < 5)
            throw new RegraNegocioException("Informe o motivo do cancelamento (mínimo 5 caracteres).");
        Status = StatusCompra.Cancelada;
        MotivoCancelamento = motivo.Trim();
        CanceladaPorId = usuarioId;
        CanceladaEm = data;
    }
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

public sealed record Parcela(int Numero, DateOnly Vencimento, decimal Valor);

public static class Parcelamento
{
    /// <summary>Divide o total em parcelas mensais; centavos restantes vão para a primeira parcela.</summary>
    public static IReadOnlyList<Parcela> Gerar(decimal total, int quantidade, DateOnly primeiroVencimento)
    {
        if (quantidade is < 1 or > 24) throw new RegraNegocioException("Parcelas devem estar entre 1 e 24.");
        if (total <= 0) throw new RegraNegocioException("O total deve ser maior que zero.");
        var basica = Math.Floor(total / quantidade * 100) / 100;
        var resto = total - basica * quantidade;
        return Enumerable.Range(0, quantidade)
            .Select(i => new Parcela(i + 1, primeiroVencimento.AddMonths(i), i == 0 ? basica + resto : basica))
            .ToList();
    }
}
