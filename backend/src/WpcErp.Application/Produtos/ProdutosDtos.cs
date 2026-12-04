using System.ComponentModel.DataAnnotations;

namespace WpcErp.Application.Produtos;

public sealed record CategoriaDto(Guid Id, string Nome, bool Ativo, int QuantidadeProdutos);

public sealed record SalvarCategoriaRequest(
    [Required(ErrorMessage = "Informe o nome."), MaxLength(100, ErrorMessage = "Máximo de 100 caracteres.")] string Nome,
    bool Ativo = true);

public sealed record ProdutoDto(
    Guid Id, string Sku, string Nome, string? CodigoCor, int? UnidadesPorCaixa, Guid CategoriaId, string CategoriaNome,
    /// <summary>Nulo para quem não tem permissão de gerenciar produtos.</summary>
    decimal? CustoAquisicao, decimal PrecoVenda, decimal? MargemPercentual,
    int QuantidadeEstoque, int EstoqueMinimo, bool AbaixoDoMinimo, bool Ativo,
    /// <summary>Versão da foto (nulo = sem foto); vai na URL /api/produtos/{id}/foto?v= para o cache.</summary>
    string? FotoVersao = null);

public sealed record SalvarProdutoRequest(
    [Required(ErrorMessage = "Informe o código."), MaxLength(50, ErrorMessage = "Código: máximo de 50 caracteres."),
     RegularExpression(@"^[A-Za-z0-9._\-/]+$", ErrorMessage = "Código: use letras, números e . _ - /")] string Sku,
    /// <summary>Opcional: se vazio, o nome passa a ser a cor.</summary>
    [MaxLength(150, ErrorMessage = "Nome: máximo de 150 caracteres.")] string? Nome,
    Guid CategoriaId,
    [Range(typeof(decimal), "0", "9999999", ErrorMessage = "Custo inválido.")] decimal CustoAquisicao,
    [Range(typeof(decimal), "0", "9999999", ErrorMessage = "Preço inválido.")] decimal PrecoVenda,
    [Range(0, 1_000_000, ErrorMessage = "Estoque mínimo inválido.")] int EstoqueMinimo,
    /// <summary>Somente na criação: gera movimentação de entrada "Estoque inicial".</summary>
    [Range(0, 1_000_000, ErrorMessage = "Estoque inicial inválido.")] int EstoqueInicial = 0,
    [MaxLength(50, ErrorMessage = "Cor: máximo de 50 caracteres.")] string? CodigoCor = null,
    [Range(1, 10_000, ErrorMessage = "Unidades por caixa: informe um número de 1 a 10.000.")] int? UnidadesPorCaixa = null);

public sealed record AlterarSituacaoRequest(bool Ativo);

public enum OrdenacaoProdutos { Nome, Sku, Categoria, Preco, Estoque }

public sealed record FiltroProdutos(
    string? Busca = null, Guid? CategoriaId = null, bool? Ativo = true, bool SomenteAbaixoMinimo = false,
    OrdenacaoProdutos Ordenar = OrdenacaoProdutos.Nome, bool Decrescente = false, int Pagina = 1, int Tamanho = 25);
