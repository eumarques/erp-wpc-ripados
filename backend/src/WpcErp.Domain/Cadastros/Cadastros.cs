using WpcErp.Domain.Comum;

namespace WpcErp.Domain.Cadastros;

public sealed class Categoria : Entidade
{
    public required string Nome { get; set; }
    public bool Ativo { get; set; } = true;
}

public sealed class Produto : Entidade
{
    public required string Sku { get; set; }
    public required string Nome { get; set; }
    public Guid CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public decimal CustoAquisicao { get; set; }
    public decimal PrecoVenda { get; set; }
    /// <summary>Saldo atual em unidades. Alterado somente junto com uma MovimentacaoEstoque.</summary>
    public int QuantidadeEstoque { get; set; }
    public int EstoqueMinimo { get; set; }
    public bool Ativo { get; set; } = true;
    /// <summary>Token de concorrência (coluna de sistema xmin do PostgreSQL).</summary>
    public uint Versao { get; set; }
}

public enum TipoPessoa { Fisica = 1, Juridica = 2 }

public sealed class Cliente : Entidade
{
    public required string Nome { get; set; }
    public TipoPessoa TipoPessoa { get; set; } = TipoPessoa.Fisica;
    /// <summary>CPF/CNPJ somente dígitos. Opcional (LGPD: coleta mínima).</summary>
    public string? Documento { get; set; }
    public string? Email { get; set; }
    public string? Telefone { get; set; }
    public Endereco Endereco { get; set; } = new();
    public string? Observacoes { get; set; }
    public DateTime? ConsentimentoLgpdEm { get; set; }
    public bool Ativo { get; set; } = true;
}

public sealed class Fornecedor : Entidade
{
    public required string RazaoSocial { get; set; }
    public string? NomeFantasia { get; set; }
    public string? Documento { get; set; }
    public string? Email { get; set; }
    public string? Telefone { get; set; }
    public Endereco Endereco { get; set; } = new();
    public string? Observacoes { get; set; }
    public bool Ativo { get; set; } = true;
}
