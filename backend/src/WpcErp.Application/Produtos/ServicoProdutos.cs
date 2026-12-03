using Microsoft.EntityFrameworkCore;
using WpcErp.Application.Comum;
using WpcErp.Application.Estoque;
using WpcErp.Domain.Cadastros;
using WpcErp.Domain.Comum;
using WpcErp.Domain.Estoque;

namespace WpcErp.Application.Produtos;

public sealed class ServicoProdutos(IAppDbContext db, ServicoEstoque estoque, IAuditoria auditoria)
{
    public const string JustificativaEstoqueInicial = "Estoque inicial no cadastro do produto";

    public async Task<Pagina<ProdutoDto>> ListarAsync(FiltroProdutos f, bool incluirCusto, CancellationToken ct)
    {
        var q = db.Produtos.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(f.Busca))
        {
            var padrao = Consultas.PadraoContem(f.Busca);
            q = q.Where(p => EF.Functions.Like(p.Nome.ToLower(), padrao, @"\") || EF.Functions.Like(p.Sku.ToLower(), padrao, @"\")
                || (p.CodigoCor != null && EF.Functions.Like(p.CodigoCor.ToLower(), padrao, @"\")));
        }
        if (f.CategoriaId is { } cat) q = q.Where(p => p.CategoriaId == cat);
        if (f.Ativo is { } ativo) q = q.Where(p => p.Ativo == ativo);
        if (f.SomenteAbaixoMinimo) q = q.Where(p => p.QuantidadeEstoque <= p.EstoqueMinimo);

        q = (f.Ordenar, f.Decrescente) switch
        {
            (OrdenacaoProdutos.Sku, false) => q.OrderBy(p => p.Sku),
            (OrdenacaoProdutos.Sku, true) => q.OrderByDescending(p => p.Sku),
            (OrdenacaoProdutos.Categoria, false) => q.OrderBy(p => p.Categoria!.Nome).ThenBy(p => p.Nome),
            (OrdenacaoProdutos.Categoria, true) => q.OrderByDescending(p => p.Categoria!.Nome).ThenBy(p => p.Nome),
            (OrdenacaoProdutos.Preco, false) => q.OrderBy(p => p.PrecoVenda).ThenBy(p => p.Nome),
            (OrdenacaoProdutos.Preco, true) => q.OrderByDescending(p => p.PrecoVenda).ThenBy(p => p.Nome),
            (OrdenacaoProdutos.Estoque, false) => q.OrderBy(p => p.QuantidadeEstoque).ThenBy(p => p.Nome),
            (OrdenacaoProdutos.Estoque, true) => q.OrderByDescending(p => p.QuantidadeEstoque).ThenBy(p => p.Nome),
            (_, true) => q.OrderByDescending(p => p.Nome),
            _ => q.OrderBy(p => p.Nome),
        };

        var pagina = await q.Select(p => new { Produto = p, Categoria = p.Categoria!.Nome })
            .PaginarAsync(f.Pagina, f.Tamanho, ct);
        return new Pagina<ProdutoDto>(
            pagina.Itens.Select(x => Mapear(x.Produto, x.Categoria, incluirCusto)).ToList(),
            pagina.Total, pagina.NumeroPagina, pagina.Tamanho);
    }

    public async Task<ProdutoDto> ObterAsync(Guid id, bool incluirCusto, CancellationToken ct)
    {
        var p = await db.Produtos.AsNoTracking().Include(x => x.Categoria).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NaoEncontradoException("Produto não encontrado.");
        return Mapear(p, p.Categoria!.Nome, incluirCusto);
    }

    public async Task<ProdutoDto> CriarAsync(SalvarProdutoRequest req, CancellationToken ct)
    {
        var sku = NormalizarSku(req.Sku);
        await GarantirSkuUnicoAsync(sku, null, ct);
        var categoria = await ObterCategoriaAtivaAsync(req.CategoriaId, ct);

        var p = new Produto
        {
            Sku = sku,
            Nome = DefinirNome(req),
            CodigoCor = NormalizarCor(req.CodigoCor),
            UnidadesPorCaixa = req.UnidadesPorCaixa,
            CategoriaId = categoria.Id,
            CustoAquisicao = req.CustoAquisicao,
            PrecoVenda = req.PrecoVenda,
            EstoqueMinimo = req.EstoqueMinimo,
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Produtos.Add(p);
        if (req.EstoqueInicial > 0)
            db.MovimentacoesEstoque.Add(estoque.Registrar(p, TipoMovimentacao.Entrada, req.EstoqueInicial,
                OrigemMovimentacao.AjusteManual, null, JustificativaEstoqueInicial));
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync("Produto.Criado", nameof(Produto), p.Id.ToString(),
            valoresNovos: new { p.Sku, p.Nome, p.CodigoCor, p.UnidadesPorCaixa, p.CategoriaId, p.CustoAquisicao, p.PrecoVenda, p.EstoqueMinimo, req.EstoqueInicial }, ct: ct);
        await tx.CommitAsync(ct);

        return Mapear(p, categoria.Nome, incluirCusto: true);
    }

    public async Task<ProdutoDto> AtualizarAsync(Guid id, SalvarProdutoRequest req, CancellationToken ct)
    {
        var p = await db.Produtos.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NaoEncontradoException("Produto não encontrado.");
        var sku = NormalizarSku(req.Sku);
        await GarantirSkuUnicoAsync(sku, id, ct);
        var categoria = p.CategoriaId == req.CategoriaId
            ? await db.Categorias.FirstAsync(c => c.Id == req.CategoriaId, ct)
            : await ObterCategoriaAtivaAsync(req.CategoriaId, ct);

        var antes = new { p.Sku, p.Nome, p.CodigoCor, p.UnidadesPorCaixa, p.CategoriaId, p.CustoAquisicao, p.PrecoVenda, p.EstoqueMinimo };
        p.Sku = sku;
        p.Nome = DefinirNome(req);
        p.CodigoCor = NormalizarCor(req.CodigoCor);
        p.UnidadesPorCaixa = req.UnidadesPorCaixa;
        p.CategoriaId = categoria.Id;
        p.CustoAquisicao = req.CustoAquisicao;
        p.PrecoVenda = req.PrecoVenda;
        p.EstoqueMinimo = req.EstoqueMinimo;
        // O saldo nunca é alterado aqui: somente por movimentação de estoque.

        await SalvarIgnorandoConcorrenciaDeSaldoAsync(ct);
        await auditoria.RegistrarAsync("Produto.Atualizado", nameof(Produto), p.Id.ToString(), antes,
            new { p.Sku, p.Nome, p.CodigoCor, p.UnidadesPorCaixa, p.CategoriaId, p.CustoAquisicao, p.PrecoVenda, p.EstoqueMinimo }, ct);
        return Mapear(p, categoria.Nome, incluirCusto: true);
    }

    public async Task AlterarSituacaoAsync(Guid id, bool ativo, CancellationToken ct)
    {
        var p = await db.Produtos.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NaoEncontradoException("Produto não encontrado.");
        if (p.Ativo == ativo) return;
        p.Ativo = ativo;
        await SalvarIgnorandoConcorrenciaDeSaldoAsync(ct);
        await auditoria.RegistrarAsync(ativo ? "Produto.Ativado" : "Produto.Desativado", nameof(Produto), p.Id.ToString(), ct: ct);
    }

    /// <summary>
    /// A edição cadastral não mexe no saldo; se uma venda/ajuste alterou a linha nesse meio-tempo,
    /// atualiza o token de concorrência e grava de novo (o saldo não faz parte do UPDATE).
    /// </summary>
    private async Task SalvarIgnorandoConcorrenciaDeSaldoAsync(CancellationToken ct)
    {
        for (var tentativa = 0; ; tentativa++)
        {
            try
            {
                await db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateConcurrencyException ex) when (tentativa < 3)
            {
                foreach (var entry in ex.Entries)
                {
                    var atuais = await entry.GetDatabaseValuesAsync(ct)
                        ?? throw new NaoEncontradoException("Produto não encontrado.");
                    // Só o token: o saldo não está modificado, então não entra no UPDATE.
                    entry.Property(nameof(Produto.Versao)).OriginalValue = atuais[nameof(Produto.Versao)];
                }
            }
        }
    }

    private async Task<Categoria> ObterCategoriaAtivaAsync(Guid id, CancellationToken ct)
    {
        var c = await db.Categorias.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new RegraNegocioException("Selecione uma categoria válida.");
        if (!c.Ativo) throw new RegraNegocioException($"A categoria \"{c.Nome}\" está inativa.");
        return c;
    }

    private async Task GarantirSkuUnicoAsync(string sku, Guid? ignorarId, CancellationToken ct)
    {
        if (await db.Produtos.AnyAsync(p => p.Sku == sku && p.Id != ignorarId, ct))
            throw new ConflitoException($"Já existe um produto com o código {sku}.");
    }

    private static string NormalizarSku(string sku) => sku.Trim().ToUpperInvariant();

    private static string? NormalizarCor(string? cor) => string.IsNullOrWhiteSpace(cor) ? null : cor.Trim();

    private static string DefinirNome(SalvarProdutoRequest req) =>
        !string.IsNullOrWhiteSpace(req.Nome) ? req.Nome.Trim()
        : NormalizarCor(req.CodigoCor) ?? throw new RegraNegocioException("Informe a cor do produto.");

    private static ProdutoDto Mapear(Produto p, string categoria, bool incluirCusto) => new(
        p.Id, p.Sku, p.Nome, p.CodigoCor, p.UnidadesPorCaixa, p.CategoriaId, categoria,
        incluirCusto ? p.CustoAquisicao : null,
        p.PrecoVenda,
        incluirCusto && p.PrecoVenda > 0 ? Math.Round((p.PrecoVenda - p.CustoAquisicao) / p.PrecoVenda * 100, 1) : null,
        p.QuantidadeEstoque, p.EstoqueMinimo, p.AbaixoDoMinimo, p.Ativo);
}
