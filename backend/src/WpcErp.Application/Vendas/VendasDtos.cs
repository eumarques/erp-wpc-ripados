using System.ComponentModel.DataAnnotations;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Vendas;

namespace WpcErp.Application.Vendas;

public sealed record ItemVendaRequest(Guid ProdutoId, [Range(1, 1_000_000, ErrorMessage = "Quantidade inválida.")] int Quantidade);

public sealed record PagamentoVendaRequest(
    FormaPagamento Forma,
    [Range(typeof(decimal), "0.01", "99999999", ErrorMessage = "Valor de pagamento inválido.",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] decimal Valor,
    [Range(1, 24, ErrorMessage = "Parcelas inválidas.")] int Parcelas = 1);

public sealed record VendaRequest(
    [Required, MinLength(1, ErrorMessage = "Adicione pelo menos um produto."), MaxLength(200)] IReadOnlyList<ItemVendaRequest> Itens,
    [Range(typeof(decimal), "0", "99999999", ErrorMessage = "Desconto inválido.")] decimal Desconto,
    IReadOnlyList<PagamentoVendaRequest>? Pagamentos,
    Guid? ClienteId = null,
    [MaxLength(500)] string? Observacao = null,
    /// <summary>Obrigatória quando a venda deixa algum produto com estoque negativo (exige permissão).</summary>
    [MaxLength(500)] string? JustificativaEstoqueNegativo = null,
    /// <summary>Concede o desconto PIX configurado (venda toda no PIX). Opcional: o PDV envia a escolha do operador.</summary>
    bool AplicarDescontoPix = true);

public sealed record CancelarVendaRequest(
    [Required(ErrorMessage = "Informe o motivo."), MinLength(5, ErrorMessage = "Motivo: mínimo de 5 caracteres."),
     MaxLength(500)] string Motivo);

/// <summary>Vincula o cliente a uma venda registrada sem cliente (correção posterior, auditada).</summary>
public sealed record VincularClienteRequest([Required(ErrorMessage = "Informe o cliente.")] Guid? ClienteId);

public sealed record ItemSimuladoDto(Guid ProdutoId, string Sku, string Nome, int Quantidade, decimal PrecoUnitario,
    decimal Desconto, decimal Total, int EstoqueDisponivel);

public sealed record PagamentoDto(FormaPagamento Forma, decimal Valor, int Parcelas, decimal TaxaPercentual,
    decimal ValorTaxa, decimal ValorLiquido, decimal Troco);

public sealed record SimulacaoVendaDto(
    decimal Subtotal, decimal DescontoManual, decimal DescontoPix, decimal Total, decimal TotalSePix,
    decimal TotalRecebido, decimal Restante, decimal Troco, decimal TotalTaxas,
    IReadOnlyList<ItemSimuladoDto> Itens, IReadOnlyList<PagamentoDto> Pagamentos,
    IReadOnlyList<string> Pendencias, IReadOnlyList<string> Avisos, decimal Acrescimo);

public sealed record VendaResumoDto(
    Guid Id, long Numero, DateTime Data, string? ClienteNome, Guid VendedorId, string? VendedorNome, StatusVenda Status,
    decimal Total, int QuantidadeItens, IReadOnlyList<FormaPagamento> Formas);

public sealed record VendaItemDto(Guid ProdutoId, string Sku, string Nome, int Quantidade, decimal PrecoUnitario,
    decimal Desconto, decimal Total);

public sealed record VendaDetalheDto(
    Guid Id, long Numero, DateTime Data, Guid? ClienteId, string? ClienteNome, string? ClienteDocumento,
    Guid VendedorId, string? VendedorNome, StatusVenda Status, decimal Subtotal, decimal Desconto, decimal DescontoPix,
    decimal Total, decimal TotalTaxas, string? Observacao, DateTime? CanceladaEm, string? CanceladaPorNome,
    string? MotivoCancelamento, IReadOnlyList<VendaItemDto> Itens, IReadOnlyList<PagamentoDto> Pagamentos, decimal Acrescimo);

public sealed record FiltroVendas(
    long? Numero = null, StatusVenda? Status = null, FormaPagamento? Forma = null, Guid? VendedorId = null, Guid? ClienteId = null,
    DateOnly? De = null, DateOnly? Ate = null, int Pagina = 1, int Tamanho = 25);
