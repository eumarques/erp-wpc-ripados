using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;

namespace WpcErp.Domain.Financeiro;

public enum TipoCategoriaFinanceira { Receita = 1, Despesa = 2 }

public sealed class CategoriaFinanceira : Entidade
{
    public required string Nome { get; set; }
    public TipoCategoriaFinanceira Tipo { get; set; }
    public bool Ativo { get; set; } = true;
}

public enum StatusConta { Aberta = 1, Quitada = 2, Cancelada = 3 }

public sealed class ContaPagar : Entidade
{
    public required string Descricao { get; set; }
    public Guid? FornecedorId { get; set; }
    public Fornecedor? Fornecedor { get; set; }
    public Guid? CompraId { get; set; }
    public int Parcela { get; set; } = 1;
    public int TotalParcelas { get; set; } = 1;
    public Guid CategoriaFinanceiraId { get; set; }
    public CategoriaFinanceira? CategoriaFinanceira { get; set; }
    public decimal Valor { get; set; }
    public DateOnly Vencimento { get; set; }
    public StatusConta Status { get; set; } = StatusConta.Aberta;
    public DateTime? QuitadaEm { get; set; }
    public decimal? ValorPago { get; set; }
}

public sealed class ContaReceber : Entidade
{
    public required string Descricao { get; set; }
    public Guid? ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public Guid? VendaId { get; set; }
    public int Parcela { get; set; } = 1;
    public int TotalParcelas { get; set; } = 1;
    public Guid CategoriaFinanceiraId { get; set; }
    public CategoriaFinanceira? CategoriaFinanceira { get; set; }
    public decimal Valor { get; set; }
    public DateOnly Vencimento { get; set; }
    public StatusConta Status { get; set; } = StatusConta.Aberta;
    public DateTime? QuitadaEm { get; set; }
    public decimal? ValorRecebido { get; set; }
}

public enum TipoLancamento { Entrada = 1, Saida = 2 }

public enum OrigemLancamento
{
    Venda = 1,
    CancelamentoVenda = 2,
    TaxaCartao = 3,
    ContaPagar = 4,
    ContaReceber = 5,
    Manual = 6,
    Suprimento = 7,
    Sangria = 8,
}

/// <summary>Fluxo de caixa realizado. Imutável: estornos geram lançamento inverso.</summary>
public sealed class LancamentoFinanceiro : Entidade
{
    public DateTime Data { get; set; }
    public TipoLancamento Tipo { get; set; }
    public OrigemLancamento Origem { get; set; }
    public Guid? OrigemId { get; set; }
    public required string Descricao { get; set; }
    public Guid CategoriaFinanceiraId { get; set; }
    public CategoriaFinanceira? CategoriaFinanceira { get; set; }
    public decimal Valor { get; set; }
    public FormaPagamento? FormaPagamento { get; set; }
    public Guid? CaixaId { get; set; }
    public Guid UsuarioId { get; set; }
}

public enum StatusCaixa { Aberto = 1, Fechado = 2 }

public sealed class Caixa : Entidade
{
    public DateTime AbertoEm { get; set; }
    public Guid AbertoPorId { get; set; }
    public decimal ValorAbertura { get; set; }
    public StatusCaixa Status { get; set; } = StatusCaixa.Aberto;
    public DateTime? FechadoEm { get; set; }
    public Guid? FechadoPorId { get; set; }
    /// <summary>Dinheiro contado no fechamento.</summary>
    public decimal? ValorInformado { get; set; }
    /// <summary>Dinheiro esperado segundo os lançamentos.</summary>
    public decimal? ValorCalculado { get; set; }
    public decimal? Diferenca { get; set; }
    public string? Observacao { get; set; }
}

/// <summary>Taxa da maquininha por forma de pagamento e número de parcelas.</summary>
public sealed class TaxaCartao : Entidade
{
    public FormaPagamento Forma { get; set; }
    public int Parcelas { get; set; } = 1;
    public decimal Percentual { get; set; }
    public bool Ativo { get; set; } = true;
}
