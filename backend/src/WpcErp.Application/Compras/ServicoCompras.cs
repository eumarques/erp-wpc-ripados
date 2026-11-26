using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Application.Estoque;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Compras;
using WpcErp.Domain.Estoque;
using WpcErp.Domain.Financeiro;

namespace WpcErp.Application.Compras;

public sealed record ItemCompraRequest(
    Guid ProdutoId,
    [Range(1, 1_000_000, ErrorMessage = "Quantidade inválida.")] int Quantidade,
    [Range(typeof(decimal), "0", "9999999", ErrorMessage = "Custo inválido.", ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)] decimal CustoUnitario);

public sealed record CompraRequest(
    Guid FornecedorId,
    [Required, MinLength(1, ErrorMessage = "Adicione pelo menos um produto."), MaxLength(200)] IReadOnlyList<ItemCompraRequest> Itens,
    CondicaoPagamentoCompra Condicao = CondicaoPagamentoCompra.AVista,
    [Range(1, 24, ErrorMessage = "Parcelas devem estar entre 1 e 24.")] int Parcelas = 1,
    DateOnly? PrimeiroVencimento = null,
    DateOnly? Data = null,
    [MaxLength(60)] string? NumeroNotaFiscal = null,
    [MaxLength(500)] string? Observacao = null);

public sealed record CompraResumoDto(Guid Id, long Numero, DateTime Data, Guid FornecedorId, string FornecedorNome,
    string? NumeroNotaFiscal, CondicaoPagamentoCompra Condicao, decimal Total, int QuantidadeItens, StatusCompra Status);

public sealed record CompraItemDto(Guid ProdutoId, string Sku, string Nome, int Quantidade, decimal CustoUnitario, decimal Total);

public sealed record ParcelaDto(Guid Id, int Parcela, int TotalParcelas, DateOnly Vencimento, decimal Valor, StatusConta Status);

public sealed record CompraDetalheDto(Guid Id, long Numero, DateTime Data, Guid FornecedorId, string FornecedorNome,
    string? NumeroNotaFiscal, CondicaoPagamentoCompra Condicao, decimal Total, StatusCompra Status, string? Observacao,
    string? UsuarioNome, DateTime? CanceladaEm, string? CanceladaPorNome, string? MotivoCancelamento,
    IReadOnlyList<CompraItemDto> Itens, IReadOnlyList<ParcelaDto> Parcelas);

public sealed record FiltroCompras(long? Numero = null, Guid? FornecedorId = null, StatusCompra? Status = null,
    string? NotaFiscal = null, DateOnly? De = null, DateOnly? Ate = null, int Pagina = 1, int Tamanho = 25);

