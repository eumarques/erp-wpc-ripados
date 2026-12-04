using WpcErp.Domain.Comum;
using WpcErp.Domain.Estoque;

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
    /// <summary>Cor da peça (ex.: "Branco Polar"). Quando o nome não é informado, o nome é a própria cor.</summary>
    public string? CodigoCor { get; set; }
    /// <summary>Quantas unidades vêm em uma caixa fechada (opcional). Estoque e vendas são sempre em unidades.</summary>
    public int? UnidadesPorCaixa { get; set; }
    public Guid CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public decimal CustoAquisicao { get; set; }
    public decimal PrecoVenda { get; set; }
    /// <summary>Saldo atual em unidades. Alterado somente por <see cref="Movimentar"/>.</summary>
    public int QuantidadeEstoque { get; private set; }
    public int EstoqueMinimo { get; set; }
    public bool Ativo { get; set; } = true;
    /// <summary>Quando a foto foi gravada (nulo = sem foto). Serve de versão na URL para o cache do navegador.</summary>
    public DateTime? FotoAtualizadaEm { get; set; }
    /// <summary>Token de concorrência (coluna de sistema xmin do PostgreSQL).</summary>
    public uint Versao { get; set; }

    public bool AbaixoDoMinimo => QuantidadeEstoque <= EstoqueMinimo;

    /// <summary>
    /// Custo médio ponderado após uma entrada de compra (chamar ANTES de movimentar o estoque).
    /// Com saldo zero ou negativo, o custo passa a ser o da compra.
    /// </summary>
    public void RecalcularCustoMedio(int quantidadeEntrada, decimal custoUnitarioEntrada)
    {
        if (quantidadeEntrada <= 0) throw new RegraNegocioException("A quantidade deve ser maior que zero.");
        if (custoUnitarioEntrada < 0) throw new RegraNegocioException("O custo não pode ser negativo.");
        var saldo = QuantidadeEstoque;
        CustoAquisicao = saldo <= 0
            ? custoUnitarioEntrada
            : Math.Round((saldo * CustoAquisicao + quantidadeEntrada * custoUnitarioEntrada) / (saldo + quantidadeEntrada),
                2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Única forma de alterar o saldo: aplica a movimentação e devolve o registro de histórico.
    /// O chamador deve ter bloqueado a linha do produto (SELECT ... FOR UPDATE) dentro de uma transação.
    /// </summary>
    public MovimentacaoEstoque Movimentar(
        TipoMovimentacao tipo, int quantidade, OrigemMovimentacao origem, Guid? origemId,
        string? justificativa, Guid usuarioId, DateTime data, bool permitirNegativo = false)
    {
        if (quantidade <= 0)
            throw new RegraNegocioException("A quantidade deve ser maior que zero.");
        if (origem == OrigemMovimentacao.AjusteManual && string.IsNullOrWhiteSpace(justificativa))
            throw new RegraNegocioException("Ajustes manuais exigem justificativa.");

        var anterior = QuantidadeEstoque;
        var posterior = tipo == TipoMovimentacao.Entrada ? anterior + quantidade : anterior - quantidade;

        if (posterior < 0)
        {
            if (!permitirNegativo)
                throw new ConflitoException(
                    $"Estoque insuficiente para \"{Nome}\" (código {Sku}): disponível {anterior}, solicitado {quantidade}.");
            if (string.IsNullOrWhiteSpace(justificativa))
                throw new RegraNegocioException("Deixar o estoque negativo exige justificativa.");
        }

        QuantidadeEstoque = posterior;
        return new MovimentacaoEstoque
        {
            ProdutoId = Id,
            Tipo = tipo,
            Origem = origem,
            OrigemId = origemId,
            Quantidade = quantidade,
            SaldoAnterior = anterior,
            SaldoPosterior = posterior,
            Justificativa = string.IsNullOrWhiteSpace(justificativa) ? null : justificativa.Trim(),
            UsuarioId = usuarioId,
            Data = data,
        };
    }
}

public enum TipoPessoa { Fisica = 1, Juridica = 2 }

/// <summary>Foto do produto (1 por produto), em tabela própria para não pesar nas consultas de produtos.</summary>
public sealed class ProdutoFoto
{
    public Guid ProdutoId { get; set; }
    public required byte[] Conteudo { get; set; }
    public required string TipoConteudo { get; set; }
}

public sealed class Cliente : Entidade
{
    public required string Nome { get; set; }
    public TipoPessoa TipoPessoa { get; set; } = TipoPessoa.Fisica;
    /// <summary>CPF/CNPJ somente dígitos. Opcional (LGPD: coleta mínima).</summary>
    public string? Documento { get; set; }
    /// <summary>Inscrição Estadual (só pessoa jurídica): somente dígitos, ou "ISENTO". Necessária para a NF-e.</summary>
    public string? InscricaoEstadual { get; set; }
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