public sealed class ServicoCompras(
    IAppDbContext db, ServicoEstoque estoque, IUsuarioAtual usuario, IAuditoria auditoria, TimeProvider relogio)
{
    /// <summary>
    /// Registra a compra recebida: recalcula o custo médio, dá entrada no estoque e gera o pagamento ao
    /// fornecedor (à vista = saída no caixa; a prazo = contas a pagar). Tudo em uma transação.
    /// </summary>
    public async Task<CompraDetalheDto> RegistrarAsync(CompraRequest req, CancellationToken ct)
    {
        var usuarioId = usuario.Id ?? throw new InvalidOperationException("Usuário não identificado.");
        var fornecedor = await db.Fornecedores.FirstOrDefaultAsync(f => f.Id == req.FornecedorId, ct)
            ?? throw new RegraNegocioException("Fornecedor não encontrado.");
        if (!fornecedor.Ativo) throw new RegraNegocioException("O fornecedor está inativo.");
        if (req.Itens.GroupBy(i => i.ProdutoId).Any(g => g.Count() > 1))
            throw new RegraNegocioException("Produto repetido na compra: informe-o em uma única linha.");

        var agora = relogio.GetUtcNow().UtcDateTime;
        var hoje = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(agora, FusoHorario.Brasilia));
        var dataCompra = req.Data ?? hoje;
        if (dataCompra > hoje) throw new RegraNegocioException("A data da compra não pode ser futura.");

        var total = req.Itens.Sum(i => CalculoMoeda(i.Quantidade * i.CustoUnitario));
        if (total <= 0) throw new RegraNegocioException("O total da compra deve ser maior que zero.");
        if (req.Condicao == CondicaoPagamentoCompra.APrazo && req.PrimeiroVencimento is null)
            throw new RegraNegocioException("Informe o vencimento da primeira parcela.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var produtos = (await db.BloquearProdutosAsync(req.Itens.Select(i => i.ProdutoId).ToList(), ct)).ToDictionary(p => p.Id);
        foreach (var i in req.Itens)
        {
            var p = produtos.GetValueOrDefault(i.ProdutoId) ?? throw new NaoEncontradoException("Produto não encontrado.");
            if (!p.Ativo) throw new RegraNegocioException($"O produto {p.Sku} está inativo.");
            p.RecalcularCustoMedio(i.Quantidade, i.CustoUnitario); // antes da entrada (usa o saldo anterior)
        }

        var compra = new Compra
        {
            Data = dataCompra == hoje ? agora : FusoHorario.InicioDoDiaUtc(dataCompra).AddHours(12),
            FornecedorId = fornecedor.Id,
            NumeroNotaFiscal = NormalizarTexto(req.NumeroNotaFiscal),
            Observacao = NormalizarTexto(req.Observacao),
            Condicao = req.Condicao,
            Total = total,
        };
        compra.Itens = req.Itens.Select(i => new CompraItem
        {
            CompraId = compra.Id, ProdutoId = i.ProdutoId, Quantidade = i.Quantidade,
            CustoUnitario = i.CustoUnitario, Total = CalculoMoeda(i.Quantidade * i.CustoUnitario),
        }).ToList();
        db.Compras.Add(compra);

        await estoque.MovimentarAsync(TipoMovimentacao.Entrada,
            compra.Itens.Select(i => new ItemMovimentacao(i.ProdutoId, i.Quantidade)),
            OrigemMovimentacao.Compra, compra.Id, null, permitirNegativo: false, ct);
        await db.SaveChangesAsync(ct); // gera o número da compra

        var nomeFornecedor = fornecedor.NomeFantasia ?? fornecedor.RazaoSocial;
        if (req.Condicao == CondicaoPagamentoCompra.AVista)
        {
            db.ContasPagar.Add(new ContaPagar
            {
                Descricao = $"Compra nº {compra.Numero} — {nomeFornecedor}", FornecedorId = fornecedor.Id, CompraId = compra.Id,
                CategoriaFinanceiraId = CategoriasFinanceirasPadrao.ComprasMercadorias, Valor = total, Vencimento = dataCompra,
                Status = StatusConta.Quitada, QuitadaEm = agora, ValorPago = total,
            });
            db.LancamentosFinanceiros.Add(new LancamentoFinanceiro
            {
                Data = agora, Tipo = TipoLancamento.Saida, Origem = OrigemLancamento.ContaPagar, OrigemId = compra.Id,
                Descricao = $"Compra nº {compra.Numero} à vista — {nomeFornecedor}",
                CategoriaFinanceiraId = CategoriasFinanceirasPadrao.ComprasMercadorias, Valor = total, UsuarioId = usuarioId,
            });
        }
        else
        {
            foreach (var p in Parcelamento.Gerar(total, req.Parcelas, req.PrimeiroVencimento!.Value))
                db.ContasPagar.Add(new ContaPagar
                {
                    Descricao = $"Compra nº {compra.Numero} — {nomeFornecedor} ({p.Numero}/{req.Parcelas})",
                    FornecedorId = fornecedor.Id, CompraId = compra.Id, Parcela = p.Numero, TotalParcelas = req.Parcelas,
                    CategoriaFinanceiraId = CategoriasFinanceirasPadrao.ComprasMercadorias, Valor = p.Valor, Vencimento = p.Vencimento,
                });
        }
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Compra.Registrada", nameof(Compra), compra.Id.ToString(),
            valoresNovos: new { compra.Numero, compra.Total, condicao = req.Condicao.ToString(), req.Parcelas }, ct: ct);
        await tx.CommitAsync(ct);
        return await ObterAsync(compra.Id, ct);
    }

    /// <summary>
    /// Cancela: devolve as mercadorias (saída de estoque) e cancela/estorna o pagamento.
    /// Bloqueia se houver parcela a prazo já paga ou se o estoque atual não comportar a devolução.
    /// O custo médio não é recalculado (ajuste manual se necessário).
    /// </summary>
    public async Task<CompraDetalheDto> CancelarAsync(Guid id, string motivo, CancellationToken ct)
    {
        var usuarioId = usuario.Id ?? throw new InvalidOperationException("Usuário não identificado.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var compra = await db.Compras.Include(c => c.Itens).FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NaoEncontradoException("Compra não encontrada.");
        var contas = await db.ContasPagar.Where(c => c.CompraId == id).ToListAsync(ct);
        if (compra.Condicao == CondicaoPagamentoCompra.APrazo && contas.Any(c => c.Status == StatusConta.Quitada))
            throw new ConflitoException("Há parcelas já pagas desta compra. Estorne os pagamentos no Financeiro antes de cancelar.");

        var agora = relogio.GetUtcNow().UtcDateTime;
        compra.Cancelar(motivo, usuarioId, agora);
        await estoque.MovimentarAsync(TipoMovimentacao.Saida,
            compra.Itens.Select(i => new ItemMovimentacao(i.ProdutoId, i.Quantidade)),
            OrigemMovimentacao.CancelamentoCompra, compra.Id, compra.MotivoCancelamento, permitirNegativo: false, ct);

        foreach (var c in contas) c.Status = StatusConta.Cancelada;
        if (compra.Condicao == CondicaoPagamentoCompra.AVista)
            db.LancamentosFinanceiros.Add(new LancamentoFinanceiro
            {
                Data = agora, Tipo = TipoLancamento.Entrada, Origem = OrigemLancamento.ContaPagar, OrigemId = compra.Id,
                Descricao = $"Estorno da compra nº {compra.Numero}", CategoriaFinanceiraId = CategoriasFinanceirasPadrao.ComprasMercadorias,
                Valor = compra.Total, UsuarioId = usuarioId,
            });

        await db.SaveChangesAsync(ct); // xmin da compra barra cancelamento concorrente
        await auditoria.RegistrarAsync("Compra.Cancelada", nameof(Compra), id.ToString(),
            new { status = StatusCompra.Recebida.ToString() },
            new { status = StatusCompra.Cancelada.ToString(), compra.Numero, compra.Total, motivo = compra.MotivoCancelamento }, ct);
        await tx.CommitAsync(ct);
        return await ObterAsync(id, ct);
    }

    public async Task<Pagina<CompraResumoDto>> ListarAsync(FiltroCompras f, CancellationToken ct)
    {
        var q = db.Compras.AsNoTracking().AsQueryable();
        if (f.Numero is { } n) q = q.Where(c => c.Numero == n);
        if (f.FornecedorId is { } fid) q = q.Where(c => c.FornecedorId == fid);
        if (f.Status is { } s) q = q.Where(c => c.Status == s);
        if (!string.IsNullOrWhiteSpace(f.NotaFiscal))
        {
            var nf = f.NotaFiscal.Trim();
            q = q.Where(c => c.NumeroNotaFiscal != null && c.NumeroNotaFiscal.Contains(nf));
        }
        if (f.De is { } de) { var ini = FusoHorario.InicioDoDiaUtc(de); q = q.Where(c => c.Data >= ini); }
        if (f.Ate is { } ate) { var fim = FusoHorario.FimDoDiaUtc(ate); q = q.Where(c => c.Data < fim); }

        return await q.OrderByDescending(c => c.Numero)
            .Select(c => new CompraResumoDto(c.Id, c.Numero, c.Data, c.FornecedorId, c.Fornecedor!.NomeFantasia ?? c.Fornecedor.RazaoSocial,
                c.NumeroNotaFiscal, c.Condicao, c.Total, c.Itens.Sum(i => i.Quantidade), c.Status))
            .PaginarAsync(f.Pagina, f.Tamanho, ct);
    }

    public async Task<CompraDetalheDto> ObterAsync(Guid id, CancellationToken ct)
    {
        var c = await db.Compras.AsNoTracking().Include(x => x.Fornecedor).Include(x => x.Itens).ThenInclude(i => i.Produto)
            .AsSplitQuery().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NaoEncontradoException("Compra não encontrada.");
        var parcelas = await db.ContasPagar.AsNoTracking().Where(p => p.CompraId == id).OrderBy(p => p.Parcela)
            .Select(p => new ParcelaDto(p.Id, p.Parcela, p.TotalParcelas, p.Vencimento, p.Valor, p.Status)).ToListAsync(ct);
        var ids = new[] { c.CriadoPorId, c.CanceladaPorId }.Where(x => x is not null).Select(x => x!.Value);
        var nomes = await db.NomesUsuariosAsync(ids, ct);
        return new CompraDetalheDto(c.Id, c.Numero, c.Data, c.FornecedorId, c.Fornecedor!.NomeFantasia ?? c.Fornecedor.RazaoSocial,
            c.NumeroNotaFiscal, c.Condicao, c.Total, c.Status, c.Observacao,
            c.CriadoPorId is { } u ? nomes.GetValueOrDefault(u) : null, c.CanceladaEm,
            c.CanceladaPorId is { } cp ? nomes.GetValueOrDefault(cp) : null, c.MotivoCancelamento,
            c.Itens.OrderBy(i => i.Produto!.Nome)
                .Select(i => new CompraItemDto(i.ProdutoId, i.Produto!.Sku, i.Produto.Nome, i.Quantidade, i.CustoUnitario, i.Total)).ToList(),
            parcelas);
    }

    private static decimal CalculoMoeda(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
    private static string? NormalizarTexto(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
